using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
namespace Xunji.ProductHost
{
    internal static class NativeUiFields
    {
        // 每帧读取菜单状态。按实际类型分桶，只缓存字段元数据，不保存场景对象或字段值。
        private static readonly Dictionary<Type,Dictionary<string,FieldInfo>> cache=
            new Dictionary<Type,Dictionary<string,FieldInfo>>();
        private static FieldInfo Field(Type type,string name)
        {
            if(cache.TryGetValue(type,out var fields) && fields.TryGetValue(name,out var known))return known;
            for(var current=type;current!=null;current=current.BaseType)
            {
                var result=current.GetField(name,BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance|BindingFlags.Static|BindingFlags.DeclaredOnly);
                if(result==null)continue;
                if(fields==null)
                {
                    fields=new Dictionary<string,FieldInfo>(StringComparer.Ordinal);
                    cache.Add(type,fields);
                }
                fields.Add(name,result);
                return result;
            }
            throw new MissingFieldException(type.FullName,name);
        }
        internal static T Read<T>(object owner,string name)
        {if(owner==null || owner is UnityEngine.Object obj && obj==null)return default;return (T)Field(owner.GetType(),name).GetValue(owner);}
        internal static T Cached<T>(Type type,string field="<Instance>k__BackingField") where T:class
            =>Field(type,field).GetValue(null) as T;
        internal static T Optional<T>(object owner,string name) where T:class
        {try{return Read<T>(owner,name);}catch(MissingFieldException){return null;}}
    }
}
