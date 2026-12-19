using System;
using System.Linq;
using MortalStoryMap;
using MortalStoryMap.NativeJournal;
using UnityEngine;
using UnityEngine.UI;
namespace Xunji.ProductNative
{
    // 只创建一行自有控件；不复制原按钮的监听器，也不改原菜单的开合状态。
    public sealed partial class NativeMenuEntry:IDisposable
    {
        private readonly Button button,template;
        private readonly RectTransform parent;
        private readonly Canvas canvas;
        private readonly Vector2 canvasSize;
        private VerticalLayoutGroup rowGroup;
        private float baselineSpacing,ownedSpacing;
        private bool changedSpacing;
        // 放在菜单上方时的几何记录，宿主写日志用；为空表示在列表里。
        public string placedAbove;
        // 入口文字照抄了原菜单行的哪些样式，宿主写日志用。
        public string captionStyle;
        private readonly Vector3[] corners=new Vector3[4],templateCorners=new Vector3[4];
        private bool disposed;
        public GameObject Root=>button!=null?button.gameObject:null;
        public bool Ready=>!disposed && button!=null && template!=null && parent!=null && template.transform.parent==parent && canvas!=null &&
            ((RectTransform)canvas.transform).rect.size==canvasSize && (!changedSpacing || rowGroup!=null && MenuRowFit.MayRestore(rowGroup.spacing,ownedSpacing));
        public NativeMenuEntry(Button source,Font font,Image brush,Action clicked,Action hidden,Action hover,Action press,Action<string> rejected=null)
        {
            this.rejected=rejected;
            template=source??throw new ArgumentNullException(nameof(source));parent=source.transform.parent as RectTransform;
            if(parent==null || font==null || brush==null)throw new ArgumentException("原菜单行模板尚未就绪");
            canvas=source.GetComponentInParent<Canvas>()?.rootCanvas;
            if(canvas==null)throw new ArgumentException("原菜单画布未就绪");canvasSize=((RectTransform)canvas.transform).rect.size;
            var sourceRect=(RectTransform)source.transform;float width=sourceRect.rect.width,height=Math.Max(42,sourceRect.rect.height);
            if(!EntryGeometryMath.HasArea(width,height) || width<150 || height>canvasSize.y*.3f)throw new InvalidOperationException("原菜单行尺寸不适合加入入口");
            var widgets=new JournalWidgets(new JournalTypography(font),brush,brush,hover,press);
            button=widgets.Button(parent,"Xunji_MenuEntry",new JournalBox(0,0,width,height),"寻迹江湖",()=>{NoteAccepted();if(Ready && button.interactable)clicked();});
            button.gameObject.AddComponent<MenuEntryClickProbe>().Clicked=NoteClick;
            try
            {
                var ownText=button.GetComponentInChildren<Text>(true);
                captionStyle=MenuCaptionStyle.Copy(source,ownText,out var nativeColor);
                var effect=button.GetComponent<JournalButtonFx>();effect.IdleColor=nativeColor??Color.white;effect.SetCurrent(false);idleColor=effect.IdleColor;
                var rect=(RectTransform)button.transform;
                var layout=parent.GetComponent<LayoutGroup>();
                if(layout!=null)
                {
                    if(!(layout is VerticalLayoutGroup vertical))throw new InvalidOperationException("尚未核定此菜单排列方式");
                    var rows=parent.Cast<Transform>().Where(t=>t!=rect && t.gameObject.activeSelf && t.GetComponent<RectTransform>()!=null && !(t.GetComponent<LayoutElement>()?.ignoreLayout??false)).ToArray();
                    float used=height;
                    foreach(var row in rows)
                    {var r=(RectTransform)row;float h=vertical.childControlHeight?LayoutUtility.GetPreferredHeight(r):r.rect.height;used+=h*(vertical.childScaleHeight?Math.Abs(r.localScale.y):1);}
                    ((RectTransform)canvas.transform).GetWorldCorners(corners);
                    float available=parent.rect.yMax-parent.InverseTransformPoint(corners[0]).y-18-vertical.padding.top-vertical.padding.bottom;
                    var element=rect.gameObject.AddComponent<LayoutElement>();
                    if(MenuRowFit.Spacing(available,used,rows.Length+1,vertical.spacing,out var spacing))
                    {
                        rowGroup=vertical;baselineSpacing=vertical.spacing;ownedSpacing=spacing;
                        if(!Mathf.Approximately(baselineSpacing,spacing)){rowGroup.spacing=spacing;changedSpacing=true;}
                        element.minHeight=element.preferredHeight=height;element.flexibleHeight=0;
                        rect.SetSiblingIndex(Math.Min(source.transform.GetSiblingIndex()+1,parent.childCount-1));
                        LayoutRebuilder.ForceRebuildLayoutImmediate(parent);
                    }
                    else
                    {
                        // LINK-30：FORMAL-ACCEPTANCE-03 标题菜单（新版有竖排布局）列表里放不下。不改原菜单行距和顺序，入口不参与排列，放到第一行上方。
                        float canvasTop=parent.InverseTransformPoint(corners[1]).y;
                        var detail="可用="+available.ToString("0.#")+" 需要="+used.ToString("0.#")+" 行数="+(rows.Length+1)+" 菜单顶="+parent.rect.yMax.ToString("0.#")+" 画布顶="+canvasTop.ToString("0.#")+" 画布="+canvasSize.x.ToString("0")+"x"+canvasSize.y.ToString("0");
                        if(!MenuRowFit.AboveSlot(parent.rect.yMax,canvasTop,height,8,out var bottom))throw new InvalidOperationException("原菜单剩余高度不足，上方也放不下："+detail);
                        element.ignoreLayout=true;
                        rect.anchorMin=rect.anchorMax=new Vector2(0,1);rect.pivot=sourceRect.pivot;rect.sizeDelta=new Vector2(width,height);
                        rect.localPosition=new Vector3(sourceRect.localPosition.x,bottom+rect.pivot.y*height,sourceRect.localPosition.z);
                        placedAbove=detail;
                    }
                }
                else
                {
                    // 标题菜单采用原行的锚点和宽度，放在同列最下方；空间不足就拒绝。
                    rect.anchorMin=sourceRect.anchorMin;rect.anchorMax=sourceRect.anchorMax;rect.pivot=sourceRect.pivot;rect.sizeDelta=sourceRect.sizeDelta;
                    float bottom=sourceRect.localPosition.y-sourceRect.pivot.y*sourceRect.rect.height;
                    foreach(var item in parent.GetComponentsInChildren<Button>(false))
                    {if(item==button || item.transform.parent!=parent)continue;var r=(RectTransform)item.transform;if(Math.Abs(r.localPosition.x-sourceRect.localPosition.x)<width*.5f)bottom=Math.Min(bottom,r.localPosition.y-r.pivot.y*r.rect.height);}
                    float y=bottom-8-(1-rect.pivot.y)*height;
                    ((RectTransform)canvas.transform).GetWorldCorners(corners);
                    if(y-rect.pivot.y*height<parent.InverseTransformPoint(corners[0]).y+18)throw new InvalidOperationException("标题菜单剩余高度不足，暂不加入入口");
                    rect.localPosition=new Vector3(sourceRect.localPosition.x,y,sourceRect.localPosition.z);
                }
                // 只调整自己这一行的子控件。原版布局、点击热区和回调不参与复制。
                var caption=MenuCaptionStyle.Find(source);
                if(caption!=null)AlignGraphic(sourceRect,caption.rectTransform,ownText.rectTransform);
                AlignGraphic(sourceRect,brush.rectTransform,effect.Brush.rectTransform);
                effect.Brush.preserveAspect=brush.preserveAspect;
                var lifetime=button.gameObject.AddComponent<MenuEntryLifetime>();lifetime.Hidden=hidden;
                Refresh(false);
            }
            catch{Dispose();throw;}
        }
        private bool Fits()
        {
            if(!Ready)return false;
            ((RectTransform)button.transform).GetWorldCorners(corners);((RectTransform)template.transform).GetWorldCorners(templateCorners);
            var camera=canvas.renderMode==RenderMode.ScreenSpaceOverlay?null:canvas.worldCamera;
            var a=RectTransformUtility.WorldToScreenPoint(camera,corners[0]);var b=RectTransformUtility.WorldToScreenPoint(camera,corners[2]);
            var c=RectTransformUtility.WorldToScreenPoint(camera,templateCorners[0]);var d=RectTransformUtility.WorldToScreenPoint(camera,templateCorners[2]);
            return MenuRowFit.InNativeBand((a.x+b.x)/2,(a.y+b.y)/2,Math.Abs(b.x-a.x),Math.Abs(b.y-a.y),Math.Min(c.x,d.x),Math.Max(c.x,d.x),Screen.width,Screen.height);
        }
        // 不可点时变暗，玩家能看出来，不是“点了没反应”。只在状态变化时改颜色。
        public void Refresh(bool available)
        {
            if(button==null)return;
            FlushClick();var open=available && Fits();button.interactable=open;
            if(open==shownOpen)return;
            if(open)ConnectRow();else DisconnectRow();
            shownOpen=open;var effect=button.GetComponent<JournalButtonFx>();
            effect.IdleColor=open?idleColor:new Color(idleColor.r,idleColor.g,idleColor.b,idleColor.a*.45f);effect.SetCurrent(false);
        }
        // 标题和系统菜单的文字框、基线与墨迹轴心不同。按原按钮局部坐标定位，避免把菜单缩放算两次。
        private static void AlignGraphic(RectTransform row,RectTransform original,RectTransform target)
        {
            if(!original.IsChildOf(row) || original.rect.width<=0 || original.rect.height<=0)return;
            var pivot=(Vector2)row.InverseTransformPoint(original.position)-row.rect.center;
            target.anchorMin=target.anchorMax=new Vector2(.5f,.5f);
            target.pivot=original.pivot;
            target.sizeDelta=original.rect.size;
            target.anchoredPosition=pivot;
        }
    }
    internal sealed class MenuEntryClickProbe:MonoBehaviour,UnityEngine.EventSystems.IPointerClickHandler
    {
        internal Action Clicked;
        public void OnPointerClick(UnityEngine.EventSystems.PointerEventData data)=>Clicked?.Invoke();
    }
    internal sealed class MenuEntryLifetime:MonoBehaviour
    {
        internal Action Hidden;
        private void OnDisable()=>Hidden?.Invoke();
        private void OnDestroy()=>Hidden?.Invoke();
    }
}
