using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using Mortal.Core;
using Mortal.Free;
using Mortal.Story;
using UnityEngine;
using UnityEngine.SceneManagement;
using Xunji.Execution;
using Xunji.Product;
namespace Xunji.ExecutionNative
{
    // 候选运行桥；不含BepInPlugin/Awake/PatchAll，浏览宿主不会自动装载本桥。
    public sealed partial class NativeExecutionConnection:IDisposable
    {
        private const string Owner="local.mortal.storymap.execution.lifecycle";
        private static NativeExecutionConnection active;
        private readonly Harmony harmony=new Harmony(Owner);
        private readonly NativeExecutionPort port;
        private readonly ExecutionSession<GameSave,RuntimeAttachment> session;
        private readonly NativeSourceObserver source=new NativeSourceObserver();
        private readonly NativeSourceSeal sourceSeal;
        private readonly BeaconCatalog sourceCatalog;
        internal BeaconCatalog RomanceCatalog=>sourceCatalog;
        internal long WorldGeneration {get;private set;}
        internal object NewCharacterStart {get;private set;}
        public SourceTraceSnapshot SourceTrace=>sourceSeal.Snapshot();
        // CL-015R1：测试宿主返回后核对用；未挂或未与来源快照绑定时为 null（核对方不推断淘汰）。
        internal StoryLogAppendWitness ReadLogWitness(StoryLogState origin)=>port.LogWitness?.Read(origin);
        internal PreScriptOrigin<GameSave,RuntimeAttachment,GlobalSnapshot> ReadSourceOrigin()=>sourceSeal.ReadOrigin(source.Start);
        internal CheckpointCountWitness[] ReadSourceCheckpoints()=>sourceSeal.ReadCheckpoints(source.Start);
        private readonly Action<string> notify;
        private float deadline;private bool disposed,freePrepared;
        internal Action<string> StoryHandedOff;
        internal Action<SourceCursor> StoryStarted;
        internal Action ExternalLoadStarting;
        [System.Diagnostics.Conditional("XUNJI_READ_AUDIT")]
        private void TraceRead(string kind,string stage){}
        // v0.38 产品一去不回：目标首脚本核对后立即交还原版。只有测试宿主（AttachIsolated）能打开保留来源，用来做返回核对。
        internal bool RetainOriginForValidation {get;private set;}
        public string Status=>ContinuationActive?continuation.Session.Status:session.Status;
        public ExecutionPhase Phase=>session.Phase;
        public SourceBoundarySnapshot Source=>source.Read();
        private void Publish(){try{notify?.Invoke(Status);}catch{/* 展示回调失败不能替换原版异常或改变恢复事务。 */}}
        public static NativeExecutionConnection Attach(BeaconCatalog catalog,Action<string> status)
        {
            if(!ExecutionAvailability.RuntimeAccepted)throw new InvalidOperationException(ExecutionAvailability.Explanation);
            return new NativeExecutionConnection(catalog,status);
        }
        private NativeExecutionConnection(BeaconCatalog catalog,Action<string> status)
        {
            if(active!=null)throw new InvalidOperationException("已有执行连接");
            NativeExecutionIdentity.Verify(catalog);sourceCatalog=catalog;port=new NativeExecutionPort(catalog);session=new ExecutionSession<GameSave,RuntimeAttachment>(port);notify=status;sourceSeal=new NativeSourceSeal(catalog);choices=new NativeChoiceCallbacks(()=>source.Current);
            try
            {
                PatchStory();
                PatchSourceText();
                PatchSourceTrace();
                PatchRoutines();PatchReadReplay();PatchChoices();PatchBattle();
                Patch(typeof(FreeManager),"Start",nameof(BeforeFreeStart));
                Patch(typeof(FreeManager),"UpdateMissionStatus",nameof(BeforeMissionStatus));
                Patch(typeof(FreeManager),"TriggerMissionDialogs",nameof(BeforeMissionDialogs));
                Patch(typeof(PlayerStatManagerData),"UpdateGameTime",nameof(BeforeReturnMutation));
                Patch(typeof(PlayerStatManagerData),"SetStartScript",nameof(BeforeReturnMutation),typeof(string));
                Patch(typeof(ShopDatabase),"UpdateItemFromMission",nameof(BeforeShopRefresh));
            Patch(typeof(PositionController),"OnPositionClick",nameof(BeforeFreeActivity));
                PatchExternalLoad("ExecuteLoadGameData",typeof(GameSave));
                PatchExternalLoad("NewGameData");
                PatchPlayerRead("LoadGameData");
                PatchPlayerRead("AutoLoadGameData",typeof(string));
                Patch(typeof(LoadSlotPanel),"OnTitleClick",nameof(BeforeTitleSlot));
                Patch(typeof(RecentSaveSlotPanel),"OnTitleClick",nameof(BeforeTitleSlot));
                Patch(typeof(AutoSaveSlotPanel),"OnTitleClick",nameof(BeforeTitleSlot));
                battleDefeatScene=0;active=this;SceneManager.activeSceneChanged+=OnScene;
            }
            catch{harmony.UnpatchSelf();throw;}
        }
        private void Patch(Type type,string name,string callback,params Type[] args)
        {
            var method=NativeFields.Method(type,name,args);
            if(Harmony.GetPatchInfo(method)?.Owners.Count>0)throw new InvalidOperationException("生命周期已有补丁："+name);
            harmony.Patch(method,prefix:new HarmonyMethod(typeof(NativeExecutionConnection),callback));
        }
        private void PatchExternalLoad(string name,params Type[] args)
        {
            var method=NativeFields.Method(typeof(SaveSystem),name,args);
            if(Harmony.GetPatchInfo(method)?.Owners.Count>0)throw new InvalidOperationException("读档已有补丁："+name);
            harmony.Patch(method,prefix:new HarmonyMethod(typeof(NativeExecutionConnection),nameof(BeforeExternalLoad)),
                finalizer:new HarmonyMethod(typeof(NativeExecutionConnection),nameof(AfterExternalLoad)));
        }
        private void PatchStory()
        {
            var method=NativeFields.Method(typeof(LuaManager),"ExecuteLuaScript");
            if(Harmony.GetPatchInfo(method)?.Owners.Count>0)throw new InvalidOperationException("剧情执行已有补丁");
            harmony.Patch(method,prefix:new HarmonyMethod(typeof(NativeExecutionConnection),nameof(BeforeScript)),
                finalizer:new HarmonyMethod(typeof(NativeExecutionConnection),nameof(AfterScript)));
        }
        private void PatchSourceText()
        {
            var method=NativeFields.Method(typeof(LuaManager),"GetStoryText",typeof(string));
            if(Harmony.GetPatchInfo(method)?.Owners.Count>0)throw new InvalidOperationException("剧情文本已有补丁，来源观察不叠加");
            harmony.Patch(method,prefix:new HarmonyMethod(typeof(NativeExecutionConnection),nameof(SourceTextStarting)),
                postfix:new HarmonyMethod(typeof(NativeExecutionConnection),nameof(SourceTextObserved)),
                finalizer:new HarmonyMethod(typeof(NativeExecutionConnection),nameof(SourceTextFinished)));
        }
        private static void SourceTextObserved(LuaManager __instance,string __0)
        {
            var self=active;if(self==null)return;self.source.Text(__instance,__0);
            self.continuation?.RecordChoiceReplay("Text",__0,"");
            try{if(NativeSourceObserver.Owns(__instance))self.sourceSeal.Record(self.source.Start,"Text",__0,"");}
            catch{self.sourceSeal.Invalidate("文本来源观察失败");}
        }
        public void Enter(EntryTarget target)
        {
            if(disposed)throw new ObjectDisposedException(nameof(NativeExecutionConnection));
            if(ContinuationActive)throw new InvalidOperationException("首句续接尚未结束，不叠加Free体验");
            // 出发前进度备份随返回功能摘掉（v0.38，源码在 artifacts/retired-route-return/）。
            // CL-015R1：只有保留来源的受控测试连接才挂回想追加见证（交还核对要用）；产品单向放行不挂。新出发前先解绑旧见证。
            port.LogWitness?.Dispose();port.LogWitness=null;
            if(RetainOriginForValidation)port.LogWitness=NativeStoryLogWitness.Arm();
            try{session.Begin(target);}
            catch{port.LogWitness?.Dispose();port.LogWitness=null;throw;}
            deadline=Time.unscaledTime+90;
            Publish();
        }
        // 只给测试宿主核对用；产品没有调用入口，且不保留来源时会话已空闲，这里直接拒绝。
        internal void ReturnToOrigin()
        {
            if(disposed)throw new ObjectDisposedException(nameof(NativeExecutionConnection));
            if(!RetainOriginForValidation)throw new InvalidOperationException("产品不提供返回原路线");
            if(ContinuationActive)throw new InvalidOperationException("首句候选不通过Free返回入口提交");freePrepared=false;session.Return();deadline=Time.unscaledTime+90;Publish();
        }
        // 目标已核对：不保留来源时交还原版（释放保护、丢弃来源），之后原版存档、死亡、读档都照原版。
        private void ReleaseToNativeIfOneWay()
        {
            if(RetainOriginForValidation)return;
            if(continuation!=null && continuation.Session.Phase==ContinuationPhase.FollowingTarget){continuation.Session.Release();continuation=null;Publish();return;}
            if(session.Phase==ExecutionPhase.FollowingNative)
            {
                // 同一章可有几种前情。交还原版时只把玩家选中的那一条交给战斗观察者。
                var origin=port.PendingBranchId??port.PendingEventId;
                session.Release(port.PendingTicket);
                port.ClearPending();
                StoryHandedOff?.Invoke(origin);
                Publish();
            }
        }
        public void Tick()
        {
            if(disposed)return;
            continuation?.Tick();
            if((Phase==ExecutionPhase.LoadingTarget || Phase==ExecutionPhase.Returning) && Time.unscaledTime>deadline)
            {session.Timeout(session.Ticket);Publish();}
            if(Phase==ExecutionPhase.Returning && freePrepared && NativeExecutionPort.StableFree())
            {
                if(session.ReturnReady(port.PendingTicket))port.ClearPending();
                Publish();
            }
        }
        private static bool BeforeScript(LuaManager __instance)
        {
            var self=active;if(self==null || self.disposed)return true;
            var previous=self.source.Start;
            self.source.Starting(__instance);
            self.routines.Starting(__instance,self.source.Start);
            // 只交出当前原版调用新产生的起点，旧环境迟到时不复用上一段。
            var observed=self.source.Start;
            if(ReferenceEquals(previous,observed))observed=null;
            if(self.ContinuationActive)
            {
                self.sourceSeal.Invalidate("首句候选中的脚本不封作新来源");var allowed=self.continuation.BeforeScript(__instance);
                if(allowed)try{self.ReleaseToNativeIfOneWay();}catch(Exception error){self.continuation?.Session.Fail(error);self.Publish();return false;}
                return allowed;
            }
            if(self.Phase==ExecutionPhase.Idle)
            {
                self.sourceSeal.Begin(__instance,self.source.Start);
                if(observed!=null)self.StoryStarted?.Invoke(observed);
            }
            else self.sourceSeal.Invalidate("执行会话中的脚本不作来源封存");
            if(self.Phase==ExecutionPhase.RecoveryRequired || self.Phase==ExecutionPhase.Returning)return false;
            if(self.Phase!=ExecutionPhase.LoadingTarget)return true;
            try
            {
                if(__instance!=NativeFields.Existing<LuaManager>() || !__instance.isActiveAndEnabled || __instance.gameObject.scene.handle!=SceneManager.GetActiveScene().handle)throw new InvalidOperationException("首脚本回调不属于当前剧情场景");
                var script=NativeFields.Get<string>(NativeFields.Existing<PlayerStatManagerData>(),"_currentStoryScript");
                self.port.VerifyScriptResource(__instance,script);self.port.ApplyBeforeTarget();
                var result=self.session.BeforeTargetScript(self.port.PendingTicket,script);self.Publish();
                if(result)
                {
                    self.ReleaseToNativeIfOneWay();
                    if(self.Phase==ExecutionPhase.Idle)self.StoryStarted?.Invoke(observed);
                }
                return result;
            }
            catch(Exception error){self.session.NativeFailed(self.port.PendingTicket,error);self.Publish();return false;}
        }
        // 超时/失败也不能放行迟到的来源初始化去重播任务效果。
        private static bool Restoring=>active!=null && active.port.Returning && (active.Phase==ExecutionPhase.Returning || active.Phase==ExecutionPhase.RecoveryRequired);
        private static Exception AfterScript(Exception __exception)
        {
            if(__exception!=null && active!=null){active.sourceSeal.Invalidate("首脚本执行异常");if(active.ContinuationActive)active.continuation.Session.Fail(__exception);else active.session.NativeFailed(active.port.PendingTicket,__exception);active.Publish();}
            return __exception;
        }
        private static bool BeforeReturnMutation()=>!Restoring;
        // Story商店面板Awake会按年月补货；切换现场的初始化不能改变带入库存。
        // 首脚本通过后立刻恢复原版行为，正常剧情、新月份及实际购物不被接管。
        private static bool BeforeShopRefresh()=>active==null || (active.Phase!=ExecutionPhase.LoadingTarget && !Restoring && active.continuation?.LoadingScene!=true);
        // CL-003：执行在途时拒绝 Free 地点点击，免得地点活动在目标装载后改写故事脚本（见 ExecutionGuards）。
        public static int RefusedFreeActivities {get;private set;}
        // CL-004：册页交接武装期间（NativeMenuContinuation.ArmHandoff 到 DisarmHandoff）。
        internal static bool HandoffArmed;
        private static bool BeforeFreeActivity()
        {
            if(active==null || ExecutionGuards.AllowsFreeActivity(active.Phase,Restoring,active.continuation?.LoadingScene==true,HandoffArmed))return true;
            RefusedFreeActivities++;return false;
        }
        private static bool BeforeFreeStart()
        {
            if(!Restoring)return true;
            if(active.Phase!=ExecutionPhase.Returning)return false;
            try{active.port.ApplyBeforeFreeStart();active.freePrepared=true;return true;}
            catch(Exception error){active.session.NativeFailed(active.port.PendingTicket,error);active.Publish();return false;}
        }
        private static bool BeforeMissionStatus(FreeManager __instance)
        {
            if(!Restoring)return true;
            // 来源限定无待播任务对白；恢复时不重新构造已经消费过的启动队列。
            NativeFields.Set(__instance,"_currentStartDialogs",new List<MissionDialogItem>());
            NativeFields.Set(__instance,"_currentAlertDialogs",new List<MissionDialogItem>());
            NativeFields.Get<GameDateTimeText>(__instance,"_timeText").UpdateText();return false;
        }
        private static bool BeforeMissionDialogs(FreeManager __instance)
        {
            if(!Restoring)return true;
            if(active.Phase!=ExecutionPhase.Returning)return false;
            NativeFields.Set(__instance,"<IsProcessing>k__BackingField",false);return false;
        }
        // 原版先 SetSlot 再读档。若只拦下 SetSlot，原版可能按上一槽继续，必须整次放行或拒绝。
        private static bool BeforeTitleSlot(object __instance)
        {
            if(!NativeWriteScope.Active)return true;
            var self=active;
            if(self==null || self.RetainOriginForValidation || self.reading!=null ||
               !(__instance is MonoBehaviour panel) || panel==null || !panel.isActiveAndEnabled ||
               panel.gameObject.scene.handle!=SceneManager.GetActiveScene().handle ||
               !NativeExecutionPort.StableTitle() || NativeFields.Existing<SceneController>().IsPrepare)return false;
            for(int i=0;i<SceneManager.sceneCount;i++)
            {
                var scene=SceneManager.GetSceneAt(i);
                if(scene.isLoaded && scene.name!="Title")return false;
            }
            try
            {
                if(self.ContinuationActive)
                {
                    self.continuation.Session.DiscardAtTitle();
                    self.ClearFinishedContinuation();
                }
                else self.session.DiscardAtTitle();
                self.port.ClearPending();
                self.TraceRead("Title",NativeWriteScope.Active?"blocked":"discarded");
                return !NativeWriteScope.Active;
            }
            catch(Exception error){Debug.LogWarning("XUNJI_TITLE "+error.Message);return false;}
            finally{self.Publish();}
        }
        // 手动、自动档都先解析，随后装入世界，最后才读取原版剧情记录。
        // 序章恢复和回想快照也调用 ExecuteLoadGameData，不能以该调用单独认定换档。
        private sealed class PlayerRead
        {
            internal NativeExecutionConnection Owner;
            internal string Kind;
            internal bool Applying;
        }
        private PlayerRead reading;
        private void PatchPlayerRead(string name,params Type[] args)
        {
            var method=NativeFields.Method(typeof(SaveSystem),name,args);
            if(Harmony.GetPatchInfo(method)?.Owners.Count>0)throw new InvalidOperationException("读档已有补丁："+name);
            harmony.Patch(method,prefix:new HarmonyMethod(typeof(NativeExecutionConnection),nameof(BeginPlayerRead)),
                finalizer:new HarmonyMethod(typeof(NativeExecutionConnection),nameof(EndPlayerRead)));
        }
        private static void BeginPlayerRead(MethodBase __originalMethod,out PlayerRead __state)
        {
            __state=null;var self=active;
            if(self==null || self.port.OwnedLoad || self.continuation?.OwnedLoad==true)return;
            if(self.reading!=null)throw new InvalidOperationException("上一份存档还没读完。");
            __state=self.reading=new PlayerRead{Owner=self,Kind=__originalMethod.Name};
            self.TraceRead(__state.Kind,"start");
        }
        private static Exception EndPlayerRead(Exception __exception,PlayerRead __state)
        {
            if(__state==null)return __exception;
            var self=__state.Owner;
            if(self.reading!=__state)return __exception;
            self.reading=null;
            if(self==active && __state.Applying)self.FinishPlayerLoad(__exception);
            self.TraceRead(__state.Kind,__exception!=null?"failed":self!=active?"detached":__state.Applying?"applied":"empty");
            return __exception;
        }
        private static void BeforeExternalLoad(MethodBase __originalMethod,out NativeExecutionConnection __state)
        {
            __state=null;var self=active;if(self==null || self.port.OwnedLoad || self.continuation?.OwnedLoad==true)return;
            bool fresh=__originalMethod.Name=="NewGameData";
            if(!fresh && self.reading==null){self.TraceRead("ExecuteLoadGameData","snapshot");return;}
            if(self.reading!=null && (fresh || self.reading.Applying))throw new InvalidOperationException("读档时不能再次换档。");
            self.NewCharacterStart=null;
            self.ExternalLoadStarting?.Invoke();
            self.WorldGeneration++;self.sourceSeal.Invalidate("原版主动换档，撤销旧来源");
            bool interrupted=self.ContinuationActive && self.continuation.Session.BeforeExternalLoad();
            interrupted=self.session.BeforeExternalLoad() || interrupted;
            if(interrupted)self.port.ClearPending();
            if(fresh)__state=self;
            else self.reading.Applying=true;
            self.TraceRead(fresh?"NewGameData":self.reading.Kind,interrupted?"interrupted":"applying");
            self.Publish();
        }
        private static Exception AfterExternalLoad(Exception __exception,NativeExecutionConnection __state)
        {
            // 新建人物没有外层读档。手动档和自动档要等 EndPlayerRead 收到整次读取的结果。
            if(__state!=null && __state==active)
            {
                __state.FinishPlayerLoad(__exception);
                if(__exception==null && __state.Phase==ExecutionPhase.Idle && !__state.ContinuationActive)
                    __state.NewCharacterStart=new object();
                __state.TraceRead("NewGameData",__exception==null?"applied":"failed");
            }
            return __exception;
        }
        private void FinishPlayerLoad(Exception error)
        {
            try
            {
                continuation?.Session.ExternalLoadFinished(error);
                session.ExternalLoadFinished(error,!RetainOriginForValidation);
                if(error==null && !RetainOriginForValidation && continuation?.Session.Phase==ContinuationPhase.Abandoned)
                    ClearFinishedContinuation();
            }
            finally{Publish();}
        }
        private void OnScene(Scene before,Scene after)
        {
            WorldGeneration++;sourceSeal.Invalidate("活动场景已变更");
            if(after.name=="Title" && !RetainOriginForValidation)
            {
                NewCharacterStart=null;
                ExternalLoadStarting?.Invoke();
            }
            session.NativeSceneObserved(session.Ticket,after.name);
        }
        public void Dispose()
        {
            if(disposed)return;
            if(session.Protected || Phase==ExecutionPhase.RecoveryRequired || ContinuationActive || continuation?.Protected==true)throw new InvalidOperationException("必须完成来源恢复或主动读档，不能带着未恢复世界撤掉保护");
            SceneManager.activeSceneChanged-=OnScene;harmony.UnpatchSelf();port.LogWitness?.Dispose();port.LogWitness=null;active=null;HandoffArmed=false;disposed=true;battleDefeatScene=0;
        }
    }
}
