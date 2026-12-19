using System;
using Mortal.Story;
using UnityEngine;
using Xunji.Execution;
using Xunji.Product;
namespace Xunji.ExecutionNative
{
    public sealed partial class NativeMenuExecutionAdapter
    {
        private StoryMenuTicket sourceTicket;
        public bool FeedbackReady=>connection.Continuation?.Session.Phase==ContinuationPhase.Completed?
            connection.Continuation.SourceVerified && !connection.Continuation.Protected:
            connection.Continuation?.Session.Phase==ContinuationPhase.FollowingTarget?connection.Continuation.CanReturn:HandoffReady();
        private FiniteStorySource EligibleStory(string selected,out string issue)
        {
            issue=null;
            if(connection.Phase!=ExecutionPhase.Idle || connection.ContinuationActive)return FiniteStorySource.None;
            var source=connection.Source;var kind=StoryMenuPolicy.Eligible(selected,connection.SourceTrace,source);
            if(kind==FiniteStorySource.None || !connection.SourceRegistered(source,kind))return FiniteStorySource.None;
            if(StoryMenuPolicy.IsActivity(kind))issue=NativeRouteJump.ActivityIssue(selected,build);
            return issue==null?kind:FiniteStorySource.None;
        }
        private MenuExecutionState InspectContinuation(string selected,string scene)
        {
            var current=connection.Continuation;if(current==null)return null;
            switch(current.Session.Phase)
            {
                case ContinuationPhase.LoadingTarget:return MenuExecutionPolicy.Journey(selected,scene,MenuJourneyStage.Entering,eventId);
                case ContinuationPhase.FollowingTarget:return MenuExecutionPolicy.Journey(selected,scene,MenuJourneyStage.InStory,eventId);
                case ContinuationPhase.LoadingSource:case ContinuationPhase.WaitingSource:return MenuExecutionPolicy.Journey(selected,scene,MenuJourneyStage.Returning,eventId);
                case ContinuationPhase.Completed:
                    if(!current.SourceVerified || current.Protected)return new MenuExecutionState(true,false,false,"原现场还没核对完，先别另走新路。",MenuJourneyStage.RecoveryRequired,eventId);
                    return scene=="Story"?StoryMenuPolicy.Ready(selected,EligibleStory(selected,out _),true):MenuExecutionPolicy.Journey(selected,scene,MenuJourneyStage.Returned,eventId);
                case ContinuationPhase.RecoveryRequired:case ContinuationPhase.ExternalLoading:
                    return new MenuExecutionState(true,false,false,"这趟出了岔子，原现场材料还留着。先用原版读档接续，别重复动身。",MenuJourneyStage.RecoveryRequired,eventId);
                case ContinuationPhase.Abandoned:return new MenuExecutionState(false,false,false,"原版已经换了人物世界，旧的一趟不再返回。",MenuJourneyStage.Unavailable);
                default:return null;
            }
        }
        public void ArmHandoff(string selected,bool restore)
        {
            DisarmHandoff();
            // v0.38 产品不提供返回：册页只能交接“进入”。
            if(restore)throw new MenuExecutionRejectedException("这一版不提供返回原路线。");
            if(EligibleStory(selected,out var issue)!=FiniteStorySource.None)
            {sourceTicket=new StoryMenuTicket(selected,connection.SourceTrace,connection.Source);NativeExecutionConnection.HandoffArmed=true;return;}
            if(issue!=null)throw new MenuExecutionRejectedException(issue);
            if(connection.Source.Kind!=SourceBoundaryKind.FreeStable && UnityEngine.SceneManagement.SceneManager.GetActiveScene().name!="Free")
                throw new MenuExecutionRejectedException("当前来源不能确认交接");
            NativeExecutionConnection.HandoffArmed=true;
        }
        public void DisarmHandoff(){sourceTicket?.Cancel();sourceTicket=null;ClearRomancePremise();NativeExecutionConnection.HandoffArmed=false;}
        public string HandoffIssue=>sourceTicket!=null && sourceTicket.Closed?StoryMenuPolicy.Expired:RomanceHandoffIssue??BranchHandoffIssue;
        private bool HandoffReady()
        {
            if(sourceTicket!=null)
            {
                var story=NativeFields.Existing<StoryManager>();
                if(story.IsStoryPause || NativeFields.Get<bool>(story,"_menuOpen") || Time.timeScale!=1)return false;
                return sourceTicket.Matches(connection.Source) && EligibleStory(sourceTicket.Selected,out _)==sourceTicket.Kind;
            }
            return !connection.ContinuationActive && NativeExecutionPort.StableFree();
        }
        private bool ExecuteContinuation(string selected)
        {
            if(sourceTicket==null)return false;
            if(selected!=sourceTicket.Selected)throw new MenuExecutionRejectedException("所选剧情已经改变。");
            var source=connection.Source;var kind=sourceTicket.Kind;sourceTicket.Consume(source);connection.ClearFinishedContinuation();
            var previous=eventId;eventId=selected;returning=false;
            try
            {
                if(StoryMenuPolicy.IsActivity(kind))
                {
                    connection.EnterFromActivity(NativeRouteJump.Target(selected,build),source);
                }
                else if(kind==FiniteStorySource.PendingChoice)connection.BeginPendingChoiceCandidate();
                else connection.BeginFirstLineCandidate();
            }
            catch{if(connection.Continuation==null)eventId=previous;throw;}
            return true;
        }
    }
}
