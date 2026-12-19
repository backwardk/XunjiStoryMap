using UnityEngine;
using UnityEngine.UI;
namespace Xunji.ProductNative
{
    // CL-001：加原版底板的按钮用 SpriteSwap 换悬停图，Unity 的 SpriteSwap 没有禁用着色；原版菜单也没有“禁用底板”这张图。
    // 不可点时把底板压暗、标题淡化，可点时恢复；只改透明度/明度，不碰 JournalButtonFx 的悬停与选中逻辑（它只改标题颜色本身）。
    internal sealed class PlateDisabledLook:MonoBehaviour
    {
        internal Button Button;internal Image Plate;internal Graphic Label;
        internal static readonly Color Enabled=Color.white,Disabled=new Color(.62f,.60f,.57f,.75f);
        internal float LabelAlpha=.45f;   // UI-001：由册页配色设定（暗底时为原版 0.33）
        private void LateUpdate()
        {
            if(Button==null)return;
            var usable=Button.IsInteractable();
            // CL-002：没有底板时 Plate 为空，只淡化标题。
            if(Plate!=null)Plate.color=usable?Enabled:Disabled;
            if(Label!=null){var c=Label.color;var a=usable?1f:LabelAlpha;if(!Mathf.Approximately(c.a,a))Label.color=new Color(c.r,c.g,c.b,a);}
        }
    }
}
