using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
namespace Xunji.Execution
{
    // 只复制数据传输对象，禁止 Unity/委托/隐藏字段；不使用会改变 null 的 JSON 往返。
    public static class ValueGraph
    {
        private sealed class Identity:IEqualityComparer<object>
        {public new bool Equals(object a,object b)=>ReferenceEquals(a,b);public int GetHashCode(object v)=>RuntimeHelpers.GetHashCode(v);}
        public static T Copy<T>(T source)=>(T)CopyValue(source,new Dictionary<object,object>(new Identity()),0);
        private static bool Scalar(Type t)=>t.IsPrimitive || t.IsEnum || t==typeof(string) || t==typeof(decimal);
        private static FieldInfo[] Fields(Type t)
        {
            if(t.BaseType!=typeof(object) && !t.IsValueType)throw new InvalidDataException("不支持继承对象："+t.FullName);
            var fields=t.GetFields(BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance);
            if(fields.Length==0 || fields.Any(f=>!f.IsPublic || f.IsInitOnly))throw new InvalidDataException("不支持隐藏/只读字段："+t.FullName);
            return fields.OrderBy(f=>f.Name,StringComparer.Ordinal).ToArray();
        }
        private static object CopyValue(object value,Dictionary<object,object> seen,int depth)
        {
            if(value==null)return null;var t=value.GetType();if(Scalar(t))return value;
            if(depth>64)throw new InvalidDataException("数据图过深");
            if(seen.TryGetValue(value,out var known))return known;
            if(t.IsArray)
            {
                var array=(Array)value;if(array.Rank!=1 || array.GetLowerBound(0)!=0)throw new InvalidDataException("只支持一维数组");
                var result=Array.CreateInstance(t.GetElementType(),array.Length);seen.Add(value,result);
                for(int i=0;i<array.Length;i++)result.SetValue(CopyValue(array.GetValue(i),seen,depth+1),i);return result;
            }
            if(t.IsGenericType && t.GetGenericTypeDefinition()==typeof(List<>))
            {
                var result=(IList)Activator.CreateInstance(t);seen.Add(value,result);
                foreach(var item in (IList)value)result.Add(CopyValue(item,seen,depth+1));return result;
            }
            var fields=Fields(t);var copy=Activator.CreateInstance(t);seen.Add(value,copy);
            foreach(var f in fields)f.SetValue(copy,CopyValue(f.GetValue(value),seen,depth+1));return copy;
        }
        public static string Difference(object expected,object actual,params string[] ignoredRootFields)
            =>Compare(expected,actual,"$",new HashSet<string>(ignoredRootFields??Array.Empty<string>(),StringComparer.Ordinal),0);
        private static string Compare(object a,object b,string path,HashSet<string> ignored,int depth)
        {
            if(a==null || b==null)return a==b?null:path;
            var t=a.GetType();if(t!=b.GetType())return path+".type";
            if(Scalar(t))return a.Equals(b)?null:path;
            if(depth>64)throw new InvalidDataException("比较图过深或有环");
            if(a is IList aa && b is IList bb)
            {
                if(aa.Count!=bb.Count)return path+".Count";
                for(int i=0;i<aa.Count;i++){var diff=Compare(aa[i],bb[i],path+"["+i+"]",ignored,depth+1);if(diff!=null)return diff;}return null;
            }
            foreach(var f in Fields(t))
            {if(depth==0 && ignored.Contains(f.Name))continue;var diff=Compare(f.GetValue(a),f.GetValue(b),path+"."+f.Name,ignored,depth+1);if(diff!=null)return diff;}
            return null;
        }
        // 剧情和战斗的存读验收都核人物、行囊和武学。天气、商店刷新和回想另行核对。
        private static readonly string[] CarryGroups={
            "$.MainMission.","$.SubMissions","$.EventFlags","$.Stats","$.Relationships",
            "$.Books","$.BattleSkill","$.Talents","$.CurrentUpgrade","$.PoisonUpgradeItem",
            "$.WeaponUpgradeItem","$.UpgradeItemBackups","$.SpecialItems","$.Miscs"
        };
        internal static string[] ContinuationFields(object world)
        {
            return Flatten(world).Where(p=>
                CarryGroups.Any(group=>p.Key.StartsWith(group,StringComparison.Ordinal)) ||
                p.Key=="$.CurrentYear" || p.Key=="$.CurrentMonth" || p.Key=="$.CurrentStage")
                .OrderBy(p=>p.Key,StringComparer.Ordinal).Select(p=>p.Key+" = "+p.Value).ToArray();
        }
        // 按原版 Key/Name/Id 展开列表，单个条目的增删不改变其他唯一项的下标。
        public static Dictionary<string,string> Flatten(object value)
        {var result=new Dictionary<string,string>(StringComparer.Ordinal);FlattenInto(value,"$",result,0);return result;}
        private static void FlattenInto(object value,string path,Dictionary<string,string> result,int depth)
        {
            if(value==null){result.Add(path,"null");return;}
            var t=value.GetType();if(Scalar(t)){result.Add(path,Convert.ToString(value,System.Globalization.CultureInfo.InvariantCulture));return;}
            if(depth>64)throw new InvalidDataException("数据图过深");
            if(value is IList list)
            {
                result.Add(path+".Count",list.Count.ToString(System.Globalization.CultureInfo.InvariantCulture));
                // 结清的各条支线共用 clear。旗标和回想也可能重名，不能让后一项覆盖前一项。
                var keys=new string[list.Count];
                var first=new Dictionary<string,int>(StringComparer.Ordinal);
                var repeats=new Dictionary<string,int>(StringComparer.Ordinal);
                for(int i=0;i<list.Count;i++)
                {
                    var key=ItemKey(list[i],i);
                    if(!first.TryGetValue(key,out var at)){first.Add(key,i);keys[i]=key;continue;}
                    // 唯一项仍按原路径查找，重名项从第一项起编号。序号不写入存档。
                    if(!repeats.TryGetValue(key,out var count)){keys[at]=key+"#1";count=1;}
                    repeats[key]=++count;
                    keys[i]=key+"#"+count.ToString(System.Globalization.CultureInfo.InvariantCulture);
                }
                for(int i=0;i<list.Count;i++)FlattenInto(list[i],path+"["+keys[i]+"]",result,depth+1);
                return;
            }
            foreach(var f in Fields(t))FlattenInto(f.GetValue(value),path+"."+f.Name,result,depth+1);
        }
        private static string ItemKey(object item,int index)
        {
            if(item==null)return index.ToString(System.Globalization.CultureInfo.InvariantCulture);
            foreach(var name in new[]{"Key","Name","Id"})
            {var f=item.GetType().GetField(name);if(f!=null && f.FieldType==typeof(string) && f.GetValue(item) is string s && s.Length>0)
                return s.Replace("%","%25").Replace("#","%23").Replace("[","%5B").Replace("]","%5D").Replace("\r","%0D").Replace("\n","%0A");}
            return index.ToString(System.Globalization.CultureInfo.InvariantCulture);
        }
        public static void RequireEqual(object expected,object actual,params string[] ignoredRootFields)
        {var diff=Difference(expected,actual,ignoredRootFields);if(diff!=null)throw new InvalidDataException("状态不一致："+diff);}
    }
}
