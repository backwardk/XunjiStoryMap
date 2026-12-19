using System;
using System.Collections.Generic;
namespace Xunji.Product
{
    // 这里储存回执，不计算条件。可见数值相近也不能替代原版实际结果。
    public sealed class ObservedComparison
    {
        public readonly string LeftLabel,RightLabel,Operator;
        public readonly int Left,Right;
        public readonly bool Result;
        public ObservedComparison(string leftLabel,int left,string operation,string rightLabel,int right,bool result)
        {LeftLabel=Clip(leftLabel);RightLabel=Clip(rightLabel);Operator=Clip(operation);Left=left;Right=right;Result=result;}
        internal static string Clip(string text)=>string.IsNullOrEmpty(text)?"未命名变量组":text.Length>160?text.Substring(0,160)+"…":text;
        public string Display=>LeftLabel+"（"+Left+"） "+Operator+" "+RightLabel+"（"+Right+"） → "+(Result?"满足":"不满足");
    }
    public sealed class ObservedCondition
    {
        public readonly long Sequence;
        public readonly string Kind,Key,Script;
        public readonly bool? ConditionResult;
        public readonly int? SwitchResult;
        public readonly bool Error,Truncated;
        public readonly IReadOnlyList<ObservedComparison> Comparisons;
        internal ObservedCondition(long sequence,string kind,string key,string script,bool? condition,int? branch,bool error,bool truncated,ObservedComparison[] comparisons)
        {Sequence=sequence;Kind=kind;Key=key;Script=script;ConditionResult=condition;SwitchResult=branch;Error=error;Truncated=truncated;Comparisons=Array.AsReadOnly((ObservedComparison[])comparisons.Clone());}
        public string Outcome=>Error?"原版判定异常，结果未知":ConditionResult.HasValue?(ConditionResult.Value?"本次返回：满足":"本次返回：不满足"):SwitchResult.HasValue?"本次分支编号："+SwitchResult.Value:"结果未知";
    }
}
