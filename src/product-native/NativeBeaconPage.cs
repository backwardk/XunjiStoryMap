using System;
using System.Linq;
using MortalStoryMap.NativeJournal;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Xunji.Product;
namespace Xunji.ProductNative
{
    // 只接收宿主已准备好的界面与回执；本模块不持有游戏状态/执行协调器。
    public sealed partial class NativeBeaconPage:IDisposable
    {
        private readonly BeaconBrowserModel model;
        private readonly JournalWidgets widgets;
        private readonly JournalLayout layout;
        private readonly BeaconPageGeometry geometry;
        private RectTransform root,index,details;
        private readonly Action closed;
        private readonly Func<ConditionPanelState> observation;
        private readonly Action<bool> toggleObservation;
        private readonly Canvas canvas;
        private readonly EventSystem inputSystem;
        private readonly Vector2 canvasSize;
        private IDisposable inputLease;
        private Graphic notice,count,yearCaption,criticalCaption,spoilerCaption;
        private readonly INewCharacterEntry newCharacter;
        private Button overviewReturn;
        private Button currentEntry,newEntry,back,yearButton,criticalButton,conditionsButton,spoilersButton;
        private InputField search;
        private bool disposed,yearPicker;
        private int indexGeneration,detailGeneration;
        public GameObject Root=>root.gameObject;
        public BeaconBrowserModel Model=>model;
        public static NativeBeaconPage Create(Canvas canvas,BeaconCatalog catalog,Font nativeFont,Image paper,Image brush,
            Func<IDisposable> acquireInput,Action closed,Func<ConditionPanelState> observation=null,Action<bool> toggleObservation=null,
            string currentLocation="当前位置暂不可辨",Action hoverSound=null,Action pressSound=null,EntryMode? allowedEntryMode=null,
            Func<string,MenuExecutionState> executionState=null,Func<string,bool,MenuRequestReceipt> execute=null,string selectedEvent=null,RouteJumpRegistry routes=null,
            Func<string,string,RomancePremiseOffer> premisePreview=null,Func<RomancePremiseOffer,MenuRequestReceipt> premiseExecute=null,Action<NativeBeaconPage> claimed=null)
            =>CreateForHost(canvas,catalog,nativeFont,paper,brush,acquireInput,closed,observation,toggleObservation,currentLocation,hoverSound,
                pressSound,allowedEntryMode,executionState,execute,selectedEvent,routes,premisePreview,premiseExecute,claimed,null);
        public static NativeBeaconPage CreateForHost(Canvas canvas,BeaconCatalog catalog,Font nativeFont,Image paper,Image brush,
            Func<IDisposable> acquireInput,Action closed,Func<ConditionPanelState> observation=null,Action<bool> toggleObservation=null,
            string currentLocation="当前位置暂不可辨",Action hoverSound=null,Action pressSound=null,EntryMode? allowedEntryMode=null,
            Func<string,MenuExecutionState> executionState=null,Func<string,bool,MenuRequestReceipt> execute=null,string selectedEvent=null,RouteJumpRegistry routes=null,
            Func<string,string,RomancePremiseOffer> premisePreview=null,Func<RomancePremiseOffer,MenuRequestReceipt> premiseExecute=null,Action<NativeBeaconPage> claimed=null,INewCharacterEntry newCharacter=null)
        {
            if(claimed==null)throw new ArgumentNullException(nameof(claimed));
            if(canvas==null || !canvas.isActiveAndEnabled || EventSystem.current==null || !EventSystem.current.enabled || acquireInput==null)
                throw new ArgumentException("原版画布、输入系统和输入隔离必须先准备好");
            if(nativeFont==null || nativeFont.name!=JournalTypography.UnifiedFontName)throw new ArgumentException("需要原版统一完整中文字库："+JournalTypography.UnifiedFontName);
            return new NativeBeaconPage(canvas,catalog,nativeFont,paper,brush,acquireInput,closed,observation,toggleObservation,currentLocation,hoverSound,pressSound,allowedEntryMode,executionState,execute,selectedEvent,
                executionState==null?null:routes,premisePreview,premiseExecute,claimed,newCharacter);
        }
        private NativeBeaconPage(Canvas host,BeaconCatalog catalog,Font font,Image paper,Image brush,Func<IDisposable> acquire,Action onClose,
            Func<ConditionPanelState> observe,Action<bool> toggle,string location,Action hover,Action press,EntryMode? allowedEntryMode,
            Func<string,MenuExecutionState> state,Func<string,bool,MenuRequestReceipt> execute,string selectedEvent,RouteJumpRegistry routes,
            Func<string,string,RomancePremiseOffer> previewPremise,Func<RomancePremiseOffer,MenuRequestReceipt> executePremise,Action<NativeBeaconPage> claimed,INewCharacterEntry newCharacter)
        {
            executionState=state;executeRequest=execute;this.newCharacter=newCharacter;
            premisePreview=previewPremise;premiseExecute=executePremise;
            canvas=host;inputSystem=EventSystem.current;model=new BeaconBrowserModel(catalog,allowedEntryMode,routes,newCharacterRoutes:newCharacter!=null);closed=onClose;observation=observe;toggleObservation=toggle;
            if(selectedEvent!=null)model.Select(selectedEvent);
            widgets=new JournalWidgets(new JournalTypography(font),paper,brush,hover,press)
                {SelectionFill=new Color(.43f,.155f,.095f,1),AcceptPress=AcceptBookPress};
            var canvasRect=host.transform as RectTransform;if(canvasRect==null)throw new ArgumentException("宿主缺少画布矩形");
            canvasSize=canvasRect.rect.size;
            if(host.transform.Find("Xunji_BeaconPage")!=null)throw new InvalidOperationException("事件册已经打开");
            geometry=new BeaconPageGeometry(canvasRect.rect.width,canvasRect.rect.height);layout=geometry.Layout;
            Construct(()=>JournalWidgets.AllocateBox("Xunji_BeaconPage"),
                allocated=>JournalWidgets.ConfigureBox(allocated,host.transform,new JournalBox(0,0,layout.Width,layout.Height)),claimed,
                ()=>Initialize(host,catalog,acquire,location));
        }
        // 与其他宿主参数一样，仅在 claimed 回调中注入。旧入口仍能自行选取菜单素材。
        public void UseMenuSkin(NativeMenuSkin prepared)
        {
            if(root!=null || disposed || skin!=null)throw new InvalidOperationException("册页素材已确定");
            skin=prepared??throw new ArgumentNullException(nameof(prepared));
        }
        private void Initialize(Canvas host,BeaconCatalog catalog,Func<IDisposable> acquire,string location)
        {
            skin=skin??NativeMenuSkin.Find();
            palette=BeaconPalette.For(!InkOverviewEnabled && skin[MenuSkinSpec.Frame]!=null,skin[MenuSkinSpec.Plate]!=null);
            widgets.Typography.Ink=palette.Text;widgets.Decorate=SkinButton;
            root.gameObject.SetActive(false);root.anchorMin=root.anchorMax=root.pivot=new Vector2(.5f,.5f);root.anchoredPosition=Vector2.zero;root.localScale=Vector3.one*layout.Scale;
            // 自有射线层复用原EventSystem；输入租约可以只放行这个射线器。
            var overlay=root.gameObject.AddComponent<Canvas>();overlay.overrideSorting=true;overlay.sortingLayerID=host.sortingLayerID;
            if(host.sortingOrder>32760)throw new InvalidOperationException("原版画布排序没有安全余量");overlay.sortingOrder=host.sortingOrder+1;
            root.gameObject.AddComponent<GraphicRaycaster>();
            // 租约失败就销毁未显示页面，不用仅遮住画面冒充隔离原版输入。
            inputLease=acquire()??throw new InvalidOperationException("未取得原版输入隔离");
            var group=root.gameObject.AddComponent<CanvasGroup>();group.blocksRaycasts=true;group.interactable=true;
            // UI-001：取到原版大窗时，遮底用原版存读档同款 0.9 黑（MenuSkinSpec.PanelBackingAlpha）。
            var dim=root.gameObject.AddComponent<Image>();dim.color=palette.Dim;dim.raycastTarget=true;
            // N3 方案A：原版存读档同款大窗；精灵取不到时退回纯色底。
            DrawSurface(layout.Sheet);
            widgets.Label(root,"Heading",layout.Header,"寻迹江湖",42,true);
            if(!InkOverviewEnabled || location!="标题菜单")widgets.Label(root,"Location",geometry.Location,location??"当前位置暂不可辨",24);
            widgets.Button(root,"Close",geometry.Close,InkOverviewEnabled?"返回":"合卷",Back);
            conditionsButton=widgets.Button(root,"Conditions",geometry.Conditions,"剧情条件",()=>Guard(OpenConditions));
            spoilersButton=widgets.Button(root,"Spoilers",geometry.Spoilers,"",()=>Guard(()=>{model.SetSpoilers(!model.ShowSpoilers);DrawDetails(true);RefreshToolbar();}));
            spoilerCaption=Caption(spoilersButton);
            search=BeaconInputs.Create(widgets,root,"Search",geometry.Categories(false).Search,"","搜篇名、人物、地点",120,false,
                value=>Guard(()=>ApplyFilter(value,model.Year,model.CriticalOnly)),palette);
            yearButton=widgets.Button(root,"Year",geometry.Categories(false).Year,"",()=>Guard(()=>{if(model.Draft!=null)return;yearPicker=!yearPicker;characterPicker=false;DrawIndex();}));yearCaption=Caption(yearButton);
            criticalButton=widgets.Button(root,"Critical",geometry.Categories(false).Critical,"",()=>Guard(()=>ApplyFilter(model.Query,model.Year,!model.CriticalOnly)));criticalCaption=Caption(criticalButton);
            count=widgets.Label(root,"ResultCount",geometry.Categories(false).Count,"",24);
            index=JournalWidgets.Box(root,"Timeline",geometry.Categories(false).Index);
            CreateChartButton();CreateCategories();
            var strip=geometry.CatalogSource;
            if(InkOverviewEnabled)overviewReturn=widgets.Button(root,"OpenOverview",
                JournalSource==null?strip:new JournalBox(strip.X,strip.Y,160,strip.Height),"江湖总览",OpenOverview);
            if(JournalSource!=null)journalReturn=widgets.Button(root,"OpenJournal",
                InkOverviewEnabled?new JournalBox(strip.X+172,strip.Y,168,strip.Height):strip,"江湖详录",()=>Guard(OpenJournal));
            if(InkOverviewEnabled && journalReturn!=null)DeparturePanel.Align((RectTransform)journalReturn.transform);
            details=JournalWidgets.Box(root,"Details",geometry.Details);
            DrawDivider(geometry.Divider);
            notice=widgets.Label(root,"Notice",geometry.Notice,"",24);
            currentEntry=widgets.Button(root,"CurrentEntry",geometry.CurrentEntry,"沿用当前角色 · 预览",OpenCurrentAction);
            newEntry=widgets.Button(root,"NewEntry",geometry.NewEntry,newCharacter==null?"创建新角色 · 预览":"新建人物",()=>OpenDraft(EntryMode.NewRole));
            back=widgets.Button(root,"Back",geometry.Back,"返回目录",Back);
            DrawIndex();DrawDetails();RefreshToolbar();root.gameObject.AddComponent<BeaconLifetime>().Owner=this;
            root.SetAsLastSibling();root.gameObject.SetActive(true);EventSystem.current.SetSelectedGameObject(yearButton.gameObject);
            // STAGE2：墨卷总览盖在旧册页上（配置 UI/InkOverview 可关）。标题和游戏内都显示。
            OpenOverview();
        }
        private static Graphic Caption(Button button)=>button.GetComponentsInChildren<Graphic>(true).First(g=>g is Text);
        private static void Clear(Transform parent)
        {for(int i=parent.childCount-1;i>=0;i--){var child=parent.GetChild(i).gameObject;child.SetActive(false);UnityEngine.Object.Destroy(child);}}
        // 翻页、收起梗概时会复用按钮。合并同帧的确认、点击与返回，避免第二次落到新页面。
        private int handledFrame=-1;
        private bool AcceptBookPress(Button button)=>
            button!=null && button.isActiveAndEnabled && button.IsInteractable() &&
            (popup==null || button.transform.IsChildOf(popup)) && TakeBookInput();

        internal bool TakeBookInput()
        {
            if(disposed || handledFrame==Time.frameCount || inputSystem==null ||
               !inputSystem.isActiveAndEnabled || EventSystem.current!=inputSystem)return false;
            handledFrame=Time.frameCount;
            return true;
        }

        private void Guard(Action action)
        {if(disposed)return;try{action();}catch{Dispose();throw;}}
        private void Notice(string value)=>JournalTypography.Set(notice,value);
        // 视图自己的页面提示：先记下来，执行状态刷新时按 PageNoticePolicy 决定是否保留。
        private string pageNotice,inlineRoleIssue;
        private void PageNotice(string value){pageNotice=value;Notice(value);}
        private void ClearSearch()
        {
            search.SetTextWithoutNotify("");
            ApplyFilter("",0,false);
            var row=index.GetComponentsInChildren<Button>().FirstOrDefault(b=>b.IsInteractable() && b.GetComponent<JournalIndexRow>()!=null);
            if(row!=null)inputSystem.SetSelectedGameObject(row.gameObject);
            else FocusBrowser();
        }
        private void ApplyFilter(string query,int year,bool critical)
        {if(!model.Filter(query,year,critical))return;yearPicker=false;characterPicker=false;DrawIndex();DrawDetails(focusDetailId:model.SingleSearchDetailId);RefreshToolbar();}
        private void RefreshToolbar()
        {
            JournalTypography.Set(yearCaption,model.Year==0?"全部年份":"第"+model.Year+"年");
            JournalTypography.Set(criticalCaption,model.CriticalOnly?"仅看关键":"全部事件");
            JournalTypography.Set(spoilerCaption,model.ShowSpoilers?"收起后文":"看后文（剧透）");
            var browsing=model.Draft==null && !returnReview;var pending=model.Character?.Pending==true;var emptyPending=pending && !model.ReadingMode;
            search.interactable=yearButton.interactable=browsing && !emptyPending;criticalButton.interactable=browsing && !emptyPending && !model.ShowRouteIndex;
            conditionsButton.interactable=spoilersButton.interactable=browsing;
            if(overviewReturn!=null)overviewReturn.gameObject.SetActive(browsing && !model.ConditionsOpen && (model.CanReturnToPage || AtBookDestination));
            if(journalReturn!=null)journalReturn.gameObject.SetActive(!InkOverviewEnabled && browsing && !model.ConditionsOpen && !model.ChartOpen);
            RefreshCategories(browsing);
            bool chooseRoute=browsing && model.HasEventRouteChoices;
            currentEntry.gameObject.SetActive(browsing && !chooseRoute && !model.ConditionsOpen && !pending && model.AllowedEntryMode!=EntryMode.NewRole);
            newEntry.gameObject.SetActive(browsing && !chooseRoute && !model.ChartOpen && !model.ConditionsOpen && !pending && model.SelectedBranchContext==null && model.AllowedEntryMode!=EntryMode.CurrentWorld && (!model.RouteMode || newCharacter!=null));
            if(!SmallSheet && model.AllowedEntryMode==EntryMode.NewRole)((RectTransform)newEntry.transform).anchoredPosition=new Vector2(506,-(layout.Height-116));
            if(personLeaf==null && returnBook!=null && pagePositions.Count==0 && (!AtBookDestination || model.ChartOpen))returnBook=null;
            currentEntry.interactable=newEntry.interactable=model.SelectedId!=null;
            back.gameObject.SetActive(!CoverBond && (!browsing || model.ConditionsOpen || model.CanReturnToPage || AtBookDestination));
            JournalTypography.Set(Caption(back),model.Draft!=null?"取消设定并返回":(model.CanReturnToPage || AtBookDestination)?"返回上页":"返回目录");
            RefreshExecutionToolbar(browsing);RefreshChartToolbar(browsing);
            if(OnPersonLeaf)LeafToolbar();
            else if(OnChapter)ChapterToolbar();
            else if(SmallSheet && model.ConditionsOpen)back.gameObject.SetActive(false);
            else if(CompactPath)
            {
                overviewReturn?.gameObject.SetActive(false);
                back.gameObject.SetActive(false);
            }
            var reason=model.NewRoleIssue;
            if(newCharacter!=null)JournalTypography.Set(Caption(newEntry),inlineRoleIssue!=null?(CanReadAtTitle?"须先读档":"须有存档"):"新建人物");
            if(browsing && !model.ConditionsOpen && model.AllowedEntryMode==EntryMode.NewRole && !string.IsNullOrEmpty(reason))
            {
                newEntry.interactable=false;
                if(reason!=inlineRoleIssue)Notice(reason);
            }
        }
        internal void Back()=>Guard(()=>
        {
            if(HandlePopupBack())return;
            if(shelfRoot!=null){BackJournal();return;}
            if(overview!=null){ReturnCover();return;}
            if(openSynopsis!=null){ToggleSynopsis(openSynopsis);return;}
            if(returnReview){returnReview=false;DrawIndex(keepScroll:true);DrawDetails();}
            else if(model.Draft!=null)
            {
                if(RoleSheet && reviewing){reviewing=false;DrawDetails();return;}
                var trigger=model.Draft.Mode==EntryMode.CurrentWorld?currentEntry:newEntry;
                model.CancelDraft();reviewing=false;groups.Clear();
                if(personLeaf?.Preview==true && RestorePersonLeaf())return;
                DrawIndex(keepScroll:true);DrawDetails();
                if(coverPreview){coverPreview=false;OpenOverview();return;}
                if(trigger!=null && trigger.isActiveAndEnabled && trigger.IsInteractable())
                    inputSystem.SetSelectedGameObject(trigger.gameObject);
                else if(conditionsButton!=null && conditionsButton.isActiveAndEnabled)
                    inputSystem.SetSelectedGameObject(conditionsButton.gameObject);
            }
            else if(model.ConditionsOpen)
            {
                model.CloseConditions();DrawDetails();
                if(conditionsButton.isActiveAndEnabled)inputSystem.SetSelectedGameObject(conditionsButton.gameObject);
            }
            else if(branchPicker){branchPicker=false;DrawDetails(true);}
            else if(yearPicker || characterPicker){yearPicker=characterPicker=false;DrawIndex();}
            else if(model.ChartOpen)ToggleChart();
            else if(personLeaf!=null && pagePositions.Count==0 && BackPersonLeaf())return;
            else if(BackChapter())return;
            else if(BackToBook())return;
            else if(model.ReturnToPage())RestorePagePosition();
            else if(InkOverviewEnabled)
            {
                OpenOverview();
                if(overview==null)Dispose();
            }
            else Dispose();
        });
        internal void CheckHost(){if(!disposed && (canvas==null || !canvas.isActiveAndEnabled || EventSystem.current!=inputSystem || inputSystem==null || !inputSystem.enabled || ((RectTransform)canvas.transform).rect.size!=canvasSize))Dispose();}
    }
}
