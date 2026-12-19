using System;
using System.Collections.Generic;
using System.Linq;
using Mortal.Core;
using Mortal.Free;
using Xunji.Execution;
namespace Xunji.ExecutionNative
{
    [Serializable] public sealed class StatAttachment {public GameStatType Type;public int Value,Min,Max,LimitAddition;}
    [Serializable] public sealed class RuntimeAttachment
    {
        public int InitActionCount,StageTeamModify;public bool IsNewRound,AlphaTest;
        public string UnityRandomJson,Slot;public FreeRandomSnapshot FreeRandom;public UnityRandomState FreeRandomCache;
        public List<StatAttachment> Stats;public MissionAttachment Missions;
        // CL-015：新版官方回想运行记录（完整条目、Args 值副本、重启位置）。只捕获和核对；Restore 不写它。
        public StoryLogState StoryLog;
    }
    internal static class NativeAttachments
    {
        internal static RuntimeAttachment Capture(bool includeFree=true)
        {
            var player=NativeFields.Existing<PlayerStatManagerData>();
            return new RuntimeAttachment{
                InitActionCount=NativeFields.Get<int>(player,"_currentInitActionCount"),StageTeamModify=NativeFields.Get<int>(player,"_stageTeamModify"),
                IsNewRound=NativeFields.Get<bool>(player,"_isNewRound"),AlphaTest=NativeFields.Get<bool>(player,"_alphaTest"),
                Slot=NativeFields.Get<string>(NativeFields.Existing<SaveSystem>(),"_currentSlot"),
                UnityRandomJson=UnityEngine.JsonUtility.ToJson(UnityEngine.Random.state),
                FreeRandomCache=ValueGraph.Copy(NativeFields.Get<UnityRandomState>(player,"_freeRandomState")),
                FreeRandom=includeFree?NativeRandomState.Capture(NativeFields.Get<Random>(NativeFields.Existing<FreeManager>(),"_rand")):null,
                Stats=player.Stats.List.Select(stat=>new StatAttachment{Type=stat.StatType,Value=stat.Value,Min=stat.Min,Max=stat.Max,LimitAddition=NativeFields.Get<int>(stat,"_limitAddition")}).ToList(),
                Missions=NativeMissionCache.Capture(),
                StoryLog=NativeStoryLog.Capture()
            };
        }
        internal static void Restore(RuntimeAttachment saved,bool includeFree)
        {
            var player=NativeFields.Existing<PlayerStatManagerData>();
            // 先核对全部身份，避免某个属性键缺失时已经部分覆盖。
            var stats=player.Stats.List;
            if(stats.Count!=saved.Stats.Count || !stats.Select(s=>s.StatType).SequenceEqual(saved.Stats.Select(s=>s.Type)))throw new InvalidOperationException("属性资源顺序/身份不同");
            NativeMissionCache.Validate(saved.Missions);
            foreach(var item in saved.Stats)
            {
                var stat=stats.Single(s=>s.StatType==item.Type);
                // 静态附件恢复不触发累计加点/监听效果，后续原版界面初始化负责刷新。
                NativeFields.Set(stat,"_min",item.Min);NativeFields.Set(stat,"_max",item.Max);
                NativeFields.Set(stat,"_limitAddition",item.LimitAddition);NativeFields.Set(stat,"_value",item.Value);
            }
            NativeFields.Set(player,"_currentInitActionCount",saved.InitActionCount);NativeFields.Set(player,"_stageTeamModify",saved.StageTeamModify);
            NativeFields.Set(player,"_isNewRound",saved.IsNewRound);NativeFields.Set(player,"_alphaTest",saved.AlphaTest);
            NativeFields.Set(player,"_freeRandomState",ValueGraph.Copy(saved.FreeRandomCache));
            // 标题场景的 UniverseDataLoader 会直接改写当前栏位，不经过 SetSlot；按捕获时的栏位同样直接换回。
            if(!string.IsNullOrEmpty(saved.Slot))NativeFields.Set(NativeFields.Existing<SaveSystem>(),"_currentSlot",saved.Slot);
            NativeMissionCache.Restore(saved.Missions);
            if(includeFree)NativeRandomState.Restore(NativeFields.Get<Random>(NativeFields.Existing<FreeManager>(),"_rand"),saved.FreeRandom);
            UnityEngine.Random.state=UnityEngine.JsonUtility.FromJson<UnityEngine.Random.State>(saved.UnityRandomJson);
            // CL-015：回想记录不在此写回。出发/取消/首指令前只核对（Verify 逐项相等），不一致即拒绝；不调用 Reset/Load 先改后补。
        }
        internal static void Verify(RuntimeAttachment expected,bool includeFree)
        {
            var actual=Capture(includeFree);var copy=ValueGraph.Copy(expected);if(!includeFree)copy.FreeRandom=null;
            ValueGraph.RequireEqual(copy,actual);
        }
        // CL-015：已交还原版之后的核对（测试宿主返回）。出发前回想条目须按顺序保留（只容原版 300 条淘汰），
        // 新增记录与重启位置归原版；其余附件仍逐项相等。返回实际回想记录供世界保存投影核对。
        // CL-015R1：witness 为受控会话的只读追加见证；为 null 时不推断任何淘汰。
        internal static StoryLogState VerifyHandBack(RuntimeAttachment expected,bool includeFree,StoryLogAppendWitness witness)
        {
            var actual=Capture(includeFree);var copy=ValueGraph.Copy(expected);if(!includeFree)copy.FreeRandom=null;
            StoryLogRules.RequireHandBack(copy.StoryLog,actual.StoryLog,witness);copy.StoryLog=ValueGraph.Copy(actual.StoryLog);
            ValueGraph.RequireEqual(copy,actual);return actual.StoryLog;
        }
    }
}
