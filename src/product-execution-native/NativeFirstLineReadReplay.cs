using System;
using System.Linq;
using Mortal.Core;
using Mortal.Story;
using Xunji.Execution;
using Xunji.Product;
namespace Xunji.ExecutionNative
{
    internal sealed partial class NativeFirstLineRoundtrip
    {
        internal int ReadReplayQueries {get;private set;}
        internal bool ReadReplayValue {get;private set;}
        internal bool BeginText(LuaManager lua,string key)
        {
            if(System.Threading.Thread.CurrentThread.ManagedThreadId!=thread || Session.Phase!=ContinuationPhase.WaitingSource)return false;
            if(ChoiceMode){try{ChoiceReplay.BeginText(lua,key);return true;}catch(Exception error){StopChoiceReplay(error);throw;}}
            if(!NativeSourceObserver.Owns(lua) || lua.ScriptName!=SourceScript || key!=FirstLineContract.TextKey || replayTextCount!=0)
            {Session.Fail(new InvalidOperationException("首句重建出现未核定文本"));throw new InvalidOperationException("停止未核定的首句重建");}
            replayTextCount++;replayTextScope=true;return true;
        }
        internal void EndText(bool owned)
        {
            if(!owned)return;
            if(ChoiceMode){try{ChoiceReplay.EndText();}catch(Exception error){StopChoiceReplay(error);throw;}}else replayTextScope=false;
        }
        internal bool ReadBeforeScript(ReadStorySystem system,string key,out bool result)
        {
            result=false;
            if(ChoiceMode && ReplayingChoice){try{return ChoiceReplay.Read(system,key,out result);}catch(Exception error){StopChoiceReplay(error);throw;}}
            if(System.Threading.Thread.CurrentThread.ManagedThreadId!=thread || !replayTextScope || Session.Phase!=ContinuationPhase.WaitingSource || key!=FirstLineContract.TextKey)return false;
            var current=NativeFields.Get<ReadStorySystem>(NativeFields.Existing<LuaManager>(),"_readStorySystem");
            var global=NativeFields.Get<ReadStorySystem>(NativeFields.Existing<SaveSystem>(),"_readStorySystem");
            if(!ReferenceEquals(system,current) || !ReferenceEquals(system,global))throw new InvalidOperationException("重建已读查询不属于原来源系统");
            var flags=Origin.BeforeScript.GlobalCopy().ReadFlags;
            if(flags==null)throw new InvalidOperationException("首脚本前已读记录缺失");
            // 当前原版ExistKey只调用Dictionary.ContainsKey，不读取bool值。
            result=flags.Any(f=>f.Key==key);ReadReplayQueries++;ReadReplayValue=result;return true;
        }
        internal bool ReplayingChoice=>ChoiceMode && Session.Phase==ContinuationPhase.WaitingSource;
        internal void RecordChoiceReplay(string kind,string key,string result)
        {
            if(!ReplayingChoice)return;
            try{ChoiceReplay.Observe(kind,key,result);}catch(Exception error){StopChoiceReplay(error);throw;}
        }
        private void StopChoiceReplay(Exception error){RevokeForExternalLoad();Session.Fail(error);}
    }
}
