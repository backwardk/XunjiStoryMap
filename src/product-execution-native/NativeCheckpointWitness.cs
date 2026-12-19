using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Mortal.Core;
using Mortal.Story;
using UnityEngine;
using Xunji.Execution;
namespace Xunji.ExecutionNative
{
    [Serializable] public sealed class CheckpointCountWitness
    {public string Group,Key,Alias;public int Index,Count;public bool Exists;}
    internal static class NativeCheckpointWitness
    {
        internal static CheckpointCountWitness[] Capture()
        {
            var manager=NativeFields.Existing<CheckPointManager>();var rows=new List<CheckpointCountWitness>();var aliases=new Dictionary<UnityEngine.Object,string>();
            var switches=NativeFields.Get<SwitchResultConfig[]>(manager,"_switchList");
            if(switches==null || switches.Length==0)throw new InvalidOperationException("原Switch配置缺失");
            for(int i=0;i<switches.Length;i++)Read(switches[i],"Switch["+i+"]",rows,aliases);
            Read(NativeFields.Get<ConditionResultConfig>(manager,"_condition"),"Condition",rows,aliases);
            Read(NativeFields.Get<DiceResultConfig>(manager,"_dice"),"Dice",rows,aliases);
            if(rows.Count<4 || rows.Count>20000)throw new InvalidOperationException("原生计数登记不属于有限范围");
            return rows.OrderBy(r=>r.Group,StringComparer.Ordinal).ThenBy(r=>r.Index).ToArray();
        }
        private static void Read(object config,string group,List<CheckpointCountWitness> rows,Dictionary<UnityEngine.Object,string> aliases)
        {
            if(config==null || !(NativeFields.Get<object>(config,"_list") is IEnumerable list))throw new InvalidOperationException("计数配置列表未就绪："+group);
            int index=0;
            foreach(var item in list)
            {
                var asset=item as UnityEngine.Object;
                // 原配置可以含空槽/同名/同一资源别名，逐槽保留而不是跳过或按名字合并。
                if(asset==null){rows.Add(new CheckpointCountWitness{Group=group,Index=index++,Exists=false});continue;}
                if(!aliases.TryGetValue(asset,out var alias)){alias=group+"/"+index;aliases.Add(asset,alias);}
                rows.Add(new CheckpointCountWitness{Group=group,Index=index++,Key=asset.name,Alias=alias,Exists=true,Count=NativeFields.Get<int>(item,"_count")});
            }
        }
        internal static void VerifyFinitePrefix(CheckpointCountWitness[] before,CheckpointCountWitness[] waiting)
        {
            if(before==null || waiting==null || before.Length!=waiting.Length || before.Any(r=>r.Count!=0))throw new InvalidOperationException("来源首脚本前不是已核定的原生零计数起点");
            var changes=new Dictionary<string,int>(StringComparer.Ordinal);
            var counted=new HashSet<string>(StringComparer.Ordinal);
            for(int i=0;i<before.Length;i++)
            {
                var a=before[i];var b=waiting[i];if(a.Group!=b.Group || a.Index!=b.Index || a.Key!=b.Key || a.Exists!=b.Exists || a.Alias!=b.Alias || b.Count<0)throw new InvalidOperationException("前缀计数配置身份变化");
                if(b.Count==0)continue;
                if(!counted.Add(b.Alias))continue;
                if(!b.Group.StartsWith("Switch[",StringComparison.Ordinal) || changes.ContainsKey(b.Key))throw new InvalidOperationException("出现未核定计数来源");
                changes.Add(b.Key,b.Count);
            }
            var expected=new Dictionary<string,int>{{"Ch_5_2_1_001",1},{"S_Beh_GE_60",1},{"Ch_5_2_1_002",1},{"Lover_Sister_001",2}};
            if(changes.Count!=expected.Count || expected.Any(p=>!changes.TryGetValue(p.Key,out var count) || count!=p.Value))throw new InvalidOperationException("原生五次Switch的内部计数增量不同");
        }
    }
}
