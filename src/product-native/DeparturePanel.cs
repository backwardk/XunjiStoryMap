using System;
using System.Linq;
using MortalStoryMap.NativeJournal;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using Xunji.Product;

namespace Xunji.ProductNative
{
    // 同一分支可能借另一段原版前奏进场。核对页和确认窗共用同一对题名。
    internal static class DeparturePanel
    {
        internal static string Target(BeaconBrowserModel page)
        {
            var branch=page.SelectedBranch;
            if(branch==null || page.SelectedBranchContext?.BranchId!=branch.Id)return null;
            var actor=page.Catalog.Romance.Characters.Single(c=>c.Id==branch.CharacterId);
            return actor.Name+" · "+branch.Title;
        }

        internal static string Start(string target,string title)
        {
            if(target==null || target==title || target.EndsWith(" · "+title,StringComparison.Ordinal))return null;
            return "从「"+title+"」起";
        }

        private static readonly Color Red=new Color(.63f,.15f,.10f,1);
        private static readonly Color Edge=new Color(.37f,.23f,.12f,.47f);
        private static Image Strip(RectTransform parent,string name,float x,float y,float width,float height,Color color)
        {
            var rect=JournalWidgets.Box(parent,name,new JournalBox(x,y,width,height));
            var image=rect.gameObject.AddComponent<Image>();
            image.raycastTarget=false;image.color=color;
            return image;
        }

        internal static void Review(JournalWidgets widgets,RectTransform content,ref float y,string target,
            string title,string note,bool ink)
        {
            float w=content.rect.width;
            var heading=widgets.Label(content,"ExecutionTitle",new JournalBox(20,y,w-20,60),target,39,true);
            float h=Math.Max(60,JournalTypography.PreferredHeight(heading,w-20)+8);
            heading.rectTransform.sizeDelta=new Vector2(w-20,h);
            if(ink)Strip(content,"TargetSeal",0,y+8,6,42,Red);
            y+=h+6;
            var origin=Start(target,title);
            if(origin!=null)
            {
                var from=widgets.Label(content,"BranchStart",new JournalBox(0,y,w,48),origin,29,true);
                if(ink)from.color=Red;
                h=Math.Max(48,JournalTypography.PreferredHeight(from,w)+6);
                from.rectTransform.sizeDelta=new Vector2(w,h);
                y+=h+6;
            }
            if(!string.IsNullOrEmpty(note))widgets.Paragraph(content,ref y,"BranchLanding",note,26);
        }

        // 字高取自游戏当前的字库。纸面随正文伸缩，确认和取消留在卷外。
        internal static float Layout(JournalWidgets widgets,RectTransform box,Image backing,float screenHeight,
            float width,string title,string target,string premise,string warning,bool ink)
        {
            const float margin=60;
            float span=width-2*margin;
            float y=38;
            float Line(string key,string value,int size,float inset=0,bool heading=false)
            {
                float w=span-inset*2;
                var label=widgets.Label(box,key,new JournalBox(margin+inset,y,w,48),value,size,heading);
                float h=Mathf.Ceil(Math.Max(size*1.45f,JournalTypography.PreferredHeight(label,w)+6));
                label.rectTransform.sizeDelta=new Vector2(w,h);
                y+=h;
                return h;
            }
            if(ink)Strip(box,"TitleSeal",margin-20,y+8,7,44,Red);
            Line("PopupTitle",target??"前往「"+title+"」？",40,heading:true);
            var origin=Start(target,title);
            if(origin!=null)
            {
                Line("PopupStart",origin,28,heading:true);
                if(ink)box.Find("PopupStart").GetComponent<Graphic>().color=Red;
            }
            y+=14;
            if(!string.IsNullOrEmpty(premise))
            {
                float top=y;
                y+=12;
                float actual=Line("PopupPremise",premise,28,22);
                float maxHeight=Math.Max(88,screenHeight-top-332);
                if(actual>maxHeight)
                {
                    var body=widgets.Scroll(box,"PremiseBody",new JournalBox(margin,top+12,span,maxHeight),actual);
                    var text=(RectTransform)box.Find("PopupPremise");
                    text.SetParent(body,false);
                    text.anchoredPosition=new Vector2(22,0);
                    if(ink)body.gameObject.AddComponent<NativeBeaconPage.BookScroll>().Bind(body,maxHeight);
                    y-=actual-maxHeight;
                }
                y+=12;
                if(ink)
                {
                    var wash=Strip(box,"PremisePaper",margin,top,span,y-top,new Color(.42f,.29f,.13f,.086f));
                    wash.transform.SetAsFirstSibling();
                    Strip(box,"PremiseEdge",margin,top,3,y-top,Edge);
                }
                y+=18;
            }
            else
            {
                if(ink)Strip(box,"Rule",margin,y,span,2,Edge);
                y+=18;
            }
            Line("PopupWarning",warning,26);
            float buttons=y+22;
            float height=buttons+72+44;
            foreach(var rect in new[]{box,backing.rectTransform})
            {
                rect.sizeDelta=new Vector2(width,height);
                rect.anchoredPosition=new Vector2(rect.anchoredPosition.x,-(screenHeight-height)/2);
            }
            if(ink)
            {
                Strip(box,"RimTop",16,16,width-32,2,Edge);
                Strip(box,"RimBottom",16,height-18,width-32,2,Edge);
                Strip(box,"RimLeft",16,18,2,height-36,Edge);
                Strip(box,"RimRight",width-18,18,2,height-36,Edge);
            }
            return buttons;
        }

        internal static void Align(RectTransform rect)
        {
            var label=rect.Find("Caption")?.GetComponent<Text>();
            if(label==null)return;
            JournalWidgets.Stretch(label.rectTransform,2);
            label.alignment=TextAnchor.MiddleCenter;
            label.fontSize=rect.name.StartsWith("Popup",StringComparison.Ordinal)?31:28;
            if(rect.name!="PopupConfirm" && rect.name!="PopupCancel")return;
            var fx=rect.GetComponent<JournalButtonFx>();
            var w=rect.rect.width;
            var h=rect.rect.height;
            if(rect.name=="PopupConfirm")
            {
                Strip(rect,"Seal",2,3,w-4,h-6,Red).transform.SetSiblingIndex(1);
                fx.IdleColor=fx.ActiveColor=label.color=new Color(1,.97f,.88f,1);
            }
            // 薄边响应悬停。签外的墨线只跟随实际焦点，鼠标经过另一项不会让两项都像已选中。
            fx.IndexMark=Strip(rect,"Hover",2,h-7,w-4,4,Edge).gameObject;
            fx.SetCurrent(false);
            var focus=rect.gameObject.AddComponent<DepartureFocus>();
            focus.Mark=Strip(rect,"Focus",2,h+3,w-4,6,new Color(.19f,.13f,.09f,1)).gameObject;
            focus.Mark.SetActive(false);
        }
    }

    internal sealed class DepartureFocus:MonoBehaviour,ISelectHandler,IDeselectHandler
    {
        internal GameObject Mark;
        public void OnSelect(BaseEventData data){if(Mark!=null)Mark.SetActive(true);}
        public void OnDeselect(BaseEventData data){if(Mark!=null)Mark.SetActive(false);}
    }
}
