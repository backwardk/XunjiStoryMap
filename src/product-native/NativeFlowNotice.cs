using System;
using MortalStoryMap.NativeJournal;
using UnityEngine;
using UnityEngine.UI;
namespace Xunji.ProductNative
{
    // 短暂反馈不取得输入租约，不加射线器，也不挡住原版操作。
    public sealed class NativeFlowNotice:IDisposable
    {
        private GameObject root;
        public NativeFlowNotice(Canvas canvas,Font font,string message)
        {
            if(canvas==null || font==null || canvas.sortingOrder>32760)throw new ArgumentException("提示画布尚未就绪");
            // 1920基准宽1000居中，左缘约460，不压原版左上角图标（右缘约412）。
            var width=Math.Min(1000,((RectTransform)canvas.transform).rect.width-100);
            var box=JournalWidgets.Box(canvas.transform,"Xunji_FlowNotice",new JournalBox(0,0,width,100));root=box.gameObject;
            try
            {
                box.anchorMin=box.anchorMax=box.pivot=new Vector2(.5f,1);box.anchoredPosition=new Vector2(0,-28);
                var overlay=root.AddComponent<Canvas>();overlay.overrideSorting=true;overlay.sortingLayerID=canvas.sortingLayerID;overlay.sortingOrder=canvas.sortingOrder+2;
                var background=root.AddComponent<Image>();background.color=new Color(.88f,.88f,.86f,1);background.raycastTarget=false;
                var label=JournalWidgets.Box(box,"Message",new JournalBox(24,16,width-48,70));
                var text=new JournalTypography(font).Add(label.gameObject,message,26);
                var height=Math.Max(54,JournalTypography.PreferredHeight(text,width-48)+32);
                box.sizeDelta=new Vector2(width,height);label.sizeDelta=new Vector2(width-48,height-32);
            }
            catch{Dispose();throw;}
        }
        public void Dispose(){if(root==null)return;root.SetActive(false);UnityEngine.Object.Destroy(root);root=null;}
    }
}
