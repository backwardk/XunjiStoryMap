using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
namespace Xunji.Execution
{
    // 有限心上人修改：世界与运行属性同步；雪山由分支载荷内部复用，不补原版回答或结缘结果。
    public sealed class RomancePremiseChange
    {
        public const string BranchId="sister-marriage-response";
        public readonly int ExpectedLover;
        public int TargetLover {get;}
        public RomancePremiseChange(int expectedLover):this(expectedLover,0){}
        private RomancePremiseChange(int expectedLover,int target){ExpectedLover=expectedLover;TargetLover=target;}
        internal static RomancePremiseChange ForSnow(int expectedLover)=>new RomancePremiseChange(expectedLover,5);
        internal void RequireTarget(EntryTarget target)
        {
            if(TargetLover!=0 || target.EventId!="sister-marriage" || target.Script!="ch5_2_1" || target.Flags.Count!=0)
                throw new InvalidDataException("感情前情与核定入口不符");
        }
        public T ApplyWorld<T>(T source) where T:class=>Apply(source,"Key",item=>Equals(item,"lover"));
        public static int ReadLover<T>(T source) where T:class
        {
            var stats=typeof(T).GetField("Stats")?.GetValue(source) as IList;
            if(stats==null)throw new InvalidDataException("缺少心上人属性表");
            var rows=stats.Cast<object>().Where(s=>Equals(Read(s,"Key"),"lover")).ToArray();
            if(rows.Length!=1 || !(Read(rows[0],"Value") is int value))throw new InvalidDataException("心上人属性缺失或重复");
            return value;
        }
        public T ApplyAttachments<T>(T source) where T:class=>Apply(source,"Type",item=>item!=null && item.GetType().IsEnum &&
            item.ToString()=="愛人" && Convert.ToInt32(item)==25);
        private T Apply<T>(T source,string identity,Func<object,bool> matches) where T:class
        {
            var copy=ValueGraph.Copy(source);
            var field=typeof(T).GetField("Stats");
            if(field==null || !(field.GetValue(source) is IList before) || !(field.GetValue(copy) is IList after))
                throw new InvalidDataException("前情调整缺少完整属性表");
            var selected=Enumerable.Range(0,before.Count).Where(i=>matches(Read(before[i],identity))).ToArray();
            if(selected.Length!=1)throw new InvalidDataException("心上人属性缺失或重复");
            int index=selected[0];
            if(!(Read(before[index],"Value") is int value) || value!=ExpectedLover)throw new InvalidDataException("感情状态已改变，请重新核对");
            if(identity=="Type")
            {
                if(!(Read(before[index],"Min") is int min) || !(Read(before[index],"Max") is int max) || TargetLover<min || TargetLover>max)
                    throw new InvalidDataException("目标感情状态超出原属性范围");
            }
            after[index].GetType().GetField("Value").SetValue(after[index],TargetLover);
            ValueGraph.RequireEqual(source,copy,"Stats");
            if(before.Count!=after.Count)throw new InvalidDataException("属性表顺序/长度变化");
            for(int i=0;i<before.Count;i++)
            {
                if(i==index)
                {
                    ValueGraph.RequireEqual(before[i],after[i],"Value");
                    if(!Equals(Read(after[i],"Value"),TargetLover))throw new InvalidDataException("感情前情写入不符");
                }
                else ValueGraph.RequireEqual(before[i],after[i]);
            }
            return copy;
        }
        private static object Read(object value,string name)
        {
            var field=value?.GetType().GetField(name,BindingFlags.Public|BindingFlags.Instance);
            if(field==null)throw new InvalidDataException("前情字段结构不符："+name);
            return field.GetValue(value);
        }
    }
}
