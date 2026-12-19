using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Xunji.Product;
namespace Xunji.ProductHost
{
    internal sealed class NativeInputLease:IDisposable
    {
        private static NativeInputLease current;
        private static int releasedFrame=-1,releasedScene;
        private readonly RetryableCleanup owned=new RetryableCleanup();
        private readonly EventSystem input;
        private readonly GameObject selected,page;
        private readonly Canvas canvas;
        private readonly MenuPageContext context;
        private bool closed,focusTried;
        private GameObject focusBefore;
        internal static bool Held=>current!=null;
        internal static bool BlocksNative=>Held || releasedFrame==Time.frameCount && releasedScene==SceneManager.GetActiveScene().handle;
        internal static bool Allows(GameObject target)=>current==null || target==null || target.transform.IsChildOf(current.page.transform);
        internal static bool AllowsFocus(EventSystem system,GameObject target)=>current==null || system!=current.input || Allows(target);
        internal static bool AllowsRaycast(GraphicRaycaster raycaster)=>current==null?!BlocksNative:raycaster!=null && raycaster.transform.IsChildOf(current.page.transform);
        internal NativeInputLease(Canvas host,GameObject pageRoot,MenuPageContext source)
        {
            input=EventSystem.current;
            if(current!=null || input==null || !input.isActiveAndEnabled || host==null || pageRoot==null || source==null || !source.CanBrowse || !pageRoot.transform.IsChildOf(host.transform))
                throw new InvalidOperationException("原生输入租约前提不满足");
            canvas=host;page=pageRoot;context=source;selected=input.currentSelectedGameObject;current=this;
            try
            {
                // 原面板已有不可重复添加的CanvasGroup；只通过自有射线/焦点/原生输入守卫隔离。
                // 不添加、禁用或改写任何原版CanvasGroup，也不改变原按钮可用状态。
                owned.Add("恢复焦点",RestoreFocus);
                input.SetSelectedGameObject(null);
            }
            catch{Dispose();throw;}
        }
        internal void Check()
        {
            if(closed || current!=this || input==null || !input.isActiveAndEnabled || EventSystem.current!=input || canvas==null || !canvas.isActiveAndEnabled || page==null)
                throw new InvalidOperationException("原生输入宿主已失效");
        }
        private void RestoreFocus()
        {
            if(input==null || EventSystem.current!=input || !input.isActiveAndEnabled || SceneManager.GetActiveScene().handle!=context.SceneHandle)return;
            // 租约已放开，重试时选择变了只有两种可能：上次设置已生效，或玩家选了别的。两者都不再动。
            // 用 Unity 的 != 比较：册页控件销毁后等同 null，不算玩家改选。
            if(!focusTried){focusTried=true;focusBefore=input.currentSelectedGameObject;}
            else if(input.currentSelectedGameObject!=focusBefore)return;
            var snapshot=NativeMenuSnapshot.Read();if(snapshot==null || !snapshot.Context.CanBrowse || !context.SameOwner(snapshot.Context))return;
            if(selected!=null && selected.activeInHierarchy)
            {
                var selectable=selected.GetComponent<Selectable>();if(selectable!=null && selectable.IsInteractable()){input.SetSelectedGameObject(selected);return;}
            }
            if(snapshot.Template!=null && snapshot.Template.IsInteractable())input.SetSelectedGameObject(snapshot.Template.gameObject);
        }
        public void Dispose()
        {
            // 输入租约先放开；恢复焦点失败时留给下次重试。
            if(!closed)
            {
                closed=true;
                if(current==this){current=null;releasedFrame=Time.frameCount;releasedScene=context.SceneHandle;}
            }
            owned.Dispose();
        }
    }
}
