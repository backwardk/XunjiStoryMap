using UnityEngine.UI;

namespace Xunji.ProductNative
{
    public sealed partial class NativeMenuEntry
    {
        private Selectable above,below;
        private bool linked;

        // 标题原版使用显式上下邻项。只有在原来相邻的两行之间插入，保留其他方向和外部导航。
        private void ConnectRow()
        {
            if(linked || template==null || template.navigation.mode!=Navigation.Mode.Explicit)return;
            var previous=placedAbove==null?template:template.navigation.selectOnUp;
            var next=placedAbove==null?template.navigation.selectOnDown:template;
            if(previous!=null && (previous.transform.parent!=parent || previous.navigation.mode!=Navigation.Mode.Explicit ||
                previous.navigation.selectOnDown!=next))return;
            if(next!=null && (next.transform.parent!=parent || next.navigation.mode!=Navigation.Mode.Explicit ||
                next.navigation.selectOnUp!=previous))return;
            // 无布局组件时按钮可能在列末，不能抢占模板下面原有的邻项。
            if(rowGroup==null && placedAbove==null && next!=null)return;
            above=previous;below=next;linked=true;
            button.navigation=new Navigation{mode=Navigation.Mode.Explicit,selectOnUp=above,selectOnDown=below};
            if(above!=null){var nav=above.navigation;nav.selectOnDown=button;above.navigation=nav;}
            if(below!=null){var nav=below.navigation;nav.selectOnUp=button;below.navigation=nav;}
        }

        private void DisconnectRow()
        {
            if(!linked)return;
            if(above!=null && ReferenceEquals(above.navigation.selectOnDown,button))
            {var nav=above.navigation;nav.selectOnDown=below;above.navigation=nav;}
            if(below!=null && ReferenceEquals(below.navigation.selectOnUp,button))
            {var nav=below.navigation;nav.selectOnUp=above;below.navigation=nav;}
            above=below=null;linked=false;
        }
    }
}
