using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Fungus;
using HarmonyLib;
using Mortal.Core;
using Mortal.Free;
using Mortal.Story;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using Xunji.Product;
namespace Xunji.ProductHost
{
    // 显式安装/卸载自有补丁，且仅在自有模态租约期间拦截原版输入。
    internal sealed class NativeInputHooks:IDisposable
    {
        private const string Id="local.mortal.storymap.product-browser.input";
        private readonly Harmony harmony=new Harmony(Id);
        private static Action invalidate;
        private static MethodInfo Method(Type type,string name,params Type[] args)
            =>type.GetMethod(name,BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance|BindingFlags.DeclaredOnly,null,args,null)??throw new MissingMethodException(type.FullName,name);
        private static MethodInfo Void(MethodInfo method)=>method.ReturnType==typeof(void)?method:throw new MissingMethodException(method.DeclaringType.FullName,method.Name+"（返回值与核定签名不同）");
        private static IEnumerable<MethodInfo> NativeTargets()
        {
            foreach(var name in new[]{"MenuActionChanged","StatusActionChanged","LogActionChanged","AutoActionChanged","SubmitActionChanged","SkipActionPerformed","SkipActionCanceled"})yield return Method(typeof(StoryManager),name,typeof(InputAction.CallbackContext));
            foreach(var name in new[]{"SaveActionPerformed","MenuActionChanged","StatusActionChanged","NextInputAction","ToggleSelectedPerformed"})yield return Method(typeof(FreeManager),name,typeof(InputAction.CallbackContext));
            // CL-014：新版 Free 官方回想的三条打开路径（热键、按钮、直接打开；后两者都进 OpenStoryLog）。按完整签名取，返回值也须为 void。
            // 面板自身的 Esc 关闭（StoryLogPanel.CloseActionPerformed）不拦，原版关闭照常。
            yield return Void(Method(typeof(FreeManager),"LogActionPerformed",typeof(InputAction.CallbackContext)));
            yield return Void(Method(typeof(FreeManager),"LogButtonClick",typeof(PointerEventData)));
            yield return Void(Method(typeof(FreeManager),"OpenStoryLog"));
            foreach(var name in new[]{"ContinueButtonClick","SaveButtonClick","ConfirmSaveButtonClick","CancelSaveButtonClick","LoadButtonClick","TitleButtonClick","SystemSettingButtonClick"})yield return Method(typeof(MenuPanel),name);
            foreach(var type in new[]{typeof(StoryManager),typeof(FreeManager)})foreach(var name in new[]{"MenuButtonClick","StatusButtonClick"})yield return Method(type,name,typeof(PointerEventData));
            yield return Method(typeof(FreeManager),"SaveButtonClick",typeof(PointerEventData));
            foreach(var name in new[]{"NewGame","LoadGame","ContinueGame","OpenSlot","ExitGame"})yield return Method(typeof(TitleManager),name);
            foreach(var name in new[]{"ShowSystemSettingPanel","ShowLibraryPanel"})yield return Method(typeof(TitleManager),name,typeof(bool));
            foreach(var type in new[]{typeof(TitleOptionButton),typeof(MenuToggleButton)})
            {yield return Method(type,"OnPointerClick",typeof(PointerEventData));yield return Method(type,"OnSubmit",typeof(BaseEventData));}
            yield return Method(typeof(DialogInput),"Update");
        }
        // v0.38 产品摘掉返回原路线：不再拦截原版回标题按钮（回标题询问源码在 artifacts/retired-route-return/）。
        internal NativeInputHooks(Action closePage)
        {
            if(invalidate!=null)throw new InvalidOperationException("菜单输入守卫已经连接");
            var native=NativeTargets().ToArray();
            var raycast=Method(typeof(GraphicRaycaster),"Raycast",typeof(PointerEventData),typeof(List<RaycastResult>));
            var focus=Method(typeof(EventSystem),"SetSelectedGameObject",typeof(GameObject),typeof(BaseEventData));
            var pointer=Method(typeof(Button),"OnPointerClick",typeof(PointerEventData));var submit=Method(typeof(Button),"OnSubmit",typeof(BaseEventData));
            var boundaries=new[]{Method(typeof(CommonPanel),"Show",typeof(bool),typeof(bool)),Method(typeof(SceneController),"LoadNewScene",typeof(string)),
                Method(typeof(SceneController),"LoadScene",typeof(string)),Method(typeof(SceneController),"LoadNextScene"),Method(typeof(MenuPanel),"OnInnerPanelOpen"),Method(typeof(TitleManager),"OnPanelOpen")};
            var all=native.Concat(new[]{raycast,focus,pointer,submit}).Concat(boundaries).Distinct().ToArray();
            var others=all.SelectMany(m=>Harmony.GetPatchInfo(m)?.Owners??Enumerable.Empty<string>()).Distinct().ToArray();
            if(others.Length>0)throw new InvalidOperationException("已有菜单或输入补丁，候选宿主不叠加接管："+string.Join("、",others));
            try
            {
                foreach(var target in native)harmony.Patch(target,prefix:Patch(nameof(NativePrefix)));
                harmony.Patch(raycast,prefix:Patch(nameof(RaycastPrefix)));harmony.Patch(focus,prefix:Patch(nameof(FocusPrefix)));
                harmony.Patch(pointer,prefix:Patch(nameof(ButtonPrefix)));harmony.Patch(submit,prefix:Patch(nameof(ButtonPrefix)));
                foreach(var target in boundaries)harmony.Patch(target,prefix:Patch(nameof(ChangingContext)));
                invalidate=closePage;
            }
            catch{harmony.UnpatchSelf();throw;}
        }
        private static HarmonyMethod Patch(string name)=>new HarmonyMethod(typeof(NativeInputHooks),name){priority=Priority.First};
        // CL-014R1：保留原短路次序。NativeHandoffInput.Blocks 读取时会在超时/换场景释放交接；显式放行的原版继续按钮不能先读它。
        private static bool NativePrefix(MethodBase __originalMethod)=>NativeHandoffInput.Allows(__originalMethod) || !NativeHandoffInput.Blocks && !NativeInputLease.BlocksNative && !NativeModalInput.Held;
        private static bool ButtonPrefix(Button __instance)=>!NativeHandoffInput.Blocks && NativeModalInput.Allows(__instance.gameObject) &&
            (!NativeInputLease.BlocksNative || NativeInputLease.Held && NativeInputLease.Allows(__instance.gameObject));
        private static bool RaycastPrefix(GraphicRaycaster __instance)=>!NativeHandoffInput.Blocks && NativeModalInput.AllowsRaycast(__instance) && NativeInputLease.AllowsRaycast(__instance);
        private static bool FocusPrefix(EventSystem __instance,GameObject __0)=>NativeInputLease.AllowsFocus(__instance,__0) && NativeModalInput.AllowsFocus(__0);
        // 关闭自有页后让原版生命周期照常继续；不调用/替换CommonPanel.Show。
        private static void ChangingContext(){if(NativeInputLease.Held)invalidate?.Invoke();}
        public void Dispose(){invalidate=null;harmony.UnpatchSelf();}
    }
}
