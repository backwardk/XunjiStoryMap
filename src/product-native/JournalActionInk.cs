using System;
using MortalStoryMap.NativeJournal;
using UnityEngine;
using UnityEngine.UI;

namespace Xunji.ProductNative
{
    // 一张网格画一枚签。放在原有选中笔触背后，跟随长标题换行和滚动裁切。
    internal sealed class JournalActionInk:MaskableGraphic
    {
        private bool primary,row,accent,light,selected,over;
        private bool FocusInk(bool focus,bool hover)
        {
            if(this==null)return false;
            if(selected!=focus || over!=hover)
            {
                selected=focus;
                over=hover;
                SetVerticesDirty();
            }
            // 长行的原版墨刷拉宽后两端露白，改在纸上点朱。短签只有实际焦点反白。
            return light && selected && rectTransform.rect.width<=400;
        }
        private Sprite stock,original;
        private Image.Type originalType;
        // 只在短笺上区分主操作与翻阅。焦点仍由原版笔触单独绘制。
        internal static void Leaf(Button button,bool main=false,bool secondary=false)
        {
            var paper=button.transform.Find("ActionInk")?.GetComponent<JournalActionInk>();
            if(paper==null)return;
            paper.accent=main;
            paper.light=secondary;
            paper.selected=paper.over=false;
            paper.SetVerticesDirty();
            var fx=button.GetComponent<JournalButtonFx>();
            // 次按钮以墨色笔触表示焦点，不与朱色主动作重叠。
            if(fx.Brush!=null)
            {
                bool ink=(main || secondary) && paper.stock!=null;
                fx.Brush.sprite=ink?paper.stock:paper.original;
                fx.Brush.type=ink?Image.Type.Simple:paper.originalType;
                fx.Brush.color=Color.white;
            }
            fx.IdleColor=main?new Color(1,.96f,.84f):new Color(.17f,.14f,.11f);
            fx.FocusInk=null;
            if(main || secondary)fx.FocusInk=paper.FocusInk;
            fx.SetCurrent(false);
        }
        internal static void Attach(Button button,Sprite stock=null)
        {
            string key=button.name;
            if(key=="ExecuteUnavailable" || key.StartsWith("Node_",StringComparison.Ordinal))return;
            var rect=JournalWidgets.Box(button.transform,"ActionInk",new JournalBox(0,0,0,0));
            JournalWidgets.Stretch(rect);
            rect.SetAsFirstSibling();
            var paper=rect.gameObject.AddComponent<JournalActionInk>();
            var brush=button.GetComponent<JournalButtonFx>()?.Brush;
            paper.stock=stock;
            if(brush!=null){paper.original=brush.sprite;paper.originalType=brush.type;}
            paper.raycastTarget=false;
            paper.primary=key is "CurrentEntry" or "NewEntry" or "PopupConfirm" or "ConfirmExecution"
                or "ChapterLoad" or "ChapterRoutes" or "PersonStart" or "ShelfStart" or "Review" or "DetailRoute" or "StartNewRole" or "AdjustRomance" or "CampusReturn"
                || key.StartsWith("PeriodStart_",StringComparison.Ordinal);
            paper.row=key is "Event" or "Route" or "Detail" or "Character" or "Observation" or "Group" or "SearchDetail"
                || key.StartsWith("ShelfItem_",StringComparison.Ordinal)
                || key.StartsWith("PersonChapter_",StringComparison.Ordinal)
                || key.StartsWith("PersonBranch_",StringComparison.Ordinal)
                || key.StartsWith("Following_",StringComparison.Ordinal);
            // 原命中图保持透明可点。禁用由 Unity 管，撤去签底，不额外轮询输入。
            button.targetGraphic=paper;
            var colors=ColorBlock.defaultColorBlock;
            colors.normalColor=colors.highlightedColor=colors.selectedColor=Color.white;
            colors.disabledColor=Color.clear;
            colors.fadeDuration=0;
            button.colors=colors;
            button.transition=Selectable.Transition.ColorTint;
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            var r=rectTransform.rect;
            if(r.width<18 || r.height<18)return;
            float l=r.xMin+2,h=r.xMax-2,b=r.yMin+3,t=r.yMax-3;
            Color edge=primary?new Color(.56f,.15f,.09f,.87f):new Color(.39f,.27f,.15f,row?.31f:.62f);
            Color fill=primary?new Color(.68f,.23f,.11f,.19f):new Color(.44f,.31f,.14f,row?.075f:.115f);
            void Line(float left,float bottom,float right,float top,Color ink)
            {
                int i=mesh.currentVertCount;
                mesh.AddVert(new Vector3(left,bottom),ink,Vector2.zero);
                mesh.AddVert(new Vector3(left,top),ink,Vector2.zero);
                mesh.AddVert(new Vector3(right,top),ink,Vector2.zero);
                mesh.AddVert(new Vector3(right,bottom),ink,Vector2.zero);
                mesh.AddTriangle(i,i+1,i+2);
                mesh.AddTriangle(i,i+2,i+3);
            }
            if(accent || light)
            {
                // 墨色由中央往笔锋收，按钮命中范围不随笔画收窄。长行仍保留足够的文字净空。
                void Stroke(float x,float y,float width,float height,Color ink,float tail)
                {
                    var start=mesh.currentVertCount;
                    for(int j=0;j<=16;j++)
                    {
                        float u=j/16f,mid=1-Mathf.Abs(u*2-1);
                        float offset=Mathf.Sin(u*4.7f)*Mathf.Min(1.3f,height*.19f);
                        float tip=j==0 || j==16?tail:j==1 || j==15?(1+tail)*.5f:1;
                        float reach=height*.5f*tip;
                        var shade=ink;
                        shade.a*=Mathf.Lerp(tail,1,Mathf.Min(1,mid*3));
                        float at=x+u*width;
                        int n=start+j*2;
                        mesh.AddVert(new Vector3(at,y+offset-reach),shade,Vector2.zero);
                        mesh.AddVert(new Vector3(at+Mathf.Min(5,height*.2f),y+offset+reach),shade,Vector2.zero);
                        if(j==0)continue;
                        mesh.AddTriangle(n-2,n-1,n);
                        mesh.AddTriangle(n,n-1,n+1);
                    }
                }
                float center=(b+t)*.5f;
                if(accent)
                {
                    var cinnabar=selected?new Color(.54f,.105f,.052f):over?new Color(.72f,.21f,.105f):new Color(.63f,.17f,.095f);
                    Stroke(l+1,center,h-l-7,t-b-6,cinnabar,.58f);
                    if(selected && h-l>=236)
                    {
                        var gold=new Color(1,.87f,.58f);
                        Stroke(l+20,center-1,12,10,gold,.02f);
                        Stroke(h-34,center-1,12,10,gold,.02f);
                    }
                    Stroke(l+6,t-4,h-l-14,3,new Color(.61f,.22f,.10f,.78f),.12f);
                    Stroke(l+2,b+4,h-l-14,3,new Color(.54f,.14f,.075f,.76f),.22f);
                }
                else
                {
                    if(selected && r.width<=400)return;
                    Color ink=over || selected?new Color(.64f,.16f,.075f,.92f):new Color(.38f,.23f,.095f,.77f);
                    Stroke(l+1,center,h-l-7,t-b-9,new Color(.49f,.31f,.12f,selected?.26f:over?.21f:.145f),.08f);
                    Stroke(l+5,b+5,h-l-9,over?4:2.6f,ink,.06f);
                    if(selected)Line(l+9,b+8,l+15,t-8,ink);
                }
                return;
            }
            Line(l,b,h,t,fill);
            Line(l,b,h,b+2,edge);
            if(row)return;
            Line(l,t-2,h,t,edge);
            Line(l,b+2,l+(primary?8:2),t-2,edge);
            Line(h-2,b+2,h,t-2,edge);
        }
    }
}
