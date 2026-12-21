using System;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
namespace MortalStoryMap.NativeJournal
{
    // 只用于册内按钮。鼠标滚走后，Unity 的焦点可能仍在卷外；下一次按键先找回
    // 同一卷中最近的完整题签，不能借那次确认翻页、选路或开档。
    internal sealed class JournalButton:Button
    {
        private static float Outside(RectTransform item,ScrollRect scroll)
        {
            var view=scroll.viewport;
            var rect=item.rect;
            bool horizontal=scroll.horizontal && !scroll.vertical;
            if(!horizontal && rect.height>view.rect.height && item.Find("Caption") is RectTransform caption)
            {
                item=caption;
                rect=caption.rect;
            }
            var a=view.InverseTransformPoint(item.TransformPoint(rect.min));
            var b=view.InverseTransformPoint(item.TransformPoint(rect.max));
            float low=horizontal?a.x-view.rect.xMin:view.rect.yMax-b.y;
            float high=horizontal?b.x-view.rect.xMax:view.rect.yMin-a.y;
            if(low<-.5f)return low;
            if(high>.5f)return high;
            return 0;
        }

        internal static bool FocusVisible(ScrollRect scroll,bool fromEnd)
        {
            if(scroll==null || scroll.content==null || scroll.viewport==null || EventSystem.current==null)return false;
            Button best=null;
            float distance=float.PositiveInfinity;
            foreach(var item in scroll.content.GetComponentsInChildren<Button>())
            {
                if(!item.isActiveAndEnabled || !item.IsInteractable() || item.GetComponentInParent<ScrollRect>()!=scroll)continue;
                var box=(RectTransform)item.transform;
                if(Outside(box,scroll)!=0 || item.GetComponent<CanvasGroup>()?.alpha==0)continue;
                var point=scroll.viewport.InverseTransformPoint(box.TransformPoint(box.rect.center));
                float score=scroll.horizontal && !scroll.vertical?point.x:-point.y;
                if(fromEnd)score=-score;
                if(score>=distance)continue;
                best=item;distance=score;
            }
            if(best==null)return false;
            scroll.StopMovement();
            EventSystem.current.SetSelectedGameObject(best.gameObject);
            return EventSystem.current.currentSelectedGameObject==best.gameObject;
        }

        private bool Recover(BaseEventData data)
        {
            if(!isActiveAndEnabled || !IsInteractable() || EventSystem.current?.currentSelectedGameObject!=gameObject)return false;
            var scroll=GetComponentInParent<ScrollRect>();
            if(scroll==null || scroll.content==null || scroll.viewport==null || !transform.IsChildOf(scroll.content))return false;
            float edge=Outside((RectTransform)transform,scroll);
            if(edge==0)return false;
            if(!FocusVisible(scroll,edge>0))
            {
                // 当前位置只有长文时，按现有卷入规则找回原项。
                scroll.StopMovement();
                ExecuteEvents.Execute(gameObject,new BaseEventData(EventSystem.current),ExecuteEvents.selectHandler);
            }
            data.Use();
            return true;
        }
        // Unity 会跨画布寻找邻项。原版标题按钮可能比右侧卡片更近，但它不属于当前册页。
        // 保留显式导航和原本能到达的邻项，仅在选中册外对象时重算。
        private Selectable InBook(Selectable target,Vector2 direction)
        {
            if(target==null || navigation.mode!=Navigation.Mode.Automatic)return target;
            var canvas=GetComponentInParent<Canvas>();
            if(canvas==null || canvas.name!="Xunji_BeaconPage" || target.transform.IsChildOf(canvas.transform))return target;
            var rect=(RectTransform)transform;
            var origin=rect.rect.center+Vector2.Scale(rect.rect.size*.5f,direction);
            Selectable best=null;
            float score=0;
            foreach(var item in canvas.GetComponentsInChildren<Selectable>())
            {
                if(item==this || !item.isActiveAndEnabled || !item.IsInteractable() || item.navigation.mode==Navigation.Mode.None)continue;
                var other=(RectTransform)item.transform;
                Vector2 offset=(Vector2)rect.InverseTransformPoint(other.TransformPoint(other.rect.center))-origin;
                var dot=Vector2.Dot(direction,offset);
                if(dot<=0 || dot<=score*offset.sqrMagnitude)continue;
                score=dot/offset.sqrMagnitude;
                best=item;
            }
            return best;
        }
        public override Selectable FindSelectableOnRight()=>InBook(base.FindSelectableOnRight(),Vector2.right);
        public override Selectable FindSelectableOnLeft()=>InBook(base.FindSelectableOnLeft(),Vector2.left);
        public override Selectable FindSelectableOnUp()=>InBook(base.FindSelectableOnUp(),Vector2.up);
        public override Selectable FindSelectableOnDown()=>InBook(base.FindSelectableOnDown(),Vector2.down);
        public override void OnSubmit(BaseEventData data){if(!Recover(data))base.OnSubmit(data);}
        public override void OnMove(AxisEventData data){if(!Recover(data))base.OnMove(data);}
    }

    // 仅标记自有列表已收到的滚轮。原版窗口和其他模组的 ScrollRect 不受影响。
    internal sealed class JournalScroll:ScrollRect
    {
        internal static int WheelFrame=-1;
        public override void OnScroll(PointerEventData data)
        {
            WheelFrame=Time.frameCount;
            base.OnScroll(data);
        }
    }

    internal sealed class JournalWidgets
    {
        internal readonly JournalTypography Typography;
        private readonly Image paper,brush;
        private readonly Action hover,press;
        // 宿主可选的按钮外观（如 N3 原版菜单底板）；为空时与原样相同。
        internal Action<RectTransform,Button,Image> Decorate;
        internal Func<Button,bool> AcceptPress;
        // 原版系统菜单入口沿用游戏笔刷。正文、标题和多行选项统一由宿主指定纯色。
        internal Color? SelectionFill {get;set;}
        internal JournalWidgets(JournalTypography typography,Image paperTemplate,Image brushTemplate,Action hoverSound,Action pressSound)
        {
            if(paperTemplate==null || paperTemplate.sprite==null || brushTemplate==null || brushTemplate.sprite==null)throw new ArgumentException("原版纸面/墨迹模板不可用");
            Typography=typography;paper=paperTemplate;brush=brushTemplate;hover=hoverSound;press=pressSound;
        }
        internal static RectTransform Box(Transform parent,string name,JournalBox box)=>ConfigureBox(AllocateBox(name),parent,box);
        // 分开是为了让所有者能在配置前接管：配置中途抛错时已分配的对象不能没人管。
        internal static GameObject AllocateBox(string name)=>new GameObject(name,typeof(RectTransform));
        internal static RectTransform ConfigureBox(GameObject root,Transform parent,JournalBox box)
        {
            root.layer=parent.gameObject.layer;root.transform.SetParent(parent,false);
            var rect=root.GetComponent<RectTransform>();rect.anchorMin=rect.anchorMax=rect.pivot=new Vector2(0,1);
            rect.anchoredPosition=new Vector2(box.X,-box.Y);rect.sizeDelta=new Vector2(box.Width,box.Height);return rect;
        }
        internal static void Stretch(RectTransform rect,float inset=0)
        {rect.anchorMin=Vector2.zero;rect.anchorMax=Vector2.one;rect.offsetMin=new Vector2(inset,inset);rect.offsetMax=new Vector2(-inset,-inset);}
        internal void Paper(RectTransform root)
        {
            var image=root.gameObject.AddComponent<Image>();image.sprite=paper.sprite;image.material=paper.material;
            image.type=paper.type;image.color=Color.white;image.raycastTarget=true;
        }
        internal Graphic Label(Transform parent,string name,JournalBox box,string text,int size,bool heading=false)
        {return Typography.Add(Box(parent,name,box).gameObject,text,size,heading);}
        internal Button Button(Transform parent,string name,JournalBox box,string caption,Action click)
        {
            var rect=Box(parent,name,box);var hit=rect.gameObject.AddComponent<Image>();hit.color=Color.clear;
            var button=rect.gameObject.AddComponent<JournalButton>();button.targetGraphic=hit;button.transition=Selectable.Transition.None;
            var stroke=Box(rect,"Ink",new JournalBox(0,0,box.Width,box.Height)).gameObject.AddComponent<Image>();
            if(SelectionFill.HasValue)stroke.color=SelectionFill.Value;
            else{stroke.sprite=brush.sprite;stroke.material=brush.material;stroke.type=brush.type;stroke.color=Color.white;}
            stroke.raycastTarget=false;stroke.gameObject.SetActive(false);
            var label=Label(rect,"Caption",new JournalBox(16,6,box.Width-30,box.Height-8),caption,26,true);
            var effect=rect.gameObject.AddComponent<JournalButtonFx>();effect.Button=button;effect.Brush=stroke;effect.Label=label;effect.Hover=hover;
            button.onClick.AddListener(()=>{if(AcceptPress!=null && !AcceptPress(button))return;press?.Invoke();click();});Decorate?.Invoke(rect,button,hit);return button;
        }
        internal RectTransform Scroll(Transform parent,string name,JournalBox box,float contentHeight)
        {
            var root=Box(parent,name,box);var scroll=root.gameObject.AddComponent<JournalScroll>();scroll.horizontal=false;scroll.vertical=true;
            scroll.movementType=ScrollRect.MovementType.Clamped;scroll.scrollSensitivity=36;
            var viewport=Box(root,"Viewport",new JournalBox(0,0,box.Width,box.Height));viewport.gameObject.AddComponent<RectMask2D>();
            var hit=viewport.gameObject.AddComponent<Image>();hit.color=Color.clear;
            var content=Box(viewport,"Content",new JournalBox(0,0,box.Width-24,Math.Max(box.Height,contentHeight)));
            scroll.viewport=viewport;scroll.content=content;return content;
        }
        internal void Paragraph(RectTransform content,ref float y,string name,string value,int size,bool heading=false)
        {
            var label=Label(content,name,new JournalBox(0,y,content.rect.width,60),value,size,heading);
            var height=Math.Max(size*1.5f,JournalTypography.PreferredHeight(label,content.rect.width)+14);
            label.rectTransform.sizeDelta=new Vector2(content.rect.width,height);y+=height+16;
        }
    }
}
