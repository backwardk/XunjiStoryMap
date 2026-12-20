using System;
using System.Reflection;
using System.Collections.Generic;
using HarmonyLib;
namespace Xunji.ExecutionNative
{
    internal static class NativeFields
    {
        internal static void RequireFree(string area,MethodBase method)
        {
            var owners=Harmony.GetPatchInfo(method)?.Owners;
            if(owners!=null && owners.Count>0)throw new Xunji.Product.OccupiedHook(area,method,owners);
        }
        private static readonly Dictionary<Type,FieldInfo> Singletons=new Dictionary<Type,FieldInfo>();
        internal static FieldInfo Field(Type type,string name)=>AccessTools.Field(type,name)??throw new MissingFieldException(type.FullName,name);
        internal static T Get<T>(object owner,string name)=>(T)Field(owner.GetType(),name).GetValue(owner);
        internal static void Set(object owner,string name,object value)=>Field(owner.GetType(),name).SetValue(owner,value);
        internal static T Existing<T>() where T:class
        {
            var type=typeof(T);
            if(!Singletons.TryGetValue(type,out var field))
            {
                for(var current=type;current!=null && field==null;current=current.BaseType)
                    field=current.GetField("_instance",BindingFlags.Static|BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.DeclaredOnly)??
                        current.GetField("<Instance>k__BackingField",BindingFlags.Static|BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.DeclaredOnly);
                if(field!=null)Singletons.Add(type,field);
            }
            return field?.GetValue(null) as T??throw new InvalidOperationException("原版对象未就绪："+type.Name);
        }
        internal static MethodInfo Method(Type type,string name,params Type[] args)=>AccessTools.DeclaredMethod(type,name,args)??throw new MissingMethodException(type.FullName,name);
    }
}
