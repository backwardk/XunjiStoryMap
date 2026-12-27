using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Mortal.Core;
using MortalStoryMap.NativeJournal;
using UnityEngine;
using UnityEngine.UI;
using Xunji.Product;
using Xunji.ProductNative;
namespace Xunji.ProductHost
{
    internal sealed class NativeTheme:IDisposable
    {
        internal Font Font;
        internal NativeMenuSkin Skin;
        internal Image Paper,Brush;
        internal Action Hover,Press;
        // 素材核对的诊断（CL-001）；为空表示全部按清单取到。
        internal string Diagnostic;
        private readonly RetryableCleanup owned=new RetryableCleanup();
        internal static Font FindFont()=>Resources.FindObjectsOfTypeAll<Font>().FirstOrDefault(f=>f.name==JournalTypography.UnifiedFontName);
        internal static Image FindBrush(Button template)
        {
            foreach(var component in template.GetComponents<MonoBehaviour>())
            {
                var image=NativeUiFields.Optional<Image>(component,"_hoverImage");if(image?.sprite!=null)return image;
                var hover=NativeUiFields.Optional<GameObject>(component,"_hover");image=hover?.GetComponentInChildren<Image>(true);if(image?.sprite!=null)return image;
            }
            throw new InvalidOperationException("原版菜单墨迹尚未就绪");
        }
        internal static Action Sound(Button template,bool press)
        {
            foreach(var component in template.GetComponents<MonoBehaviour>())
            {
                var shared=NativeUiFields.Optional<Component>(component,"_buttonSound");
                var data=NativeUiFields.Optional<SoundData>(shared,press?"_pressSoundData":"_hoverSoundData")??
                    NativeUiFields.Optional<SoundData>(component,press?"_pressSound":"_hoverSound")??NativeUiFields.Optional<SoundData>(component,press?"_pressSoundData":"_hoverSoundData");
                if(data!=null){var key=data.Key;return ()=>{var manager=SoundManager.Instance;if(manager!=null)manager.PlaySound(key);};}
            }
            return ()=>{};
        }
        internal static NativeTheme Prepare(NativeMenuSnapshot snapshot,HostProfile profile)
        {
            var result=new NativeTheme();
            try
            {
                result.Font=FindFont()??throw new InvalidOperationException("原版完整中文字库尚未加载");
                result.Brush=FindBrush(snapshot.Template);result.Hover=Sound(snapshot.Template,false);result.Press=Sound(snapshot.Template,true);
                // N3 方案A：不再从游戏文件读纸面分片、不再新建纹理；纸面模板只作构造参数，取已加载的原版大窗精灵，取不到用原版墨迹。
                var skin=NativeMenuSkin.Find();result.Skin=skin;var frame=skin[MenuSkinSpec.Frame];
                var root=new GameObject("Xunji_ThemeAssets",typeof(RectTransform),typeof(Image));result.owned.Add("素材根",()=>UnityEngine.Object.Destroy(root));
                root.SetActive(false);root.transform.SetParent(snapshot.Canvas.transform,false);result.Paper=root.GetComponent<Image>();
                result.Paper.sprite=frame??result.Brush.sprite;result.Paper.type=frame!=null?Image.Type.Sliced:Image.Type.Simple;
                // CL-001：选中墨迹按清单核对；原版按钮悬停图若不是核定的 button_selection_menu，改用核对过的那张，再取不到就沿用并记诊断。
                if(!NativeMenuSkin.IsSelection(result.Brush.sprite))
                {
                    var selection=skin[MenuSkinSpec.Selection];
                    if(selection!=null)
                    {
                        var brush=new GameObject("Xunji_SelectionBrush",typeof(RectTransform),typeof(Image));result.owned.Add("墨迹",()=>UnityEngine.Object.Destroy(brush));
                        brush.SetActive(false);brush.transform.SetParent(snapshot.Canvas.transform,false);var image=brush.GetComponent<Image>();
                        image.sprite=selection;image.material=result.Brush.material;image.type=Image.Type.Simple;result.Brush=image;
                        result.Diagnostic="原版按钮悬停图不是核定的选中条，已改用核对过的 button_selection_menu";
                    }
                    else result.Diagnostic="原版按钮悬停图未通过选中条核对，且清单里的选中条也没找到，暂沿用原版悬停图";
                }
                if(skin.Ambiguous.Count>0)result.Diagnostic=(result.Diagnostic==null?"":result.Diagnostic+"；")+"同名原版精灵不唯一，已退回纯色："+string.Join("、",skin.Ambiguous);
                return result;
            }
            catch{result.Dispose();throw;}
        }
        public void Dispose()=>owned.Dispose();
    }
}
