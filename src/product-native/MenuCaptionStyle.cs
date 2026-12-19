using System;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
namespace Xunji.ProductNative
{
    // STAGE2 入口文字（2026-11-16，未上机）：入口文字照抄原菜单行的文字样式。
    // 上次没取到颜色的原因：旧代码只找 uGUI Text（GetComponentInChildren<Text>），原菜单行如果是 TextMeshPro 就取不到，入口退回白色。
    // 现在 Text 和 TextMeshPro 都认：颜色（含顶点渐变）、字号、描边/投影（组件或 TMP 材质参数）都照抄；字体只有 Text 能直接沿用。
    internal static class MenuCaptionStyle
    {
        internal static Graphic Find(Button source)
        {
            bool IsCaption(Graphic g)=>g is Text || g is TMP_Text;
            return source.GetComponentsInChildren<Graphic>(false).FirstOrDefault(IsCaption)??source.GetComponentsInChildren<Graphic>(true).FirstOrDefault(IsCaption);
        }
        // 返回诊断说明，宿主写进日志；取不到原文字时 idle 为 null，调用方保留旧行为。
        internal static string Copy(Button source,Text own,out Color? idle)
        {
            idle=null;
            if(own==null)return "入口没有文字组件";
            var native=Find(source);
            if(native==null)return "原菜单行没有可识别的文字组件（不是 Text 也不是 TextMeshPro）";
            var color=native.color;string kind,extra="";
            if(native is Text text)
            {
                kind="Text";
                own.fontSize=Math.Max(20,Math.Min(60,text.fontSize));own.alignment=text.alignment;
                if(text.font!=null){own.font=text.font;extra+=" font="+text.font.name;}
                own.fontStyle=text.fontStyle;
                own.alignByGeometry=text.alignByGeometry;
                own.lineSpacing=text.lineSpacing;
            }
            else
            {
                var tmp=(TMP_Text)native;kind="TextMeshPro";
                if(tmp.enableVertexGradient)color=tmp.colorGradient.topLeft*color;
                own.fontSize=Math.Max(20,Math.Min(60,Mathf.RoundToInt(tmp.fontSize)));
                own.alignment=Anchor(tmp.alignment);
                extra+=" tmpFont="+(tmp.font!=null?tmp.font.name:"无");
                var material=tmp.fontSharedMaterial;
                if(material!=null)
                {
                    // TMP 描边和投影在材质上：_OutlineWidth 0~1（相对字形），_UnderlayColor/偏移
                    float width=material.HasProperty("_OutlineWidth")?material.GetFloat("_OutlineWidth"):0;
                    if(width>0.01f && material.HasProperty("_OutlineColor"))
                    {
                        var outline=own.gameObject.AddComponent<Outline>();outline.effectColor=material.GetColor("_OutlineColor");
                        float d=Mathf.Clamp(width*own.fontSize*.5f,1,3);outline.effectDistance=new Vector2(d,-d);extra+=" outline="+width.ToString("0.00")+"→"+d.ToString("0.0")+"px";
                    }
                    if(material.IsKeywordEnabled("UNDERLAY_ON") && material.HasProperty("_UnderlayColor"))
                    {
                        var shadow=own.gameObject.AddComponent<Shadow>();shadow.effectColor=material.GetColor("_UnderlayColor");
                        float x=material.HasProperty("_UnderlayOffsetX")?material.GetFloat("_UnderlayOffsetX"):0,y=material.HasProperty("_UnderlayOffsetY")?material.GetFloat("_UnderlayOffsetY"):0;
                        shadow.effectDistance=new Vector2(Mathf.Clamp(x*own.fontSize*.5f,-4,4),Mathf.Clamp(y*own.fontSize*.5f,-4,4));extra+=" underlay";
                    }
                }
            }
            // 原文字自身挂的描边/投影组件（Outline 继承 Shadow）照样加一份
            foreach(var effect in native.GetComponents<Shadow>())
            {
                var copy=(Shadow)own.gameObject.AddComponent(effect.GetType());
                copy.effectColor=effect.effectColor;copy.effectDistance=effect.effectDistance;copy.useGraphicAlpha=effect.useGraphicAlpha;extra+=" "+effect.GetType().Name;
            }
            // 原版闲置时文字可能因淡入动画暂时透明；透明度过低就按不透明处理，否则入口看不见。
            if(color.a<.5f)color.a=1;
            // 标题初始化时「启程」已获焦，浅色字配黑底。新入口尚未获焦，纸面上须用墨色。
            if(source.name=="StartGame")
            {
                color=new Color(.29f,.23f,.17f,1);
                own.alignment=TextAnchor.MiddleCenter;
                own.horizontalOverflow=HorizontalWrapMode.Overflow;
                own.verticalOverflow=VerticalWrapMode.Overflow;
                if(MortalStoryMap.NativeMapFont.Missing(own.font,own.text,own.fontSize,own.fontStyle).Length>0)
                {
                    own.font=MortalStoryMap.NativeMapFont.Resolve();
                    own.fontStyle=FontStyle.Normal;
                    extra+=" fallback="+own.font.name;
                }
            }
            idle=color;
            return kind+" color=#"+ColorUtility.ToHtmlStringRGBA(color)+" size="+own.fontSize+extra;
        }
        private static TextAnchor Anchor(TextAlignmentOptions a)
        {
            var s=a.ToString();
            int row=s.StartsWith("Top")?0:s.StartsWith("Bottom")?2:1;
            int col=s.EndsWith("Left")?0:s.EndsWith("Right")?2:1;
            return (TextAnchor)(row*3+col);
        }
    }
}
