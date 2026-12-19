using System;
using Fungus;
using HarmonyLib;
using MoonSharp.Interpreter;
using UnityEngine.Events;
namespace Xunji.ExecutionNative
{
    public sealed partial class NativeExecutionConnection
    {
        private readonly NativeChoiceCallbacks choices;
        private void PatchChoices()
        {
            var lua=NativeFields.Method(typeof(MenuDialog),"AddOption",typeof(string),typeof(bool),typeof(LuaEnvironment),typeof(Closure));
            var action=NativeFields.Method(typeof(MenuDialog),"AddOption",typeof(string),typeof(bool),typeof(bool),typeof(UnityAction));
            if(Harmony.GetPatchInfo(lua)?.Owners.Count>0 || Harmony.GetPatchInfo(action)?.Owners.Count>0)throw new InvalidOperationException("原选择委托已有接管");
            harmony.Patch(lua,prefix:new HarmonyMethod(typeof(NativeExecutionConnection),nameof(ChoiceBuilding)),finalizer:new HarmonyMethod(typeof(NativeExecutionConnection),nameof(ChoiceBuilt)));
            harmony.Patch(action,prefix:new HarmonyMethod(typeof(NativeExecutionConnection),nameof(ChoiceAction)));
        }
        private static void ChoiceBuilding(MenuDialog __instance,LuaEnvironment __2,out bool __state)
        {__state=active?.choices.Begin(__instance,__2,active.routines)==true;}
        private static Exception ChoiceBuilt(Exception __exception,bool __state)
        {active?.choices.End(__state,__exception);return __exception;}
        private static void ChoiceAction(MenuDialog __instance,string __0,ref UnityAction __3)
        {active?.choices.Wrap(__instance,__0,ref __3);}
    }
}
