using System;
using Xunji.ExecutionNative;
using Xunji.Product;
namespace Xunji.ExecutionHost
{
    // CL-020-R1：停用收尾期间菜单还要 Tick（反馈、页面失效、未启动交接到期），但不能受理新进入。
    // 闸门只把“本来可进入”改为不可进入，不靠“桥不在 Idle 时原逻辑自然不放行”。
    // 已不可进入的状态原样返回，恢复提示和阶段不变；Disarm 与只读查询继续转发，已开始的事务只由桥推进，这里不碰。
    internal sealed class ExecutionEntryGate:IMenuExecution,IMenuHandoffExecution,IMenuFlowReadiness,IRomancePremiseExecution,IRomanceBranchExecution,ICampusAppointment
    {
        private const string Closing="这会儿还不能出发，稍等片刻。";
        private readonly NativeMenuExecutionAdapter inner;private readonly Func<bool> permission;
        internal bool Open {get;set;}=true;
        internal NativeMenuExecutionAdapter Inner=>inner;
        internal ExecutionEntryGate(NativeMenuExecutionAdapter adapter):this(adapter,null){}
        internal ExecutionEntryGate(NativeMenuExecutionAdapter adapter,Func<bool> permission){inner=adapter??throw new ArgumentNullException(nameof(adapter));this.permission=permission;}
        private bool Allowed {get{if(!Open)return false;try{return permission==null || permission();}catch{return false;}}}
        private MenuExecutionState Gate(MenuExecutionState state)
            =>Allowed || state==null || !state.CanEnter && !state.CanReturn?state:new MenuExecutionState(state.Active,false,false,Closing,state.Stage,state.EventId);
        private void Require(){if(!Allowed)throw new MenuExecutionRejectedException(Closing);}
        public bool Ready=>Allowed && inner.Ready;
        public bool DueNextTurn(string route)=>Allowed && inner.DueNextTurn(route);
        public MenuExecutionState Inspect(string eventId,string scene)=>Gate(inner.Inspect(eventId,scene));
        public void Execute(string eventId,bool returning){Require();inner.Execute(eventId,returning);}
        public void ArmHandoff(string selected,bool returning){Require();inner.ArmHandoff(selected,returning);}
        public void DisarmHandoff()=>inner.DisarmHandoff();
        public string HandoffIssue=>Allowed?inner.HandoffIssue:Closing;
        public bool FeedbackReady=>inner.FeedbackReady;
        public RomancePremiseOffer PreviewRomancePremise(string branchId,string eventId)=>inner.PreviewRomancePremise(branchId,eventId);
        public void ArmRomancePremise(RomancePremiseOffer preview){Require();inner.ArmRomancePremise(preview);}
        public MenuExecutionState InspectRomanceBranch(string branchId,string eventId,string scene,bool preserving)
            =>Gate(inner.InspectRomanceBranch(branchId,eventId,scene,preserving));
        public void ArmRomanceBranch(string branchId,string eventId,RomancePremiseOffer adjustment){Require();inner.ArmRomanceBranch(branchId,eventId,adjustment);}
    }
}
