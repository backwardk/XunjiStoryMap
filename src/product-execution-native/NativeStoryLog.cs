using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Mortal.Core;
using Xunji.Execution;
namespace Xunji.ExecutionNative
{
    // CL-015：只读捕获新版官方回想运行状态；本类不写 StoryLogData（无 Add/Reset/Load/MarkRestartPoint/Save 调用，也不写其字段）。
    // 字段形状按 26237817 实际 IL 精确核对，不符即拒绝，不按名字猜。
    internal static class NativeStoryLog
    {
        private static readonly string[] EntryShape={"Args:Mortal.Core.StoryLogArg[]","IsSave:System.Boolean","Key:System.String","Speaker:System.String","Text:System.String","Type:Mortal.Core.StoryLogType"};
        private static readonly string[] ArgShape={"IsKey:System.Boolean","Value:System.String"};
        private static readonly string[] SaveShape={"Args:Mortal.Core.StoryLogArg[]","Key:System.String","Speaker:System.String","Type:Mortal.Core.StoryLogType"};
        private static FieldInfo restart;
        private static void RequireShape(Type type,string[] expected)
        {
            var actual=type.GetFields(BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance).Select(f=>f.Name+":"+f.FieldType.FullName).OrderBy(s=>s,StringComparer.Ordinal).ToArray();
            if(!actual.SequenceEqual(expected) || type.GetFields(BindingFlags.Public|BindingFlags.Instance).Length!=expected.Length)throw new InvalidOperationException("回想记录字段形状与核定版本不同："+type.FullName);
        }
        private static FieldInfo Restart()
        {
            if(restart!=null)return restart;
            RequireShape(typeof(StoryLogEntry),EntryShape);RequireShape(typeof(StoryLogArg),ArgShape);RequireShape(typeof(StoryLogSave),SaveShape);
            var field=typeof(StoryLogData).GetField("_restartCount",BindingFlags.Static|BindingFlags.NonPublic|BindingFlags.DeclaredOnly);
            if(field==null || field.FieldType!=typeof(int))throw new InvalidOperationException("回想重启位置字段与核定版本不同");
            return restart=field;
        }
        // 独立深复制：保留顺序、null 与空数组/空串的区别；不持有原集合或原 Args 数组。
        internal static StoryLogState Capture()
        {
            var field=Restart();var entries=StoryLogData.Entries;
            if(entries==null)throw new InvalidOperationException("回想记录未就绪");
            var state=new StoryLogState{Entries=new List<StoryLogEntryState>(entries.Count),RestartCount=(int)field.GetValue(null)};
            foreach(var entry in entries)
                state.Entries.Add(entry==null?null:new StoryLogEntryState{Type=(int)entry.Type,Key=entry.Key,Speaker=entry.Speaker,Text=entry.Text,IsSave=entry.IsSave,
                    Args=entry.Args==null?null:entry.Args.Select(a=>a==null?null:new StoryLogArgState{IsKey=a.IsKey,Value=a.Value}).ToArray()});
            StoryLogRules.RequireShape(state);
            return state;
        }
        // 写入我们自己的 GameSave 副本（不是原版对象）；与原版 CreateSaveData(true) 同一规则：untilRestartPoint = 当前场景为 Story。
        internal static void Project(GameSave target,StoryLogState state,bool untilRestartPoint)
        {
            target.StoryLogs=StoryLogRules.Project(state,untilRestartPoint).Select(s=>new StoryLogSave{Type=(StoryLogType)s.Type,Key=s.Key,Speaker=s.Speaker,
                Args=s.Args==null?null:s.Args.Select(a=>a==null?null:new StoryLogArg{IsKey=a.IsKey,Value=a.Value}).ToArray()}).ToList();
        }
        // 期望世界的保存投影按其自身场景规则由期望运行记录重算（运行记录本身另行逐项相等核对）。
        internal static GameSave Expect(GameSave expected,StoryLogState log)
        {var copy=ValueGraph.Copy(expected);Project(copy,log,copy.CurrentScene=="Story");return copy;}
    }
}
