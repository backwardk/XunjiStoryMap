using System;
using System.Collections.Generic;
using System.IO;
namespace Xunji.Execution
{
    // CL-015：新版官方回想（Mortal.Core.StoryLogData）运行状态的独立副本。只描述数据，不读写游戏。
    // 依据 26237817 实际 IL：_entries 条目六字段（Type/Key/Speaker/Args/Text/IsSave），Args 元素两字段（IsKey/Value），静态 _restartCount。
    [Serializable] public sealed class StoryLogArgState {public bool IsKey;public string Value;}
    [Serializable] public sealed class StoryLogEntryState {public int Type;public string Key,Speaker,Text;public StoryLogArgState[] Args;public bool IsSave;}
    [Serializable] public sealed class StoryLogState {public List<StoryLogEntryState> Entries;public int RestartCount;}
    // 保存投影只有四个字段（原版 StoryLogSave）。
    [Serializable] public sealed class StoryLogSaveState {public int Type;public string Key,Speaker;public StoryLogArgState[] Args;}
    // CL-015R1：受控会话自出发快照起的只读见证——原版 AddEntry 成功次数及 Reset/Load 次数（26237817 IL：只有 AddEntry 的 Add/RemoveRange 与 Reset 的 Clear 改 _entries）。
    [Serializable] public sealed class StoryLogAppendWitness {public int Appends,Resets,Loads;}
    public static class StoryLogRules
    {
        public const int MaxCount=300,TextType=1;
        // 字段/集合不可读或越界时拒绝（在写世界前调用方即停止），不补默认值。
        public static void RequireShape(StoryLogState state)
        {
            if(state==null || state.Entries==null)throw new InvalidDataException("回想记录不可读");
            if(state.Entries.Count>MaxCount)throw new InvalidDataException("回想记录超过原版上限");
            if(state.RestartCount<0 || state.RestartCount>state.Entries.Count)throw new InvalidDataException("回想重启位置越界");
            foreach(var entry in state.Entries)if(entry==null)throw new InvalidDataException("回想记录含空条目");
        }
        // 按原版 StoryLogData.Save(GameSave,bool) 规则投影：untilRestartPoint 时只取重启位置以前，否则全部；
        // 跳过 IsSave=false 与文字类型（Type==1）；只带 Type/Key/Speaker/Args。Args 另行深复制，不与运行副本共享。
        public static List<StoryLogSaveState> Project(StoryLogState state,bool untilRestartPoint)
        {
            RequireShape(state);
            var end=untilRestartPoint?state.RestartCount:state.Entries.Count;var result=new List<StoryLogSaveState>(end);
            for(int i=0;i<end;i++)
            {
                var entry=state.Entries[i];
                if(!entry.IsSave || entry.Type==TextType)continue;
                result.Add(new StoryLogSaveState{Type=entry.Type,Key=entry.Key,Speaker=entry.Speaker,Args=ValueGraph.Copy(entry.Args)});
            }
            return result;
        }
        // 交还原版之后：出发前条目须按顺序保留（只允许原版 300 条淘汰从最旧端删去），新增记录与重启位置归原版，不回写出发前状态。
        // CL-015R1：淘汰数量不从内容推断（新旧记录可以相同）。有见证时按原版 AddEntry 规则精确计算：总数 n+追加数，超出 300 从最旧端删；
        // 没有见证时不认任何淘汰，只接受出发前条目原样在最前（dropped=0）。
        public static int RequireHandBack(StoryLogState origin,StoryLogState current)=>RequireHandBack(origin,current,null);
        public static int RequireHandBack(StoryLogState origin,StoryLogState current,StoryLogAppendWitness witness)
        {
            RequireShape(origin);RequireShape(current);
            var n=origin.Entries.Count;var dropped=0;
            if(witness!=null)
            {
                if(witness.Appends<0 || witness.Resets!=0 || witness.Loads!=0)throw new InvalidDataException("交还期间回想被重置/读档，出发前记录不可核");
                var total=(long)n+witness.Appends;
                if(current.Entries.Count!=Math.Min(MaxCount,total))throw new InvalidDataException("回想条数与见证的原版追加次数不符");
                dropped=(int)Math.Min(n,Math.Max(0,total-MaxCount));
            }
            else if(current.Entries.Count<n)throw new InvalidDataException("无追加见证时不推断原版淘汰");
            for(int i=0;i<n-dropped;i++)
                if(ValueGraph.Difference(origin.Entries[dropped+i],current.Entries[i])!=null)
                    throw new InvalidDataException(witness==null?"无追加见证：出发前回想记录未原样保留（不推断淘汰）":"交还原版后幸存的出发前回想记录未按顺序保留");
            return dropped;
        }
    }
}
