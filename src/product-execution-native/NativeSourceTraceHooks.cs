using System;
using System.Linq;
using HarmonyLib;
using Mortal.Core;
using Mortal.Story;
using Xunji.Product;
namespace Xunji.ExecutionNative
{
    public sealed partial class NativeExecutionConnection
    {
        private sealed class SourceCall
        {internal NativeSourceSeal Seal;internal SourceCursor Cursor;internal int StoryCount;internal bool StoryPresent;internal NativeFirstLineRoundtrip Replay;}
        private void PatchSourceTrace()
        {
            TracePatch(typeof(CheckPointManager),"Switch",nameof(SourceSwitchFinished));
            TracePatch(typeof(CheckPointManager),"Condition",nameof(SourceConditionFinished));
            TracePatch(typeof(StatModifyManager),"AddStory",nameof(SourceStoryFinished));
        }
        private void TracePatch(Type type,string name,string finalizer)
        {
            var method=NativeFields.Method(type,name,typeof(string));
            var prior=Harmony.GetPatchInfo(method);
            // 只允许本项目已核定的条件只读观察器共存，不放行其他判定补丁。
            if(prior!=null && (prior.Postfixes.Count!=0 || prior.Transpilers.Count!=0 ||
                prior.Prefixes.Any(p=>p.owner!="local.mortal.storymap.condition-observer" || p.PatchMethod.Name!="RootPrefix" || p.PatchMethod.DeclaringType.FullName!="Xunji.ProductRuntime.NativeConditionObserver") ||
                prior.Finalizers.Any(p=>p.owner!="local.mortal.storymap.condition-observer" || p.PatchMethod.Name!="RootFinalizer" || p.PatchMethod.DeclaringType.FullName!="Xunji.ProductRuntime.NativeConditionObserver")))
                throw new OccupiedHook("剧情条件",method,prior.Owners);
            harmony.Patch(method,prefix:new HarmonyMethod(typeof(NativeExecutionConnection),nameof(SourceCallStarting)),
                finalizer:new HarmonyMethod(typeof(NativeExecutionConnection),finalizer));
        }
        internal Action<SourceCursor> BeforeAllegiance;
        private static void SourceCallStarting(System.Reflection.MethodBase __originalMethod,string __0,out SourceCall __state)
        {
            __state=null;var self=active;if(self==null || self.disposed || self.Phase!=Xunji.Execution.ExecutionPhase.Idle)return;
            try
            {
                var cursor=self.source.Start;
                if(__0=="Ch_4_3_4_001" && __originalMethod.Name=="Condition" && cursor?.Script=="ch4_3_4" &&
                   self.continuation?.ReplayingChoice!=true && NativeSourceObserver.Owns(NativeFields.Existing<LuaManager>()))
                    self.BeforeAllegiance?.Invoke(cursor);
                if((!self.sourceSeal.Matches(cursor) && self.continuation?.ReplayingChoice!=true) || !NativeSourceObserver.Owns(NativeFields.Existing<LuaManager>()))return;
                var stories=NativeFields.Existing<PlayerStatManagerData>().StoryKeyList;
                __state=new SourceCall{Seal=self.sourceSeal,Cursor=cursor,StoryCount=stories.Count,StoryPresent=stories.Contains(__0),Replay=self.continuation?.ReplayingChoice==true?self.continuation:null};
            }
            catch{self.sourceSeal.Invalidate("原生调用起始观察失败");}
        }
        private static Exception FinishSourceCall(SourceCall state,string kind,string key,string result,Exception error)
        {
            if(state==null)return error;
            if(state.Replay!=null)
            {
                if(error!=null){state.Replay.RevokeForExternalLoad();state.Replay.Session.Fail(error);return error;}
                try{state.Replay.RecordChoiceReplay(kind,key,result);}catch(Exception failure){return failure;}
                return error;
            }
            if(!state.Seal.Matches(state.Cursor))return error;
            try
            {
                if(error!=null)state.Seal.Invalidate("原版调用异常："+kind);
                else state.Seal.Record(state.Cursor,kind,key,result);
            }
            catch{state.Seal.Invalidate("原生调用完成观察失败");}
            return error;
        }
        private static Exception SourceSwitchFinished(string __0,int __result,Exception __exception,SourceCall __state)
            =>FinishSourceCall(__state,"Switch",__0,__result.ToString(System.Globalization.CultureInfo.InvariantCulture),__exception);
        private static Exception SourceConditionFinished(string __0,bool __result,Exception __exception,SourceCall __state)
            =>FinishSourceCall(__state,"Condition",__0,__result?"true":"false",__exception);
        private static Exception SourceStoryFinished(string __0,Exception __exception,SourceCall __state)
        {
            if(__state==null)return __exception;
            try
            {
                var stories=NativeFields.Existing<PlayerStatManagerData>().StoryKeyList;
                return FinishSourceCall(__state,"AddStory",__0,(__state.StoryPresent?"1":"0")+"->"+(stories.Contains(__0)?"1":"0")+";count="+__state.StoryCount+"->"+stories.Count,__exception);
            }
            catch{__state.Seal.Invalidate("经历完成观察失败");return __exception;}
        }
    }
}
