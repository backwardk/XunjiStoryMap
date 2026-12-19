using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
namespace Xunji.Product
{
    // N3 方案A「原版菜单风格」：只用原版系统菜单/存读档面板实际引用的精灵（2026-10-21 按上一产品构建 MenuPanel 层级核定；26237817 未重核，缺失时按既有回退），
    // 运行时按名称取已加载对象并核对尺寸与九宫边距，不读文件、不新建纹理；取不到的那一项退回纯色。
    public sealed class MenuSkinSprite
    {
        public readonly string Name,Use;public readonly int Width,Height;public readonly float Left,Top,Right,Bottom;
        public MenuSkinSprite(string name,int width,int height,float left,float top,float right,float bottom,string use)
        {Name=name;Width=width;Height=height;Left=left;Top=top;Right=right;Bottom=bottom;Use=use;}
        // border 顺序与 Unity Sprite.border 相同：x=左，y=下，z=右，w=上。
        public bool Matches(string name,float width,float height,float borderLeft,float borderBottom,float borderRight,float borderTop)=>
            name==Name && Math.Abs(width-Width)<.5f && Math.Abs(height-Height)<.5f &&
            Math.Abs(borderLeft-Left)<.5f && Math.Abs(borderBottom-Bottom)<.5f && Math.Abs(borderRight-Right)<.5f && Math.Abs(borderTop-Top)<.5f;
    }
    public static class MenuSkinSpec
    {
        public const string Frame="back_window_menu_1",Reel="icon_reel_1",Line="icon_line_1",Divider="back_vertical_line_log",
            Plate="button_menu_3",PlateHover="button_menu_3_hover",Selection="button_selection_menu";
        // UnityPy 读出的 m_Border 为 (左,下,右,上)；back_window_menu_1 的 75/220/60/60 即左75、下220、右60、上60。
        public static readonly IReadOnlyList<MenuSkinSprite> Sprites=new ReadOnlyCollection<MenuSkinSprite>(new[]
        {
            new MenuSkinSprite(Frame,1688,984,75,60,60,220,"册页大窗（原版存读档 ScrollWindowBack）"),
            new MenuSkinSprite(Reel,73,1017,0,0,0,0,"大窗左右卷轴（原版存读档 ScrollWindowBack/Reel）"),
            new MenuSkinSprite(Line,444,12,0,0,0,0,"列表行分隔（原版存档位 Slot/Normal/Line）"),
            new MenuSkinSprite(Divider,4,1076,0,0,0,0,"左右两栏竖线（原版系统设置 VerticalLine）"),
            new MenuSkinSprite(Plate,300,180,70,55,65,55,"操作按钮底（原版存读档 Delete/Normal）"),
            new MenuSkinSprite(PlateHover,300,180,70,55,65,55,"操作按钮悬停（原版存读档 Delete/Hover）"),
            new MenuSkinSprite(Selection,460,88,0,0,0,0,"选中条（原版系统菜单按钮 Hover；现由按钮模板 _hoverImage 取用）"),
        });
        public static MenuSkinSprite Find(string name)=>Sprites.SingleOrDefault(s=>s.Name==name);
        public enum Pick { Found,Missing,Ambiguous }
        // CL-001：同名精灵可能不止一张。只认完全合规格（名称+尺寸+九宫）的候选；合格的若来自不止一张贴图（无法判断用哪张）就判为不确定，
        // 调用方退回纯色并记诊断，不随手拿第一张。同一贴图的重复引用视为同一张。返回所选候选下标。
        public static Pick Choose(MenuSkinSprite spec,IReadOnlyList<(string Name,float Width,float Height,float Left,float Bottom,float Right,float Top,int Texture)> candidates,out int index)
        {
            index=-1;var textures=new HashSet<int>();
            for(int i=0;i<candidates.Count;i++)
            {
                var c=candidates[i];
                if(!spec.Matches(c.Name,c.Width,c.Height,c.Left,c.Bottom,c.Right,c.Top))continue;
                if(index<0)index=i;textures.Add(c.Texture);
            }
            if(index<0)return Pick.Missing;
            if(textures.Count>1){index=-1;return Pick.Ambiguous;}
            return Pick.Found;
        }
        // 加底板的操作按钮；列表行（事件、年份、人物）沿用选中条墨迹，流程图可进入节点也加底板。
        private static readonly HashSet<string> Plated=new HashSet<string>(StringComparer.Ordinal)
        {"Back","Close","Conditions","Critical","CurrentEntry","NewEntry","Spoilers","Year","RouteChart","ConfirmExecution","PopupConfirm","PopupCancel","JumpYear","MainRoute","MajorEvents","Romance"};
        public static bool IsPlated(string buttonName)=>buttonName!=null && (Plated.Contains(buttonName) || buttonName.StartsWith("Node_",StringComparison.Ordinal));
        // 左栏列表行（经 TextAction 创建）：事件、年份选项、感情线角色、主线节点。CL-001 改为实际行名；
        // RomanceCharacter（角色选择按钮）与 RelatedCharacter（详情里的关联角色按钮）不是列表行。
        public static bool IsListRow(string buttonName)=>buttonName=="Event" || buttonName=="YearOption" || buttonName=="Character" || buttonName=="Route";
        // 1080p 下最小字号；1280×720 等比缩小后约16。
        public const int MinimumFont=24;
        // UI-001：原版存读档在 back_window_menu_1 上的配色（2026-10-22 从上一产品构建 MenuPanel 层级读出；26237817 未重核）。r,g,b,a。
        public static readonly float[] DarkText={.85f,.84f,.84f,1},DarkHighlight={1,1,1,1},DarkHeading={.98f,.98f,.98f,1},DarkAccent={.85f,.69f,.47f,1};
        public const float DisabledTextAlpha=.33f;      // 原版 MenuButton_Save/Disable/Text 透明度
        public const float PanelBackingAlpha=.9f;       // 原版 Save/LoadGamePanel 根节点全屏黑底透明度
        public static readonly float[] FrameMeanRgb={48/255f,41/255f,31/255f};public const float FrameInteriorAlpha=196/255f; // 大窗内部均值（导出核对）
        // 底板九宫按按钮高度等比缩放：像素密度 = 原图高 / 按钮高。
        public static float PlateDensity(float buttonHeight)=>buttonHeight<=0?1:Find(Plate).Height/buttonHeight;
        // 按 WCAG 相对亮度估算两色对比度（只作下限估算，不作合规承诺）。
        public static double Contrast(float[] a,float[] b)
        {
            double L(float[] c){double Ch(double v)=>v<=.03928?v/12.92:Math.Pow((v+.055)/1.055,2.4);return .2126*Ch(c[0])+.7152*Ch(c[1])+.0722*Ch(c[2]);}
            var x=L(a);var y=L(b);return (Math.Max(x,y)+.05)/(Math.Min(x,y)+.05);
        }
        // 前景色 over 底色的混合（alpha 取 fg[3]）。
        public static float[] Over(float[] fg,float[] bg){var a=fg.Length>3?fg[3]:1;return new[]{fg[0]*a+bg[0]*(1-a),fg[1]*a+bg[1]*(1-a),fg[2]*a+bg[2]*(1-a),1};}
        // CL-002：底板是配原版暗色大窗画的，只在大窗也取到（暗底配色）时套用；大窗缺失退浅底时按钮保持原来的透明底。
        public static bool UsePlate(bool frame,bool plate)=>frame && plate;
        public static bool UseHoverSwap(bool frame,bool plate,bool hover)=>UsePlate(frame,plate) && hover;
        // 流程图可进入节点的底：套了底板时为白色着色（显示精灵原色）；没有底板时是真实纯色矩形，暗底用浅色薄底、浅底用原来的米白卡片。
        public static readonly float[] LightCard={.98f,.97f,.95f,1},DarkPlainCard={1,1,1,.12f};
        public static float[] CardTint(bool frame,bool plated)=>plated?new[]{1f,1,1,1}:frame?DarkPlainCard:LightCard;
    }
}
