using System;
using Mortal.Core;
using UnityEngine;
using UnityEngine.UI;
using Xunji.Product;
namespace Xunji.ProductHost
{
    internal sealed partial class NativeMenuConnection
    {
        private readonly IMenuExecution execution;
        private MenuHandoff pending;
        private string pendingLinanDetail;
        private bool pendingZhuLastStand;
        private bool pendingYeAid;
        private bool pendingStudyRequest;
        private NativeHandoffInput handoffInput;
        private Fungus.MenuDialog campusMenu;
        private bool CampusReturn(MenuPageSession.Ticket expected,string id,bool submit)
        {
            if(disposed || pending!=null || stranded.Count!=0 || !session.IsCurrent(expected) || page==null ||
                page.Model.SelectedId!=id || page.Model.Draft!=null || page.PopupOpen || page.Model.SelectedBranchContext!=null ||
                !(execution is ICampusAppointment appointment))return false;
            try
            {
                var source=NativeMenuSnapshot.Read();
                var menu=Fungus.MenuDialog.ActiveMenuDialog;
                if(source==null || source.Context.Scene!="Story" || !session.Valid(source.Context) ||
                   menu==null || menu.DisplayedOptionsCount<=0 || !appointment.DueNextTurn(id))return false;
                var state=ExecutionState(id);
                var detail=page.Model.LinanDetail;
                if(state==null || state.Active || state.CanEnter || detail!=null && KongtongVisit.Issue(detail,source.CampusVisit())!=null)return false;
                if(!submit)return true;
                handoffInput=new NativeHandoffInput();
                campusMenu=menu;
                pendingLinanDetail=detail;
                pending=new MenuHandoff(source.Context,id,false,Time.frameCount,Time.unscaledTime);
                message=null;ClosePage();return true;
            }
            catch(Exception error)
            {
                if(submit)ClearFailedHandoff(error,"回校内未成");
                else log?.Invoke("校内约期未明："+error.Message);
                return false;
            }
        }
        private void ClearPending()
        {
            pending=null;pendingLinanDetail=null;pendingZhuLastStand=false;pendingYeAid=false;pendingStudyRequest=false;
            try{if(ReferenceEquals(campusMenu,null))(execution as IMenuHandoffExecution)?.DisarmHandoff();else campusMenu=null;}
            finally{Release(handoffInput);handoffInput=null;}
        }
        private void ClearFailedHandoff(Exception error,string context)
        {
            MenuExecutionFeedback.Report(log,context,error);
            try{ClearPending();}
            catch(Exception cleanup)
            {
                MenuExecutionFeedback.Report(log,"菜单交接清理未完成",cleanup);
                throw new AggregateException("菜单交接失败且清理未完成",error,cleanup);
            }
        }
        private string message,lastSelectedEvent;
        internal bool PageOpen=>session.Open;
        internal int OpenCount {get;private set;}
        internal int CloseCount {get;private set;}
        internal string SelectedEvent=>page?.Model.SelectedId;
        private static int? StudyDay()
        {
            var player=NativeUiFields.Cached<PlayerStatManagerData>(typeof(PlayerStatManagerData),"_instance");
            var time=player!=null?player.GameTime:null;
            return ReferenceEquals(time,null)?(int?)null:time.Year*1000+time.Month*10+(int)time.Stage;
        }
        private MenuExecutionState ExecutionState(string id)
        {
            var state=execution?.Inspect(id,NativeMenuSnapshot.Read()?.Context.Scene);
            var context=page!=null && page.Model.SelectedId==id?page.Model.SelectedBranchContext:null;
            if(context!=null)
            {
                if(execution is IRomanceBranchExecution branchExecution)
                {
                    bool preserving=page.Model.Draft!=null && page.Model.BranchPremise==null;
                    state=branchExecution.InspectRomanceBranch(context.BranchId,id,NativeMenuSnapshot.Read()?.Context.Scene,preserving);
                }
                else if(state!=null)return new MenuExecutionState(state.Active,false,false,"当前执行端还没有接通这处分支。",state.Stage,state.EventId);
            }
            var branchIssue=page!=null && page.Model.SelectedId==id?page.Model.BranchEntryIssue:null;
            if(state!=null && branchIssue!=null)return new MenuExecutionState(state.Active,false,state.CanReturn,branchIssue,state.Stage,state.EventId);
            if(state?.CanEnter==true && page!=null && page.Model.SelectedId==id && page.Model.FarewellDetail!=null &&
               page.Model.AllowedEntryMode==EntryMode.CurrentWorld)
            {
                // RequestExecution 交还原版前也会走到这里，不能沿用打开册页那一刻的判断。
                var issue=page.Model.FarewellIssue(NativeMenuSnapshot.Read()?.Farewell());
                if(issue!=null)return new MenuExecutionState(state.Active,false,state.CanReturn,issue,state.Stage,state.EventId);
            }
            if(state?.CanEnter==true && page!=null && page.Model.SelectedId==id && page.Model.LinanDetail!=null &&
               page.Model.AllowedEntryMode==EntryMode.CurrentWorld)
            {
                var issue=KongtongVisit.Issue(page.Model.LinanDetail,NativeMenuSnapshot.Read()?.CampusVisit());
                if(issue!=null)return new MenuExecutionState(state.Active,false,state.CanReturn,issue,state.Stage,state.EventId);
            }
            if(state?.CanEnter==true && page!=null && page.Model.SelectedId==id && page.Model.SeekingYeAid &&
               page.Model.AllowedEntryMode==EntryMode.CurrentWorld)
            {
                var source=NativeMenuSnapshot.Read();
                var issue=source==null?YeHealing.Unread:source.YeAidIssue();
                if(issue!=null)return new MenuExecutionState(state.Active,false,state.CanReturn,issue,state.Stage,state.EventId);
            }
            if(state?.CanEnter==true && page!=null && page.Model.SelectedId==id && page.Model.SeekingZhuLastStand &&
               page.Model.AllowedEntryMode==EntryMode.CurrentWorld)
            {
                var source=NativeMenuSnapshot.Read();
                var issue=source==null?ZhuLastStand.Unread:source.LastStandIssue();
                if(issue!=null)return new MenuExecutionState(state.Active,false,state.CanReturn,issue,state.Stage,state.EventId);
            }
            if(state?.CanEnter==true && page!=null && page.Model.SelectedId==id && page.Model.StudyRequest)
            {
                // 取当前人物的时日。目录里的故事年月不会替玩家换月。
                var issue=page.Model.StudyDateIssue(StudyDay());
                if(issue!=null)return new MenuExecutionState(state.Active,false,state.CanReturn,issue,state.Stage,state.EventId);
            }
            return state==null || string.IsNullOrEmpty(message)?state:new MenuExecutionState(state.Active,state.CanEnter,state.CanReturn,message,state.Stage,state.EventId);
        }
        private MenuRequestReceipt RequestRomancePremise(MenuPageSession.Ticket expected,RomancePremiseOffer preview)
        {
            if(preview==null || !preview.Available || page?.Model.Draft==null || !ReferenceEquals(page.Model.BranchPremise,preview) ||
                page.Model.SelectedId!=preview.EventId || page.Model.SelectedBranch?.Id!=preview.BranchId)
                return new MenuRequestReceipt(false,"前情选择已改变，请重新核对");
            return RequestExecution(expected,preview.EventId,false,preview);
        }
        private MenuRequestReceipt RequestExecution(MenuPageSession.Ticket expected,string id,bool returning,RomancePremiseOffer preview=null)
        {
            var snapshot=NativeMenuSnapshot.Read();
            if(disposed || execution==null || pending!=null || !session.IsCurrent(expected) || snapshot==null || !session.Valid(snapshot.Context))
                return new MenuRequestReceipt(false,"菜单这会儿还没准备好，稍等一下再试；也可以先取消。");
            // v0.38 产品摘掉返回原路线：册页只受理“进入”。
            if(returning)return new MenuRequestReceipt(false,"这一版不提供返回原路线。");
            if(page?.Model.SelectedId!=id)return new MenuRequestReceipt(false,"方才那一页已翻过去了。");
            var state=ExecutionState(id);
            if(!state.CanEnter)return new MenuRequestReceipt(false,state.Message);
            var branch=page?.Model.SelectedBranchContext?.BranchId;
            try{BeginHandoff(snapshot.Context,id,returning,preview,branch);}
            catch(Exception error){ClearFailedHandoff(error,"准备菜单交接失败");return new MenuRequestReceipt(false,MenuExecutionFeedback.ForPlayer(error));}
            return new MenuRequestReceipt(true);
        }
        // 册页确认与回标题询问共用：先放开原菜单，再在稳定后提交一次。
        private void BeginHandoff(MenuPageContext context,string id,bool returning,RomancePremiseOffer preview=null,string branchId=null)
        {
            if(branchId!=null)
            {
                if(!(execution is IRomanceBranchExecution branches))throw new InvalidOperationException("独立分支执行端未接通");
                branches.ArmRomanceBranch(branchId,id,preview);
            }
            else if(preview!=null)
            {
                if(!(execution is IRomancePremiseExecution premises))throw new InvalidOperationException("当前执行端未提供前情调整");
                premises.ArmRomancePremise(preview);
            }
            else (execution as IMenuHandoffExecution)?.ArmHandoff(id,returning);
            // CL-004：Story 与 Free 来源都持有交接输入（原来只有 Story；Free 地图/按钮在交接与加载期间仍可被连点）。
            if(!returning)handoffInput=new NativeHandoffInput();
            pendingLinanDetail=!returning && id==StoryMenuPolicy.ZhuHomecomingRoute?page?.Model.LinanDetail:null;
            pendingZhuLastStand=!returning && page?.Model.SelectedId==id && page?.Model.SeekingZhuLastStand==true;
            pendingYeAid=!returning && id==YeHealing.Route && page?.Model.SeekingYeAid==true;
            pendingStudyRequest=!returning && StudyDeparture.IsMeeting(id) && page?.Model.StudyRequest==true;
            pending=new MenuHandoff(context,id,returning,Time.frameCount,Time.unscaledTime);message=null;ClosePage();
        }
        private void TickHandoff(NativeMenuSnapshot snapshot)
        {
            if(pending==null)return;
            try
            {
                bool campus=!ReferenceEquals(campusMenu,null);
                var step=pending.Step(snapshot?.Context,Time.frameCount,Time.unscaledTime,!campus && execution.Ready,
                    campus?null:(execution as IMenuHandoffExecution)?.HandoffIssue);
                if(step==MenuHandoffStep.Waiting)return;
                if(step==MenuHandoffStep.Cancelled)throw new MenuExecutionRejectedException(pending.Issue);
                // 合卷后 page 已释放。放开原菜单及真正提交时，都要重读本局，不能复用旧页的允许结果。
                if(pendingLinanDetail!=null)
                {
                    var issue=KongtongVisit.Issue(pendingLinanDetail,snapshot?.CampusVisit());
                    if(issue!=null)throw new MenuExecutionRejectedException(issue);
                }
                if(pendingYeAid)
                {
                    var issue=snapshot==null?YeHealing.Unread:snapshot.YeAidIssue();
                    if(issue!=null)throw new MenuExecutionRejectedException(issue);
                }
                if(pendingZhuLastStand)
                {
                    var issue=snapshot==null?ZhuLastStand.Unread:snapshot.LastStandIssue();
                    if(issue!=null)throw new MenuExecutionRejectedException(issue);
                }
                if(pendingStudyRequest && StudyDeparture.DateIssue(StudyDay()) is string studyIssue)
                    throw new MenuExecutionRejectedException(studyIssue);
                if(campus)
                {
                    if(step!=MenuHandoffStep.ResumeMenu || stranded.Count!=0 || campusMenu==null ||
                       Fungus.MenuDialog.ActiveMenuDialog!=campusMenu || campusMenu.DisplayedOptionsCount<=0 ||
                       !(execution is ICampusAppointment appointment) || !appointment.DueNextTurn(pending.EventId) ||
                       execution.Inspect(pending.EventId,snapshot.Context.Scene)?.Active!=false)
                        throw new MenuExecutionRejectedException(StoryMenuPolicy.Expired);
                }
                if(step==MenuHandoffStep.ResumeMenu)
                {
                    var button=NativeUiFields.Read<Button>(snapshot.Menu,"_continueButton");
                    if(button==null || !button.IsInteractable())throw new MenuExecutionRejectedException("原菜单还没准备好，这次先不动身。");
                    NativeHandoffInput.Resume(()=>button.onClick.Invoke());
                    if(campus)ClearPending();
                    return;
                }
                var state=execution.Inspect(pending.EventId,snapshot.Context.Scene);
                if(!(pending.Returning?state.CanReturn:state.CanEnter))throw new MenuExecutionRejectedException(state.Message);
                var id=pending.EventId;var restore=pending.Returning;pending=null;
                try{execution.Execute(id,restore);handoffInput?.HoldUntilSceneChange();handoffInput=null;}
                catch(Exception error){ClearFailedHandoff(error,"提交菜单执行失败");throw;}
                ClearPending();
            }
            catch(Exception error){ClearFailedHandoff(error,"菜单交接中止");message=MenuExecutionFeedback.ForPlayer(error);feedbackDue=true;}
        }
    }
}
