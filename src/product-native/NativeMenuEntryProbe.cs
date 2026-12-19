using System;
using UnityEngine;
namespace Xunji.ProductNative
{
    public sealed partial class NativeMenuEntry
    {
        // 点击探针：鼠标点到了入口但按钮回调没跑，就把点击当时的状态报给菜单。不改变点击结果。
        private readonly Action<string> rejected;
        private Color idleColor=Color.white;private bool shownOpen=true;
        private int clickFrame=-1,acceptedFrame=-2;private string clickState;
        private void NoteClick(){clickFrame=Time.frameCount;clickState="interactable="+button.interactable+" ready="+Ready;}
        private void NoteAccepted(){acceptedFrame=Time.frameCount;}
        private void FlushClick()
        {
            if(clickFrame<0)return;
            var missed=acceptedFrame!=clickFrame;var state=clickState;clickFrame=-1;clickState=null;
            if(missed)rejected?.Invoke(state);
        }
    }
}
