using UnityEngine;
using UnityEngine.UI;
namespace Xunji.ProductHost
{
    // 自有询问框打开期间，原版输入一律停住，只放行框内的按钮、射线和焦点。框随场景销毁时自动失效。
    internal static class NativeModalInput
    {
        private static GameObject root;
        internal static bool Held=>root!=null;
        internal static void Hold(GameObject owner){root=owner;}
        internal static void Release(GameObject owner){if(ReferenceEquals(root,owner) || root==null)root=null;}
        internal static bool Allows(GameObject target)=>!Held || target!=null && target.transform.IsChildOf(root.transform);
        internal static bool AllowsFocus(GameObject target)=>!Held || target==null || target.transform.IsChildOf(root.transform);
        internal static bool AllowsRaycast(GraphicRaycaster raycaster)=>!Held || raycaster!=null && raycaster.transform.IsChildOf(root.transform);
    }
}
