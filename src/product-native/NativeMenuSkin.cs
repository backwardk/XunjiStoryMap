using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Xunji.Product;
namespace Xunji.ProductNative
{
    // N3 方案A：从游戏已加载的对象里按名称取原版菜单精灵，并按 MenuSkinSpec 核对尺寸与九宫；不读文件、不新建纹理、不改原精灵。
    // 某一项取不到、核对不符、或有多张来自不同贴图的同名合格精灵（MenuSkinSpec.Choose 判为不确定），这一项为 null，调用方退回纯色（CL-001）。
    public sealed class NativeMenuSkin
    {
        private readonly Dictionary<string,Sprite> sprites=new Dictionary<string,Sprite>(StringComparer.Ordinal);
        public IReadOnlyList<string> Missing {get;}
        public IReadOnlyList<string> Ambiguous {get;}
        // 只缓存清单名称。每次开卷重新取当前场景的精灵，合卷后不保留任何贴图。
        private static readonly HashSet<string> Names=new HashSet<string>(MenuSkinSpec.Sprites.Select(s=>s.Name),StringComparer.Ordinal);
        internal Sprite Paper {get;}
        private NativeMenuSkin(Sprite[] loaded)
        {
            var missing=new List<string>();var ambiguous=new List<string>();
            var all=new List<Sprite>(Names.Count);
            var candidates=new List<(string,float,float,float,float,float,float,int)>(Names.Count);
            Sprite paper=null;
            bool mixedPaper=false;
            foreach(var s in loaded)
            {
                if(s==null)continue;
                var name=s.name;
                if(name=="pic_paper_002")
                {
                    var size=s.rect;
                    if(size.width!=240 || size.height!=300 || s.texture==null)continue;
                    if(paper==null)paper=s;
                    else if(paper.texture!=s.texture)mixedPaper=true;
                    continue;
                }
                if(!Names.Contains(name))continue;
                var rect=s.rect;
                var border=s.border;
                var texture=s.texture;
                all.Add(s);
                candidates.Add((name,rect.width,rect.height,border.x,border.y,border.z,border.w,texture!=null?texture.GetInstanceID():0));
            }
            Paper=mixedPaper?null:paper;
            foreach(var spec in MenuSkinSpec.Sprites)
            {
                switch(MenuSkinSpec.Choose(spec,candidates,out var index))
                {
                    case MenuSkinSpec.Pick.Found:sprites[spec.Name]=all[index];break;
                    case MenuSkinSpec.Pick.Ambiguous:missing.Add(spec.Name);ambiguous.Add(spec.Name);break;
                    default:missing.Add(spec.Name);break;
                }
            }
            Missing=missing.AsReadOnly();Ambiguous=ambiguous.AsReadOnly();
        }
        public static NativeMenuSkin Find()
        {
            try{return new NativeMenuSkin(Resources.FindObjectsOfTypeAll<Sprite>());}
            catch{return new NativeMenuSkin(Array.Empty<Sprite>());}
        }
        public Sprite this[string name]=>sprites.TryGetValue(name,out var value)?value:null;
        public bool Complete=>Missing.Count==0;
        // 选中墨迹：宿主从原版按钮的悬停图现取，这里按清单核对它就是 button_selection_menu。
        public static bool IsSelection(Sprite sprite)
        {var spec=MenuSkinSpec.Find(MenuSkinSpec.Selection);return sprite!=null && spec.Matches(sprite.name,sprite.rect.width,sprite.rect.height,sprite.border.x,sprite.border.y,sprite.border.z,sprite.border.w);}
    }
}
