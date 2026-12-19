using System;
using System.Linq;
using UnityEngine;
namespace MortalStoryMap
{
    // 该原版全局字库在标题与Free均可用；不按场景、字符串或操作系统改换字体。
    internal static class NativeMapFont
    {
        internal const string BodyName="SourceHanSerifTC-Bold";
        internal static Font Resolve()
        {
            var font=Resources.FindObjectsOfTypeAll<Font>().FirstOrDefault(f=>f.name==BodyName);
            if(font==null)throw new InvalidOperationException("原版完整中文字库尚未加载："+BodyName);
            return font;
        }
        internal static string Missing(Font font,string value,int size,FontStyle style=FontStyle.Normal)
        {
            var characters=new string((value??"").Where(c=>!char.IsWhiteSpace(c)).Distinct().ToArray());
            if(font==null)return characters;
            // 重绘目录时旧标签仍在注销。这里只问字库是否收字，排版时由 Unity 按字号生成图集。
            // 主动申请图集会同步触发 FontUpdateTracker，导致它遍历的标签集合在回调中变化。
            bool dynamicFont=font.dynamic;
            return new string(characters.Where(c=>dynamicFont?!font.HasCharacter(c):
                !font.GetCharacterInfo(c,out _,0,style)).ToArray());
        }
        internal static void Require(Font font,string value,int size,FontStyle style=FontStyle.Normal)
        {
            if(font==null)throw new InvalidOperationException("原版中文字库未加载："+BodyName);
            var missing=Missing(font,value,size,style);
            if(missing.Length>0)throw new InvalidOperationException("原版字库缺字（"+font.name+"）："+missing);
        }
    }
}
