using System;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using Fungus;
namespace Xunji.ExecutionNative
{
    // CL-016：原剧情回顾的权威拥有者。依据 Fungus.dll（16DCD300…）实际 IL：
    // FungusManager.get_Instance 缺实例时会新建 DontDestroyOnLoad 物件（禁止调用）；Awake 以 GetComponent<NarrativeLog>() 缓存同物件上的日志（RequireComponent）；
    // StoryManager.Start 清的正是 FungusManager.Instance.NarrativeLog。所以只读已存在的静态 volatile `instance` 与其 `<NarrativeLog>k__BackingField`，
    // 不按“全局唯一活跃 NarrativeLog”猜，也不要求它属于 Story 场景（原版为全局常驻）。缺失/销毁/错物件/未启用一律拒绝，不补建。
    internal static class NativeFungusLog
    {
        private const BindingFlags Static=BindingFlags.Static|BindingFlags.NonPublic|BindingFlags.DeclaredOnly;
        private const BindingFlags Instance=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.DeclaredOnly;
        internal static NarrativeLog Owner()
        {
            var cache=typeof(FungusManager).GetField("instance",Static);
            if(cache==null || cache.FieldType!=typeof(FungusManager) || !cache.GetRequiredCustomModifiers().Contains(typeof(IsVolatile)))throw new InvalidOperationException("FungusManager 实例缓存字段与核定版本不同");
            var quitting=typeof(FungusManager).GetField("applicationIsQuitting",Static);
            if(quitting==null || quitting.FieldType!=typeof(bool))throw new InvalidOperationException("FungusManager 退出标记字段与核定版本不同");
            if((bool)quitting.GetValue(null))throw new InvalidOperationException("Fungus 正在退出，原剧情回顾不可读");
            var manager=cache.GetValue(null) as FungusManager;
            if(manager==null)throw new InvalidOperationException("FungusManager 尚未建立，不代为创建");
            var field=typeof(FungusManager).GetField("<NarrativeLog>k__BackingField",Instance);
            if(field==null || field.FieldType!=typeof(NarrativeLog))throw new InvalidOperationException("FungusManager 日志缓存字段与核定版本不同");
            var log=field.GetValue(manager) as NarrativeLog;
            if(log==null)throw new InvalidOperationException("FungusManager 未缓存原剧情回顾");
            if(log.gameObject!=manager.gameObject)throw new InvalidOperationException("原剧情回顾不在 FungusManager 自身物件上");
            if(!manager.gameObject.activeInHierarchy || !log.isActiveAndEnabled)throw new InvalidOperationException("原剧情回顾未启用（不会接收对白）");
            return log;
        }
    }
}
