using System;
using System.Collections.Generic;
using System.Linq;
namespace Xunji.Product
{
    // 有界、仅内存的观察作用域；不持有原版对象，不写玩家日志或存档。
    public sealed class ConditionObservationBuffer
    {
        public sealed class Scope
        {
            internal readonly ConditionObservationBuffer Owner;
            internal readonly int Generation;
            internal readonly string Kind,Key,Script;
            internal readonly List<ObservedComparison> Items=new List<ObservedComparison>();
            internal bool Closed,Suppressed,Truncated;
            internal Scope(ConditionObservationBuffer owner,string kind,string key,string script,bool suppressed)
            {Owner=owner;Generation=owner.generation;Kind=kind;Key=key;Script=script;Suppressed=suppressed;}
        }
        private readonly Stack<Scope> active=new Stack<Scope>();
        private readonly Queue<ObservedCondition> history=new Queue<ObservedCondition>();
        private int suppression,generation;private long sequence;
        public const int MaximumRecords=60,MaximumComparisons=80,MaximumDepth=12;
        public bool Active=>active.Count!=0 || suppression!=0;
        public int PendingDepth=>active.Count;
        public object CurrentScopeToken=>suppression==0 && active.Count>0?active.Peek():null;
        public Scope Begin(string kind,string key,string script="")
        {
            var suppressed=suppression>0 || active.Count>=MaximumDepth;
            var scope=new Scope(this,ObservedComparison.Clip(kind),ObservedComparison.Clip(key),string.IsNullOrEmpty(script)?"":ObservedComparison.Clip(script),suppressed);
            if(suppressed){suppression++;if(active.Count>0)active.Peek().Truncated=true;}
            else active.Push(scope);
            return scope;
        }
        public void Compare(string leftLabel,int left,string operation,string rightLabel,int right,bool result)
        {
            if(suppression>0 || active.Count==0)return;
            var target=active.Peek();
            if(target.Items.Count>=MaximumComparisons){target.Truncated=true;return;}
            target.Items.Add(new ObservedComparison(leftLabel,left,operation,rightLabel,right,result));
        }
        public void End(Scope scope,bool? conditionResult,int? switchResult,bool error)
        {
            if(scope==null || scope.Owner!=this || scope.Closed || scope.Generation!=generation)return;
            scope.Closed=true;
            if(scope.Suppressed){if(suppression>0)suppression--;return;}
            if(active.Count==0 || active.Peek()!=scope || suppression!=0){CancelPending();return;}
            active.Pop();
            var result=new ObservedCondition(++sequence,scope.Kind,scope.Key,scope.Script,error?null:conditionResult,error?null:switchResult,error,scope.Truncated,scope.Items.ToArray());
            history.Enqueue(result);while(history.Count>MaximumRecords)history.Dequeue();
        }
        public ObservedCondition[] Snapshot()=>history.Reverse().ToArray();
        public void CancelPending()
        {foreach(var item in active)item.Closed=true;active.Clear();suppression=0;generation++;}
        public void Clear(){CancelPending();history.Clear();}
    }
}
