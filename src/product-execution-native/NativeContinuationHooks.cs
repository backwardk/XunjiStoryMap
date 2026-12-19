using System;
using HarmonyLib;
using Mortal.Core;
using Mortal.Story;
using Xunji.Execution;
namespace Xunji.ExecutionNative
{
    public sealed partial class NativeExecutionConnection
    {
        private NativeFirstLineRoundtrip continuation;
        internal bool ContinuationActive=>continuation?.Active==true;
        internal NativeFirstLineRoundtrip Continuation=>continuation;
        internal bool SourceRegistered(Xunji.Product.SourceBoundarySnapshot source,Xunji.Product.FiniteStorySource kind)
        {
            try{routines.Require(source.Cursor);if(kind==Xunji.Product.FiniteStorySource.PendingChoice || Xunji.Product.StoryMenuPolicy.IsActivity(kind))choices.Require(source);return true;}
            catch{return false;}
        }
        internal void EnterFromActivity(EntryTarget target,Xunji.Product.SourceBoundarySnapshot source)
        {
            var origin=Xunji.Product.StoryMenuPolicy.Eligible(target.EventId,SourceTrace,source);
            if(!Xunji.Product.StoryMenuPolicy.IsActivity(origin) || RetainOriginForValidation ||
                port.ActivityStillOpen!=null || port.IsNewCharacterOpening!=null)
                throw new InvalidOperationException("此刻不能从这里动身。");
            var before=NativeRouteJump.ActivityIssue(target.EventId,target.Build);
            if(before!=null)throw new InvalidOperationException(before);
            var owner=routines.Require(source.Cursor);
            var callbacks=choices.Require(source);
            if(!ReferenceEquals(callbacks.Environment,owner.Environment))throw new InvalidOperationException("原来的选择已经换页。");
            port.ActivitySource=origin;
            port.ActivityStillOpen=()=>source.SameWaitingPoint(Source) && !callbacks.Lease.Consumed && !callbacks.Lease.Revoked;
            // 在来源及目标均核过、写保护已建立之后，撤销离开的那一页，才切入原版剧情。
            port.LeaveActivity=()=>{
                if(!port.ActivityStillOpen())throw new InvalidOperationException("原来的选择已经结束。");
                var issue=NativeRouteJump.ActivityIssue(target.EventId,target.Build);
                if(issue!=null)throw new InvalidOperationException(issue);
                routines.RevokeEnvironment(owner);choices.RevokeEnvironment(owner.Environment);
            };
            try{Enter(target);}
            finally{port.ActivityStillOpen=null;port.LeaveActivity=null;port.ActivitySource=Xunji.Product.FiniteStorySource.None;}
        }
        internal void ClearFinishedContinuation()
        {
            if(continuation==null)return;
            if(continuation.Protected || (continuation.Session.Phase!=ContinuationPhase.Completed && continuation.Session.Phase!=ContinuationPhase.Abandoned))throw new InvalidOperationException("旧续接尚未完成");
            continuation=null;
        }
        internal void BeginFirstLineCandidate()
        {
            if(disposed || session.Phase!=ExecutionPhase.Idle || continuation!=null)throw new InvalidOperationException("已有会话或首句候选");
            continuation=new NativeFirstLineRoundtrip(this,routines,sourceCatalog,choices);
            try{continuation.Session.Begin();Publish();}
            catch{if(continuation.Session.Phase==ContinuationPhase.Idle)continuation=null;throw;}
        }
        internal void BeginPendingChoiceCandidate()
        {
            if(disposed || session.Phase!=ExecutionPhase.Idle || continuation!=null)throw new InvalidOperationException("已有续接会话");
            continuation=new NativeFirstLineRoundtrip(this,routines,sourceCatalog,choices,true);
            try{continuation.Session.Begin();Publish();}
            catch{if(continuation.Session.Phase==ContinuationPhase.Idle)continuation=null;throw;}
        }
        internal void ReturnFirstLineCandidate()
        {if(continuation==null)throw new InvalidOperationException("没有首句候选");continuation.Session.Return();Publish();}
        private void PatchReadReplay()
        {
            var method=NativeFields.Method(typeof(ReadStorySystem),"ExistKey",typeof(string));
            if(Harmony.GetPatchInfo(method)?.Owners.Count>0)throw new InvalidOperationException("已读查询已有接管，不叠加重建视图");
            harmony.Patch(method,prefix:new HarmonyMethod(typeof(NativeExecutionConnection),nameof(ReadStoryBeforeReplay)));
        }
        private static bool ReadStoryBeforeReplay(ReadStorySystem __instance,string __0,ref bool __result)
        {
            if(active?.continuation==null || !active.continuation.ReadBeforeScript(__instance,__0,out var value))return true;
            __result=value;return false;
        }
        private static void SourceTextStarting(LuaManager __instance,string __0,out bool __state)
        {__state=active?.continuation?.BeginText(__instance,__0)==true;}
        private static Exception SourceTextFinished(Exception __exception,bool __state)
        {active?.continuation?.EndText(__state);return __exception;}
    }
}
