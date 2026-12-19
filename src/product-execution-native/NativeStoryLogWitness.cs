using System;
using HarmonyLib;
using Mortal.Core;
using Xunji.Execution;
namespace Xunji.ExecutionNative
{
    // CL-015R1：只读回想追加见证。只在保留来源的受控测试连接出发时挂上，连接释放或下次出发即解绑；产品单向放行不挂，不做全局常驻监控。
    // 只计数：AddEntry 成功返回（postfix，原方法抛异常时不计）、Reset、Load 的调用次数；不改参数、不改返回、不写回想。
    internal sealed class NativeStoryLogWitness:IDisposable
    {
        private const string Owner="local.mortal.storymap.execution.story-log-witness";
        private static NativeStoryLogWitness active;
        private readonly Harmony harmony=new Harmony(Owner);
        private int appends,resets,loads;private StoryLogState marked;private bool disposed;
        private NativeStoryLogWitness(){}
        internal static NativeStoryLogWitness Arm()
        {
            if(active!=null)throw new InvalidOperationException("已有回想追加见证");
            var add=NativeFields.Method(typeof(StoryLogData),"AddEntry",typeof(StoryLogType),typeof(string),typeof(string),typeof(StoryLogArg[]),typeof(string),typeof(bool));
            var reset=NativeFields.Method(typeof(StoryLogData),"Reset");var load=NativeFields.Method(typeof(StoryLogData),"Load",typeof(GameSave));
            foreach(var method in new[]{add,reset,load})
                if(Harmony.GetPatchInfo(method)?.Owners.Count>0)throw new InvalidOperationException("回想记录已有补丁，不能签追加见证："+method.Name);
            var witness=new NativeStoryLogWitness();
            try
            {
                witness.harmony.Patch(add,postfix:new HarmonyMethod(typeof(NativeStoryLogWitness),nameof(AfterAdd)));
                witness.harmony.Patch(reset,prefix:new HarmonyMethod(typeof(NativeStoryLogWitness),nameof(BeforeReset)));
                witness.harmony.Patch(load,prefix:new HarmonyMethod(typeof(NativeStoryLogWitness),nameof(BeforeLoad)));
            }
            catch{witness.harmony.UnpatchSelf();throw;}
            return active=witness;
        }
        private static void AfterAdd(){var w=active;if(w!=null && w.marked!=null)w.appends++;}
        private static void BeforeReset(){var w=active;if(w!=null && w.marked!=null)w.resets++;}
        private static void BeforeLoad(){var w=active;if(w!=null && w.marked!=null)w.loads++;}
        // 与来源快照绑定并清零；由 CaptureOrigin 在捕获后同步调用。
        internal void Mark(StoryLogState origin){if(disposed)throw new ObjectDisposedException(nameof(NativeStoryLogWitness));marked=ValueGraph.Copy(origin);appends=resets=loads=0;}
        // 只有仍挂着、且所核来源与绑定快照逐项相同时才给出见证；否则 null（核对方不推断淘汰）。
        internal StoryLogAppendWitness Read(StoryLogState origin)
            =>disposed || marked==null || ValueGraph.Difference(marked,origin)!=null?null:new StoryLogAppendWitness{Appends=appends,Resets=resets,Loads=loads};
        public void Dispose(){if(disposed)return;disposed=true;harmony.UnpatchSelf();if(active==this)active=null;}
    }
}
