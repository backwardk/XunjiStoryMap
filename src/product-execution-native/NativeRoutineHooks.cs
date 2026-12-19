using System;
using System.Collections;
using Fungus;
using HarmonyLib;
namespace Xunji.ExecutionNative
{
    public sealed partial class NativeExecutionConnection
    {
        private readonly NativeOwnedRoutines routines=new NativeOwnedRoutines();
        private void PatchRoutines()
        {
            var root=AccessTools.DeclaredMethod(typeof(LuaEnvironment),"RunLuaCoroutine")??throw new MissingMethodException("RunLuaCoroutine");
            var unity=NativeFields.Method(typeof(LuaEnvironment),"RunUnityCoroutine",typeof(IEnumerator));
            if(Harmony.GetPatchInfo(root)?.Owners.Count>0 || Harmony.GetPatchInfo(unity)?.Owners.Count>0)
                throw new InvalidOperationException("原执行协程已有接管，来源撤销不叠加");
            harmony.Patch(root,postfix:new HarmonyMethod(typeof(NativeExecutionConnection),nameof(RootRoutineCreated)));
            harmony.Patch(unity,prefix:new HarmonyMethod(typeof(NativeExecutionConnection),nameof(UnityRoutineStarting)));
        }
        private static void RootRoutineCreated(LuaEnvironment __instance,ref IEnumerator __result)
        {if(active!=null && __result!=null)__result=active.routines.Wrap(__instance,__result);}
        private static void UnityRoutineStarting(LuaEnvironment __instance,ref IEnumerator __0)
        {if(active!=null && __0!=null)__0=active.routines.Wrap(__instance,__0);}
    }
}
