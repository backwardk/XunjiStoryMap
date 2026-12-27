using System;
using System.Collections.Generic;
using System.Linq;
using BepInEx.Bootstrap;
using UnityEngine;
using UnityEngine.SceneManagement;
using Xunji.Product;
using Xunji.ProductNative;
using Xunji.ProductRuntime;
namespace Xunji.ProductHost
{
    internal sealed partial class NativeMenuConnection:IDisposable
    {
        private readonly BeaconCatalog catalog;
        private readonly HostProfile profile;
        private readonly Action<string> log;
        private readonly string environmentLabel;
        private readonly INewCharacterEntry newCharacter;
        private readonly MenuPageSession session=new MenuPageSession();
        private NativeInputHooks hooks;
        private ConditionObserverConnection observer;
        private NativeMenuEntry entry;
        private MenuPageContext entryContext;
        private MenuPageContext lastPageWorld;
        private NativeBeaconPage page;
        private NativeInputLease lease;
        private NativeTheme theme;
        private string previousThemeDiagnostic;
        private MenuPageSession.Ticket ticket;
        private float nextEntryCheck;
        private int entryFailures;
        private string lastEntryIssue;
        // 带几何数字的提示会随布局变化，限条数，免得刷屏。
        private int entryIssueLogs;
        // disposed 只表示不再接收回调和新进入；清理是否完成看 cleanup.Complete。
        private bool disposed;
        private readonly RetryableCleanup cleanup=new RetryableCleanup();
        // 释放失败的资源留在这里，不随字段置空而丢失。
        private readonly List<IDisposable> stranded=new List<IDisposable>();
        private float nextStrandedRetry;
        private int entryMisses;
        internal NativeMenuConnection(Action<string> logger,IMenuExecution execution=null,string environmentLabel=null,INewCharacterEntry newCharacter=null)
        {
            log=logger;this.execution=execution;this.environmentLabel=environmentLabel;this.newCharacter=newCharacter;
            if(Chainloader.PluginInfos.ContainsKey("local.mortal.storymap"))throw new InvalidOperationException("旧寻迹江湖已加载，候选宿主拒绝重叠接入");
            catalog=BeaconCatalog.Read(NativeHostIdentity.Resource("Xunji.Catalog.json"));profile=NativeHostIdentity.Verify(catalog);
            try
            {
                hooks=new NativeInputHooks(ClosePage);
                try{observer=ConditionObserverConnection.Attach(catalog);observer.SetEnabled(false);}catch(Exception error){log?.Invoke("条件观察未连接；浏览不受影响："+error.Message);}
                SceneManager.activeSceneChanged+=SceneChanged;SceneManager.sceneUnloaded+=SceneUnloaded;
            }
            catch
            {
                try{Dispose();}catch(Exception error){log?.Invoke("接入失败后清理未完成："+error.Message);}
                throw;
            }
        }
        // 仅打开原版选档窗口。先交还输入，再于下一帧核对同一标题菜单，绝不代选槽位。
        private MenuPageContext slotOwner;
        private int slotFrame;
        private void OpenSlots(MenuPageSession.Ticket opened,NativeBeaconPage owner,MenuPageContext context)
        {
            if(disposed || slotOwner!=null || pending!=null || page!=owner || !session.IsCurrent(opened) ||
                context.Scene!="Title" || !session.Valid(NativeMenuSnapshot.Read()?.Context))return;
            ClosePage();
            if(session.Busy || stranded.Count!=0)return;
            slotOwner=context;
            slotFrame=Time.frameCount;
        }
        internal void Tick()
        {
            if(disposed)return;
            RetryStrandedDue();
            var snapshot=NativeMenuSnapshot.Read();
            if(slotOwner!=null && Time.frameCount!=slotFrame)
            {
                var owner=slotOwner;
                slotOwner=null;
                if(Time.frameCount-slotFrame<=2 && snapshot!=null && owner.SameOwner(snapshot.Context) &&
                    snapshot.Context.CanBrowse && !NativeInputLease.BlocksNative && !session.Busy && pending==null &&
                    stranded.Count==0 && snapshot.Template!=null && snapshot.Template.IsInteractable())
                {
                    snapshot.Template.onClick.Invoke();
                    return;
                }
            }
            if(lastPageWorld!=null && snapshot!=null && !lastPageWorld.SameWorld(snapshot.Context))
            {
                // 即便场景和原菜单被复用，也不能让上个档的预览、提示或待执行请求进入新档。
                ClearPending();ReleaseNotice();DropEntry();
                lastPageWorld=null;lastSelectedEvent=null;message=null;feedbackDue=false;nextEntryCheck=0;
            }
            if(pending!=null){TickHandoff(snapshot);return;}
            PollFlow(snapshot);
            if(session.Busy)
            {
                if(snapshot==null || !session.Valid(snapshot.Context) || page==null || page.Model.Closed)ClosePage();
                else{lease.Check();KeepPageOnTop(snapshot);}
            }
            if(entry!=null && (snapshot==null || !entryContext.SameOwner(snapshot.Context) || !entry.Ready))DropEntry();
            if(snapshot==null || !snapshot.Context.CanBrowse && !snapshot.PrepareRow)
            {
                entry?.Refresh(false);
                nextEntryCheck=0;entryFailures=0;
                return;
            }
            if(entry==null && Time.unscaledTime>=nextEntryCheck)
            {
                var captured=snapshot.Context;
                try
                {
                    var font=NativeTheme.FindFont();var brush=NativeTheme.FindBrush(snapshot.Template);
                    entry=new NativeMenuEntry(snapshot.Template,font,brush,()=>Open(captured),ClosePage,NativeTheme.Sound(snapshot.Template,false),NativeTheme.Sound(snapshot.Template,true),NoteEntryMiss);
                    entryContext=captured;entryFailures=0;nextEntryCheck=0;
                    lastEntryIssue=null;
                    if(entry.placedAbove!=null)log?.Invoke("菜单入口放在原菜单上方（列表里放不下）："+entry.placedAbove);
                    if(entry.captionStyle!=null)log?.Invoke("XUNJI_ENTRY_CAPTION "+entry.captionStyle);
                }
                catch(Exception error)
                {
                    // 模板宽度可能要到布局的下一帧才有效。只有持续失败才限频。
                    nextEntryCheck=Time.unscaledTime+(++entryFailures<4?0:.25f);
                    if(lastEntryIssue!=error.Message){lastEntryIssue=error.Message;if(++entryIssueLogs<=8)log?.Invoke("菜单入口暂未就绪："+error.Message);}
                }
            }
            entry?.Refresh(snapshot.Context.CanBrowse && !session.Busy && stranded.Count==0);
        }
        private void Open(MenuPageContext expected)
        {
            // 有资源没清完时不开新页，避免和残留册页重叠。
            if(disposed || session.Busy || pending!=null || stranded.Count>0){NoteEntryMiss("开册被拒");return;}
            try
            {
                var snapshot=NativeMenuSnapshot.Read();if(snapshot==null || !expected.SameOwner(snapshot.Context)){NoteEntryMiss("菜单拥有者已变");return;}
                var opened=session.Begin(snapshot.Context);if(opened==null){NoteEntryMiss("页面会话未开始");return;}ticket=opened;
                lastPageWorld=snapshot.Context;
                ReleaseNotice();
                theme=NativeTheme.Prepare(snapshot,profile);
                // 每次仍取新场景的素材，同一宿主只在诊断内容改变时写日志。
                if(theme.Diagnostic!=null && previousThemeDiagnostic!=theme.Diagnostic)
                    log?.Invoke("册页素材："+theme.Diagnostic);
                previousThemeDiagnostic=theme.Diagnostic;
                page=NativeBeaconPage.CreateForHost(snapshot.Canvas,catalog,theme.Font,theme.Paper,theme.Brush,
                    ()=>lease=new NativeInputLease(snapshot.Canvas,snapshot.Canvas.transform.Find("Xunji_BeaconPage").gameObject,snapshot.Context),
                    ()=>{if(session.IsCurrent(opened))ClosePage();},()=>observer?.Snapshot()??ConditionPanelState.Disconnected,
                    enabled=>observer?.SetEnabled(enabled),environmentLabel??snapshot.Location(catalog),theme.Hover,theme.Press,snapshot.Context.Mode,
                    execution==null?null:(Func<string,MenuExecutionState>)ExecutionState,
                    (id,restore)=>RequestExecution(opened,id,restore),execution?.Inspect(null,snapshot.Context.Scene)?.EventId??lastSelectedEvent,
                    execution==null?null:Routes(),
                    (branch,id)=>execution is IRomancePremiseExecution premises?premises.PreviewRomancePremise(branch,id):RomancePremiseOffer.Unavailable("当前执行端未提供前情调整"),
                    preview=>RequestRomancePremise(opened,preview),created=>
                    {
                        page=created;
                        created.UseMenuSkin(theme.Skin);
                        if(snapshot.Context.Scene=="Title")
                        {
                            bool empty=(newCharacter as ITitleSaveLibrary)?.IsEmpty==true;
                            created.EmptyLibrary=empty;
                            if(!empty)created.OpenTitleSlots=()=>OpenSlots(opened,created,snapshot.Context);
                        }
                        if(StoryJournal.Supports(catalog.Build))
                        {
                            created.JournalSource=()=>Xunji.ExecutionNative.NativeStoryJournal.Capture(created.Model);
                            created.JournalOwner=()=>session.IsCurrent(opened) && session.Valid(NativeMenuSnapshot.Read()?.Context);
                        }
                        created.CampusForge=snapshot.ForgeProgress();
                        created.Lodging=snapshot.Departure();
                        created.Farewell=snapshot.Farewell();
                        created.Journey=snapshot.Jiangling();
                        created.Visit=snapshot.CampusVisit();
                        created.CampusReturn=(id,submit)=>CampusReturn(opened,id,submit);
                    },
                    snapshot.Context.Mode==EntryMode.NewRole?newCharacter:null);
                if(!session.Commit(opened,NativeMenuSnapshot.Read()?.Context))throw new InvalidOperationException("打开期间原菜单拥有者变化");
                OpenCount++;
                KeepPageOnTop(snapshot);
                entry?.Refresh(false);
            }
            catch(Exception error){ClosePage();log?.Invoke("未打开事件册："+error);}
        }
        // STAGE1 实测：标题画布上册页排在第 5/6 个子物件，最后一个原版物件盖在它上面，册页看不见却占着输入。
        // 打开时和打开期间都把册页放到画布最上层。
        private static void KeepPageOnTop(NativeMenuSnapshot snapshot)
        {
            var root=snapshot?.Canvas==null?null:snapshot.Canvas.transform.Find("Xunji_BeaconPage");
            if(root!=null && root.GetSiblingIndex()!=root.parent.childCount-1)root.SetAsLastSibling();
            // STAGE1 实测（2026-11-13 第一场）：标题场景另有 Layer_1/2/3 三张全屏画布（排序 1、2、3），册页自带画布的
            // overrideSorting 在册页显示前写入，显示后被 Unity 重置为 false（日志 override=False order=0），于是被三层盖住。
            // 显示后再设：覆盖排序，排到同相机所有画布之上。
            var own=root==null?null:root.GetComponent<Canvas>();
            if(own!=null && own.isActiveAndEnabled)
            {
                int top=snapshot.Canvas.sortingOrder;
                foreach(var c in UnityEngine.Object.FindObjectsOfType<Canvas>())
                    if(c!=own && c.isActiveAndEnabled && (c.isRootCanvas || c.overrideSorting) && c.renderMode!=RenderMode.ScreenSpaceOverlay && c.sortingLayerID==snapshot.Canvas.sortingLayerID && c.sortingOrder>top && c.sortingOrder<32000)top=c.sortingOrder;
                if(!own.overrideSorting || own.sortingOrder<=top){own.overrideSorting=true;own.sortingLayerID=snapshot.Canvas.sortingLayerID;own.sortingOrder=top+1;}
            }
            // 标题画布是相机渲染（ScreenSpaceCamera），相机只画特定层；新建物件默认在 Default 层，可能被相机略过。改成和画布同一层。
            if(root!=null && root.gameObject.layer!=snapshot.Canvas.gameObject.layer)foreach(var item in root.GetComponentsInChildren<Transform>(true))item.gameObject.layer=snapshot.Canvas.gameObject.layer;
        }
        // 入口点了没开时留一条原因到游戏日志；有上限。走Debug.Log，不算菜单故障。
        private void NoteEntryMiss(string reason)
        {
            if(++entryMisses>16)return;
            var c=NativeMenuSnapshot.Read()?.Context;
            Debug.Log("XUNJI_ENTRY_MISS "+reason+" busy="+session.Busy+" pending="+(pending!=null)+" stranded="+stranded.Count+" handoff="+NativeHandoffInput.Blocks+" lease="+NativeInputLease.Held+
                (c==null?" snapshot=null":" scene="+c.Scene+" browse="+c.CanBrowse+" input="+c.InputReady+" loaded="+c.LoadingComplete+" owner="+c.OwnerReady+" stable="+c.MenuStable+" sub="+c.SubpanelOpen+" paused="+c.TimePaused+" story="+c.StoryPaused+" freeBusy="+c.FreeBusy));
        }
        // 进入方案载入失败只关掉主线页，不影响事件册浏览。
        private RouteJumpRegistry Routes()
        {try{return RouteJumpRegistry.Current;}catch(Exception error){log?.Invoke("主线进入方案未载入："+error.Message);return null;}}
        private void Release(IDisposable resource)
        {
            if(resource==null)return;
            try{resource.Dispose();}
            catch(Exception error){stranded.Add(resource);log?.Invoke("自有界面清理异常："+error.Message);}
        }
        // 运行中每秒重试一次，不写日志：首次失败已记过。
        private void RetryStrandedDue()
        {
            if(stranded.Count==0 || Time.unscaledTime<nextStrandedRetry)return;
            nextStrandedRetry=Time.unscaledTime+1;
            try{RetryStranded();}catch(AggregateException){}
        }
        private void RetryStranded()
        {
            List<Exception> errors=null;
            for(int i=stranded.Count-1;i>=0;i--)
                try{stranded[i].Dispose();stranded.RemoveAt(i);}
                catch(Exception error){(errors??(errors=new List<Exception>())).Add(error);}
            if(errors!=null)throw new AggregateException("仍未释放："+string.Join("、",stranded.Select(item=>item.GetType().Name)),errors);
        }
        private void ClosePage()
        {
            var oldPage=page;var oldLease=lease;var oldTheme=theme;var oldTicket=ticket;
            if(oldPage?.Model.SelectedId!=null)lastSelectedEvent=oldPage.Model.SelectedId;
            if(session.Open)CloseCount++;
            page=null;lease=null;theme=null;ticket=null;
            // 引用已置空，后面即使抛错也要把旧资源释放或留待重试。
            try
            {
                if(oldTicket!=null)session.End(oldTicket);
                // 普通关闭只恢复租约；仅已确认的执行交接会在后续帧调用原版继续按钮。
                if(!disposed)entry?.Refresh(true);
            }
            finally{Release(oldPage);Release(oldLease);Release(oldTheme);}
        }
        private void ReleaseEntry(){var old=entry;entry=null;entryContext=null;entryFailures=0;nextEntryCheck=0;Release(old);}
        private void DropEntry(){ClosePage();ReleaseEntry();}
        private void SceneChanged(Scene previous,Scene next){if(disposed)return;slotOwner=null;ClearPending();ReleaseNotice();DropEntry();}
        private void SceneUnloaded(Scene scene)
        {
            if(disposed)return;
            // 旧场景常在新标题已经排好后才卸载。保留现任菜单行，下一帧仍检查拥有者和模板。
            if(entryContext!=null && scene.handle!=entryContext.SceneHandle &&
                SceneManager.GetActiveScene().handle==entryContext.SceneHandle && !session.Busy && pending==null)return;
            ClearPending();ReleaseNotice();DropEntry();
        }
        // 可重复调用：成功过的步骤不再执行，失败的步骤和资源下次继续；没清完就抛错。
        public void Dispose()
        {
            disposed=true;
            if(!cleanup.Closed)PlanCleanup();
            cleanup.Dispose();
        }
        private void PlanCleanup()
        {
            cleanup.Add("交接",ClearPending);
            cleanup.Add("流程提示",ReleaseNotice);
            cleanup.Add("场景事件",()=>{SceneManager.activeSceneChanged-=SceneChanged;SceneManager.sceneUnloaded-=SceneUnloaded;});
            cleanup.Add("册页",ClosePage);
            cleanup.Add("入口",ReleaseEntry);
            cleanup.Add("页面会话",session.Dispose);
            cleanup.Add("条件观察",()=>{Release(observer);observer=null;});
            cleanup.Add("输入守卫",()=>{Release(hooks);hooks=null;});
            cleanup.Add("待重试资源",RetryStranded);
        }
    }
}
