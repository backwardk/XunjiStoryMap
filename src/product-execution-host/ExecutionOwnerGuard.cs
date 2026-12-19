using System;
using System.Collections.Generic;
using System.Linq;
using BepInEx.Bootstrap;
using HarmonyLib;
namespace Xunji.ExecutionHost
{
    // CL-020 补充：桥的 Harmony owner 是固定字符串，同一源码另编进 RuntimeValidation；active 是各程序集自己的静态字段，互相看不见。
    // 桥构造失败时 catch 会无条件 UnpatchSelf，按 owner 卸掉别的模块的补丁。所以必须在任何桥代码运行之前拒绝，不能靠构造清理。
    internal static class ExecutionOwnerGuard
    {
        internal const string ValidationPlugin="local.mortal.storymap.isolated-validation",LegacyPlugin="local.mortal.storymap";
        internal const string ValidationAssembly="Xunji.RuntimeValidation",OwnerPrefix="local.mortal.storymap.execution.";
        internal static string Conflict(IEnumerable<string> plugins,IEnumerable<string> assemblies,IEnumerable<string> patchOwners)
        {
            var plugin=plugins.FirstOrDefault(p=>p==ValidationPlugin || p==LegacyPlugin);if(plugin!=null)return "已加载插件 "+plugin;
            if(assemblies.Contains(ValidationAssembly))return "已加载验证程序集 "+ValidationAssembly;
            var owner=patchOwners.FirstOrDefault(o=>o!=null && o.StartsWith(OwnerPrefix,StringComparison.Ordinal));
            return owner==null?null:"已有同名执行补丁 "+owner;
        }
        private static IEnumerable<string> PatchOwners()
            =>Harmony.GetAllPatchedMethods().SelectMany(m=>(IEnumerable<string>)Harmony.GetPatchInfo(m)?.Owners??Enumerable.Empty<string>());
        internal static void Require()
        {
            var conflict=Conflict(Chainloader.PluginInfos.Keys,AppDomain.CurrentDomain.GetAssemblies().Select(a=>a.GetName().Name),PatchOwners());
            if(conflict!=null)throw new InvalidOperationException("执行桥未安装，既有补丁未动："+conflict);
        }
    }
}
