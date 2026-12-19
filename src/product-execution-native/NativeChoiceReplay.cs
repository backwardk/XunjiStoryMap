using System;
using System.Collections.Generic;
using System.Linq;
using Fungus;
using Mortal.Core;
using Mortal.Story;
using UnityEngine;
using Xunji.Product;
namespace Xunji.ExecutionNative
{
    [Serializable] public sealed class ReplayCallWitness
    {public int Sequence;public string Kind,Key,Result;}
    [Serializable] public sealed class ReplayReadWitness
    {public string Key;public bool Value;}
    internal sealed class NativeChoiceReplay
    {
        private readonly SourceTraceSnapshot expected;
        private readonly HashSet<string> read;
        private readonly List<ReplayCallWitness> calls=new List<ReplayCallWitness>();
        private readonly List<ReplayReadWitness> queries=new List<ReplayReadWitness>();
        private readonly int thread=System.Threading.Thread.CurrentThread.ManagedThreadId;
        private LuaManager owner;private string textScope;private bool scopeQueried;private float nextInput;
        internal int DialogueInputs {get;private set;}
        internal bool Complete=>calls.Count==expected.Events.Count && queries.Count==expected.Events.Count(e=>e.Kind=="Text") && textScope==null;
        internal ReplayCallWitness[] Calls=>calls.ToArray();
        internal ReplayReadWitness[] Reads=>queries.ToArray();
        internal NativeChoiceReplay(SourceTraceSnapshot trace,GlobalSnapshot before)
        {expected=trace;read=new HashSet<string>(before.ReadFlags.Select(f=>f.Key),StringComparer.Ordinal);}
        internal void Start(LuaManager lua){owner=lua;}
        private bool Owns(LuaManager lua)=>System.Threading.Thread.CurrentThread.ManagedThreadId==thread && ReferenceEquals(lua,owner) && NativeSourceObserver.Owns(lua) && lua.ScriptName==PendingChoiceContract.Script;
        internal void BeginText(LuaManager lua,string key)
        {
            if(!Owns(lua) || textScope!=null || calls.Count>=expected.Events.Count || expected.Events[calls.Count].Kind!="Text" || expected.Events[calls.Count].Key!=key)
                throw new InvalidOperationException("前缀重建出现不同拥有者/顺序/文本");
            textScope=key;scopeQueried=false;
        }
        internal void EndText()
        {
            if(textScope==null || !scopeQueried)throw new InvalidOperationException("重建文本没有唯一的原生已读查询");
            read.Add(textScope);textScope=null;
        }
        internal bool Read(ReadStorySystem system,string key,out bool value)
        {
            value=false;if(textScope==null || !Owns(NativeFields.Existing<LuaManager>()))return false;
            if(key!=textScope || scopeQueried || !ReferenceEquals(system,NativeFields.Get<ReadStorySystem>(owner,"_readStorySystem")) ||
                !ReferenceEquals(system,NativeFields.Get<ReadStorySystem>(NativeFields.Existing<SaveSystem>(),"_readStorySystem")))
                throw new InvalidOperationException("前缀已读查询不是同线程同拥有者同Key唯一调用");
            value=read.Contains(key);scopeQueried=true;queries.Add(new ReplayReadWitness{Key=key,Value=value});return true;
        }
        internal void Observe(string kind,string key,string result)
        {
            if(!Owns(NativeFields.Existing<LuaManager>()) || calls.Count>=expected.Events.Count)throw new InvalidOperationException("前缀重建出现额外原生回执");
            var next=expected.Events[calls.Count];
            if(next.Kind!=kind || next.Key!=key || next.Result!=result)throw new InvalidOperationException("前缀原生回执不同："+kind+"/"+key+"/"+result);
            calls.Add(new ReplayCallWitness{Sequence=calls.Count+1,Kind=kind,Key=key,Result=result});
        }
        internal void Tick(SourceBoundarySnapshot boundary)
        {
            if(Complete || Time.unscaledTime<nextInput || !Owns(NativeFields.Existing<LuaManager>()))return;
            if(boundary.Kind==SourceBoundaryKind.ChoiceWait)throw new InvalidOperationException("前缀尚未完整就提前出现选择");
            if(boundary.Kind!=SourceBoundaryKind.DialogueWait && boundary.Kind!=SourceBoundaryKind.DialogueWriting)return;
            if(!calls.Any(c=>c.Kind=="Text" && c.Key==boundary.Cursor.TextKey))throw new InvalidOperationException("不能推进未重建的对白");
            // 仅重建期间的当前原版对白输入；绝不触碰菜单答案、分支或快进设置。
            SayDialog.ActiveSayDialog.GetComponent<DialogInput>().SetNextLineFlag();DialogueInputs++;nextInput=Time.unscaledTime+.15f;
        }
    }
}
