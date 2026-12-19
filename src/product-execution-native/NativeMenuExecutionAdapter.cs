using System;
using Xunji.Execution;
using Xunji.Product;
namespace Xunji.ExecutionNative
{
    // 复用已建立的执行连接；不自行开启准入、安装补丁或创建新人物。
    // v0.38 产品摘掉返回原路线：只接受进入；返回只留给测试宿主核对（ValidationRestore，须保留来源）。
    public sealed partial class NativeMenuExecutionAdapter:IMenuExecution,IMenuHandoffExecution,IMenuFlowReadiness,ICampusAppointment
    {
        private readonly NativeExecutionConnection connection;
        private readonly string build;
        private string eventId;
        private bool returning;
        public NativeMenuExecutionAdapter(NativeExecutionConnection runtime,BeaconCatalog catalog)
        {
            connection=runtime??throw new ArgumentNullException(nameof(runtime));
            MenuEntryRegistry.Current.ValidateCatalog(catalog);build=catalog.Build;
            connection.ExternalLoadStarting+=ForgetWorld;
        }
        private void ForgetWorld()
        {
            eventId=null;returning=false;
            DisarmHandoff();
        }
        public bool DueNextTurn(string route)=>NativeRouteJump.DueNextTurn(route);
        public bool Ready=>HandoffReady();
        public MenuExecutionState Inspect(string selected,string scene)
        {
            var finite=InspectContinuation(selected,scene);if(finite!=null)return finite;
            if(connection.Phase==ExecutionPhase.Idle && scene=="Story")
            {
                var kind=EligibleStory(selected,out var issue);
                if(issue!=null)return new MenuExecutionState(false,false,false,issue,MenuJourneyStage.Unavailable,selected);
                if(kind!=FiniteStorySource.None)return StoryMenuPolicy.Ready(selected,kind);
            }
            var phase=connection.Phase;
            var stage=phase==ExecutionPhase.Idle?(returning?MenuJourneyStage.Returned:MenuJourneyStage.Ready):
                phase==ExecutionPhase.FollowingNative?MenuJourneyStage.InStory:
                phase==ExecutionPhase.Returning?MenuJourneyStage.Returning:
                phase==ExecutionPhase.RecoveryRequired?MenuJourneyStage.RecoveryRequired:
                phase==ExecutionPhase.Preparing || phase==ExecutionPhase.LoadingTarget?MenuJourneyStage.Entering:MenuJourneyStage.Unavailable;
            var state=MenuExecutionPolicy.Journey(selected,scene,stage,eventId,phase==ExecutionPhase.Idle && scene=="Story"?connection.Source:null);
            if(state.CanEnter && scene=="Free" && NativeRouteJump.StudyIssue(selected) is string issueStudy)
                return new MenuExecutionState(false,false,false,issueStudy,state.Stage,state.EventId);
            if(state.CanEnter && scene=="Free" && branchArmed==null && !RouteJumpRegistry.IsRoute(selected) &&
               MenuEntryRegistry.Current.DirectDateIssue(selected,NativeRouteJump.CurrentDate) is string missed)
                return new MenuExecutionState(false,false,false,missed,state.Stage,state.EventId);
            if(state.CanEnter && scene=="Free" && RouteJumpRegistry.IsRoute(selected))
            {
                var issue=RouteJumpRegistry.Current.Find(selected,build)?.UnavailableReason(NativeRouteJump.CurrentFlag,NativeRouteJump.CurrentAffinity,NativeRouteJump.CurrentSideMission,NativeRouteJump.DeadlineOpen,NativeRouteJump.CurrentDate,NativeRouteJump.OriginalStepOpen);
                issue=NativeRouteJump.AppointmentReason(selected,issue);
                if(issue!=null)return new MenuExecutionState(false,false,false,issue,state.Stage,state.EventId);
                state=state.ReviewDefeat(selected,scene,NativeRouteJump.CurrentFlag);
            }
            return branchArmed==null?state:MenuExecutionPolicy.IndependentBranch(selected,scene,state,branchArmed.Context);
        }
        // 测试宿主：停在死亡结局或战役阵亡面板时，可否由测试直接换回来源做核对。
        internal bool DeathRestoreReady=>connection.RetainOriginForValidation && eventId!=null && connection.Phase==ExecutionPhase.FollowingNative && !connection.ContinuationActive &&
            (NativeExecutionPort.StableDeathScene() || NativeExecutionPort.StableBattleDefeat());
        internal bool TitleRestoreReady=>connection.RetainOriginForValidation && eventId!=null && connection.Phase==ExecutionPhase.FollowingNative && !connection.ContinuationActive && NativeExecutionPort.StableTitle();
        // 只给测试宿主：保留来源时换回来源并完整核对；产品界面没有调用入口。
        internal void ValidationRestore(string selected)
        {
            if(!connection.RetainOriginForValidation)throw new InvalidOperationException("产品不提供返回原路线");
            if(connection.Continuation?.Session.Phase==ContinuationPhase.FollowingTarget)
            {if(!connection.Continuation.CanReturn)throw new InvalidOperationException("目标尚未回到稳定Free");connection.ReturnFirstLineCandidate();returning=true;return;}
            if(selected!=eventId || connection.Phase!=ExecutionPhase.FollowingNative)throw new InvalidOperationException("没有可核对的来源");
            connection.ReturnToOrigin();returning=true;
        }
        public void Execute(string selected,bool restore)
        {
            if(restore)throw new MenuExecutionRejectedException("这一版不提供返回原路线。");
            if(!Ready)throw new MenuExecutionRejectedException("原菜单还没放开，或原来的话头已经变了。这次先不动身。");
            var premise=ConsumeRomancePremise(selected);
            var branch=ConsumeRomanceBranch(selected);
            if(ExecuteContinuation(selected))return;
            var state=Inspect(selected,"Free");
            if(branch!=null)state=MenuExecutionPolicy.IndependentBranch(selected,"Free",state,NativeRomanceContext.Find(connection.RomanceCatalog,branch.BranchId));
            if(!state.CanEnter)throw new MenuExecutionRejectedException(state.Message);
            var previous=eventId;eventId=selected;returning=false;
            try
            {
                connection.ClearFinishedContinuation();
                connection.Enter(RouteJumpRegistry.IsRoute(selected)?NativeRouteJump.Target(selected,build):new EntryTarget(selected,branch?.Script??MenuEntryRegistry.Current.Find(selected,build).Script,build,romancePremise:premise,romanceBranch:branch));
            }
            catch{if(connection.Phase==ExecutionPhase.Idle)eventId=previous;throw;}
        }
    }
}
