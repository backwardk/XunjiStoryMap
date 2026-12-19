using MortalStoryMap.NativeJournal;
using UnityEngine;
using UnityEngine.UI;
using Xunji.Product;
namespace Xunji.ProductNative
{
    // N3 方案A：册页套用原版系统菜单/存读档的外观。精灵缺哪项，哪项就保持原来的纯色。
    public sealed partial class NativeBeaconPage
    {
        private NativeMenuSkin skin;
        private Image menuDivider;
        private BeaconPalette palette;
        private static readonly Color SurfaceFallback=new Color(.88f,.88f,.86f,1);
        // 大窗：原版存读档同一张九宫底，两侧各一根卷轴；取不到时退回纯色底。
        private void DrawSurface(JournalBox sheet)
        {
            var surface=JournalWidgets.Box(root,"PlainSurface",sheet).gameObject.AddComponent<Image>();surface.raycastTarget=true;
            if(InkOverviewEnabled)
            {
                surface.color=InkPaper;
                MountPaper(surface.rectTransform);
                Block(root,"Margin",new JournalBox(sheet.X+28,sheet.Y+22,4,64),Cinnabar);
                return;
            }
            var frame=skin[MenuSkinSpec.Frame];
            if(frame==null){surface.color=SurfaceFallback;return;}
            surface.sprite=frame;surface.type=Image.Type.Sliced;surface.color=Color.white;
            var reel=skin[MenuSkinSpec.Reel];if(reel==null)return;
            var width=reel.rect.width*.6f;
            foreach(var x in new[]{sheet.X-width*.5f,sheet.Right-width*.5f})
            {var image=JournalWidgets.Box(root,"MenuReel",new JournalBox(x,sheet.Y-12,width,sheet.Height+24)).gameObject.AddComponent<Image>();image.sprite=reel;image.raycastTarget=false;}
        }
        // 左列表与右详情之间的原版竖线。
        private void DrawDivider(JournalBox box)
        {
            var line=skin[MenuSkinSpec.Divider];if(line==null)return;
            menuDivider=JournalWidgets.Box(root,"MenuDivider",box).gameObject.AddComponent<Image>();menuDivider.sprite=line;menuDivider.raycastTarget=false;
        }
        // 操作按钮加原版底板（悬停换原版悬停底板）；列表行在下方加原版分隔线。
        private void SkinButton(RectTransform rect,Button button,Image hit)
        {
            var name=rect.name;
            if(popup==null || !rect.IsChildOf(popup))button.gameObject.AddComponent<BeaconBackTarget>();
            // UI-001：按钮标题常态/悬停色跟随册页配色（暗底时用原版浅色）。
            var fx=rect.GetComponent<JournalButtonFx>();if(fx!=null){fx.IdleColor=palette.Text;fx.ActiveColor=palette.Highlight;}
            // CL-002：底板只在大窗也取到时套用（MenuSkinSpec.UsePlate），大窗缺失退浅底时不在浅底上套深色底板。
            if(InkOverviewEnabled)
            {
                JournalActionInk.Attach(button,leafBrush);
                if(name is "PopupConfirm" or "PopupCancel" or "ConfirmExecution" or "PreserveRomance" or
                    "AdjustRomance" or "TogglePremise" or "Back" or "Conditions" or "Spoilers" or "Close" or "OpenOverview" or "CurrentEntry" or "NewEntry")DeparturePanel.Align(rect);
            }
            var plate=palette.Plates?skin[MenuSkinSpec.Plate]:null;
            if(!MenuSkinSpec.IsPlated(name))return;
            // 不论有无底板，不可点时都淡化标题（缺底板时只淡化标题），不能只靠悬停区分。
            var look=rect.gameObject.AddComponent<PlateDisabledLook>();look.Button=button;look.Label=rect.Find("Caption")?.GetComponent<Graphic>();look.LabelAlpha=palette.DisabledAlpha;
            if(plate!=null)
            {
                hit.sprite=plate;hit.type=Image.Type.Sliced;hit.color=Color.white;
                // UI-001：九宫边距按按钮高度等比缩放（原固定 2 倍时 56 高只剩框线）。
                hit.pixelsPerUnitMultiplier=MenuSkinSpec.PlateDensity(rect.sizeDelta.y);
                var hover=skin[MenuSkinSpec.PlateHover];
                if(MenuSkinSpec.UseHoverSwap(palette.Dark,true,hover!=null)){button.transition=Selectable.Transition.SpriteSwap;button.spriteState=new SpriteState{highlightedSprite=hover,selectedSprite=hover,pressedSprite=hover};}
                // 禁用态：SpriteSwap 不着色，另由 PlateDisabledLook 压暗底板、淡化标题（CL-001）。
                look.Plate=hit;
            }
        }
        private void RowSeparator(RectTransform parent,string name,float y)
        {
            var line=skin[MenuSkinSpec.Line];if(line==null || !MenuSkinSpec.IsListRow(name))return;
            var image=JournalWidgets.Box(parent,"RowLine",new JournalBox(0,y,parent.rect.width,6)).gameObject.AddComponent<Image>();image.sprite=line;image.raycastTarget=false;
        }
    }
}
