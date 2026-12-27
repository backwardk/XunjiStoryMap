using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Xunji.StoryMap
{
    internal static class AssistCaption
    {
        internal static string Choice(bool enabled)=>enabled?"减伤·开":"减伤·关";
        internal static string Binding(bool keyboard,bool pad)=>keyboard?(pad?"F8 / L3":"F8"):(pad?"L3":"点击切换");
    }

    // 战前选项跟随原版面板所在的画布。只接收本控件上的点击，不加入游戏原有招式导航。
    internal sealed class AssistBadge:MonoBehaviour,IPointerEnterHandler,IPointerExitHandler,IPointerClickHandler
    {
        internal RectTransform Box {get;private set;}
        private Text title,hint;
        private Image panel,mark;
        private Action<AssistBadge> click;
        private bool on,hover;

        internal static AssistBadge Create(Canvas canvas,Font font,bool team,bool civilWar,Action<AssistBadge> pressed)
        {
            var parent=canvas.transform as RectTransform;
            var layer=canvas.gameObject.layer;
            var obj=new GameObject("Xunji_Assist",typeof(RectTransform));
            obj.SetActive(false);
            try
            {
                obj.layer=layer;
                var r=(RectTransform)obj.transform;
                r.SetParent(parent,false);
                // 唐门内战中赵活的血条会伸到出征键上方。把本场选项留在双方队列上方的空地。
                // 其他战场仍沿用各自的位置。
                r.pivot=new Vector2(team ? .5f : 0,1);
                r.anchorMin=r.anchorMax=!team?new Vector2(.017f,.78f):
                    civilWar?new Vector2(.5f,.90f):new Vector2(.608f,.674f);
                // 匹配战斗画布的参考宽度。宽屏保持原字号，最小窗口保留可点击高度。
                float unit=Mathf.Min(parent.rect.width/1920f,parent.rect.height/1080f);
                if(unit<=0)throw new InvalidOperationException("战斗画布尚无尺寸");
                r.sizeDelta=new Vector2(292,64);
                r.localScale=new Vector3(unit,unit,1);
                var badge=obj.AddComponent<AssistBadge>();
                badge.Box=r;
                badge.click=pressed;
                badge.panel=obj.AddComponent<Image>();
                badge.panel.raycastTarget=true;

                RectTransform Part(string name,float left,float width)
                {
                    var part=new GameObject(name,typeof(RectTransform));
                    part.layer=layer;
                    var rect=(RectTransform)part.transform;
                    rect.SetParent(r,false);
                    rect.pivot=new Vector2(0,.5f);
                    rect.anchorMin=rect.anchorMax=rect.pivot;
                    rect.anchoredPosition=new Vector2(left,0);
                    rect.sizeDelta=new Vector2(width,64);
                    return rect;
                }
                Text Label(string name,float left,float width,int size)
                {
                    var text=Part(name,left,width).gameObject.AddComponent<Text>();
                    text.font=font;
                    text.fontSize=size;
                    text.alignment=TextAnchor.MiddleCenter;
                    text.raycastTarget=false;
                    text.supportRichText=false;
                    text.horizontalOverflow=HorizontalWrapMode.Overflow;
                    return text;
                }
                badge.mark=Part("Seal",0,7).gameObject.AddComponent<Image>();
                badge.mark.raycastTarget=false;
                badge.title=Label("Choice",14,147,30);
                badge.title.color=new Color(.98f,.94f,.84f,1);
                badge.hint=Label("Binding",164,115,23);
                badge.hint.color=new Color(.92f,.84f,.65f,1);
                return badge;
            }
            catch { Destroy(obj);throw; }
        }

        internal void Show(bool active,string binding)
        {
            if(hint.text!=binding)hint.text=binding;
            if(on==active && gameObject.activeSelf && title.text.Length!=0)return;
            on=active;
            title.text=AssistCaption.Choice(on);
            Paint();
            gameObject.SetActive(true);
        }

        private void Paint()
        {
            panel.color=on?new Color(.45f,.13f,.09f,.95f):new Color(.16f,.14f,.12f,.91f);
            mark.color=hover?Color.white:on?new Color(.99f,.82f,.51f,1):new Color(.61f,.47f,.31f,1);
        }

        public void OnPointerEnter(PointerEventData data){hover=true;Paint();}
        public void OnPointerExit(PointerEventData data){hover=false;Paint();}
        public void OnPointerClick(PointerEventData data)
        {
            if(data.button!=PointerEventData.InputButton.Left || !isActiveAndEnabled)return;
            click?.Invoke(this);
        }

        private void OnDisable(){hover=false;}
        internal void Release()
        {
            click=null;
            gameObject.SetActive(false);
            Destroy(gameObject);
        }
    }
}
