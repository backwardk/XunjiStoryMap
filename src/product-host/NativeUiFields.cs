using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
namespace Xunji.ProductHost
{
    internal static class NativeUiFields
    {
        private static readonly Dictionary<string,FieldInfo> cache=new Dictionary<string,FieldInfo>();
        private static FieldInfo Field(Type type,string name)
        {
            var key=type.FullName+"/"+name;if(cache.TryGetValue(key,out var known))return known;
            for(var current=type;current!=null;current=current.BaseType)
            {
                var result=current.GetField(name,BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance|BindingFlags.Static|BindingFlags.DeclaredOnly);
                if(result!=null){cache.Add(key,result);return result;}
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
