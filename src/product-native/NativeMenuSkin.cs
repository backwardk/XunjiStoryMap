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
        private NativeMenuSkin(IEnumerable<Sprite> loaded)
        {
            var missing=new List<string>();var ambiguous=new List<string>();var all=loaded.Where(s=>s!=null).ToArray();
            var candidates=all.Select(s=>(s.name,s.rect.width,s.rect.height,s.border.x,s.border.y,s.border.z,s.border.w,s.texture!=null?s.texture.GetInstanceID():0)).ToArray();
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
