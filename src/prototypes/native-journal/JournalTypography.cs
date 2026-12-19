using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
namespace MortalStoryMap.NativeJournal
{
    // 只引用原版字体/共享材质，不从系统字体补出另一套风格。
    public sealed class JournalTypography
    {
        // 文字颜色（UI-001：宿主在暗底上可改为浅色；默认与原来相同）。
        internal Color Ink=new Color(.17f,.14f,.11f,1);
        public const string UnifiedFontName=MortalStoryMap.NativeMapFont.BodyName;
        public static int ValidateUnifiedTexts(GameObject root)
        {
            var texts=root.GetComponentsInChildren<Text>(true);int characters=0;
            if(texts.Length==0 || root.GetComponentsInChildren<TMP_Text>(true).Length!=0)throw new InvalidOperationException("统一字体控件类型不符");
            foreach(var text in texts)
            {
                if(text.font==null || text.font.name!=UnifiedFontName || text.fontStyle!=FontStyle.Normal)throw new InvalidOperationException("册页字体出现混用");
                MortalStoryMap.NativeMapFont.Require(text.font,text.text,text.fontSize,text.fontStyle);characters+=(text.text??"").Length;
            }
            return characters;
        }
        private readonly Graphic title,body;
        private readonly Font unified;
        public JournalTypography(Font font)
        {unified=font??throw new ArgumentNullException(nameof(font));}
        public JournalTypography(Graphic titleTemplate,Graphic bodyTemplate)
        {
            if(!Valid(titleTemplate) || !Valid(bodyTemplate))throw new ArgumentException("原版标题/正文模板不可用");
            title=titleTemplate;body=bodyTemplate;
        }
        private static bool Valid(Graphic source)=>source is Text t && t.font!=null || source is TMP_Text p && p.font!=null;
        internal Graphic Add(GameObject root,string value,int size,bool heading=false)
        {
            var source=heading?title:body;
            Graphic result;
            if(unified!=null || source is Text)
            {
                var native=source as Text;var font=unified??native.font;
                MortalStoryMap.NativeMapFont.Require(font,value,size);
                var text=root.AddComponent<Text>();text.font=font;text.fontStyle=FontStyle.Normal;
                text.fontSize=size;text.lineSpacing=native?.lineSpacing??1;text.alignment=TextAnchor.UpperLeft;
                text.horizontalOverflow=HorizontalWrapMode.Wrap;text.verticalOverflow=VerticalWrapMode.Overflow;
                text.supportRichText=false;text.text=value;text.raycastTarget=false;result=text;
            }
            else
            {
                var nativeTmp=(TMP_Text)source;var text=root.AddComponent<TextMeshProUGUI>();
                RequireTmp(nativeTmp,value);
                text.font=nativeTmp.font;text.fontSharedMaterial=nativeTmp.fontSharedMaterial;text.fontSize=size;
                text.fontStyle=FontStyles.Normal;text.alignment=TextAlignmentOptions.TopLeft;
                text.enableWordWrapping=true;text.richText=false;text.text=value;text.raycastTarget=false;result=text;
            }
            result.color=Ink;return result;
        }
        internal static void Set(Graphic target,string value)
        {if(target is Text t){MortalStoryMap.NativeMapFont.Require(t.font,value,t.fontSize,t.fontStyle);t.text=value;}else if(target is TMP_Text p){RequireTmp(p,value);p.text=value;}}
        private static void RequireTmp(TMP_Text source,string value)
        {foreach(var c in value??"")if(!char.IsWhiteSpace(c) && !source.font.HasCharacter(c,false,true))throw new InvalidOperationException("原版TMP字库缺字："+c);}
        internal static string Get(Graphic target)=>target is Text t?t.text:target is TMP_Text p?p.text:"";
        internal static float PreferredHeight(Graphic target,float width)
        {
            if(target is Text t)return t.cachedTextGeneratorForLayout.GetPreferredHeight(t.text,t.GetGenerationSettings(new Vector2(width,0)))/t.pixelsPerUnit;
            if(target is TMP_Text p)return p.GetPreferredValues(p.text,width,float.PositiveInfinity).y;
            return 0;
        }
    }
}
