using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
namespace MortalStoryMap.NativeJournal
{
    internal sealed class JournalButtonFx:MonoBehaviour,IPointerEnterHandler,IPointerExitHandler,ISelectHandler,IDeselectHandler
    {
        internal Button Button;internal Image Brush;internal Graphic Label;internal Action Hover;
        internal Color IdleColor=new Color(.17f,.14f,.11f,1);
        // 悬停/选中时的标题颜色（UI-001：可由宿主设定；默认与原来相同）。
        internal Color ActiveColor=new Color(.91f,.88f,.82f,1);
        // 日期、翻页记号随主标题一起反白。未挂副标题的原版按钮仍沿用各自配色。
        private Graphic aside,turn;
        private Color asideInk,turnInk;
        internal void SetAside(Graphic first,Graphic second=null)
        {
            aside=first;asideInk=first.color;turn=second;
            if(turn!=null)turnInk=turn.color;
            Apply();
        }
        // 短笺可分别绘制手柄焦点和鼠标悬停。其他册页仍用原有高亮。
        internal Func<bool,bool,bool> FocusInk;
        private bool hovered,focused;
        private bool current;
        internal GameObject IndexMark;
        internal void SetCurrent(bool value){current=value;Apply();}
        private void Apply()
        {
            bool active=FocusInk!=null?FocusInk(current || focused,hovered):current || hovered || focused;
            // 详录左栏只给正在看的片段铺墨。游标可先移去另一行，不抢右页的选中态。
            if(IndexMark!=null)
            {
                IndexMark.SetActive(!current && (hovered || focused));
                active=current;
            }
            if(Brush!=null)Brush.gameObject.SetActive(active);
            if(Label!=null)Label.color=active?ActiveColor:IdleColor;
            if(aside!=null)aside.color=active?ActiveColor:asideInk;
            if(turn!=null)turn.color=active?ActiveColor:turnInk;
        }
        private void Enter(ref bool state)
        {
            if(state || Button==null || !Button.IsInteractable())return;
            bool play=!hovered && !focused;
            state=true;Apply();
            if(play)Hover?.Invoke();
        }
        public void OnPointerEnter(PointerEventData e)=>Enter(ref hovered);
        public void OnPointerExit(PointerEventData e){hovered=false;Apply();}
        public void OnSelect(BaseEventData e)=>Enter(ref focused);
        public void OnDeselect(BaseEventData e){focused=false;Apply();}
        private void OnDisable(){hovered=focused=false;Apply();}
    }
}
