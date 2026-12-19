using System;
using System.Collections.Generic;
using MortalStoryMap.NativeJournal;
namespace Xunji.ProductNative
{
    // 册页各块的位置（页面单位，1920×1080 为基准，宽高随画布比例放大）。纯数据，页面与离线几何检查共用同一份。
    // CL-001：左栏分类区按实际状态给位置（感情线多一行“选择角色”，整体下移 64），PositionCategories 与检查都从这里取，不再各写一份。
    public sealed class BeaconPageGeometry
    {
        public readonly JournalLayout Layout;
        public readonly JournalBox Heading,Location,Close,Conditions,Spoilers,MajorTab,RomanceTab,RouteTab,CatalogSource,
            Details,Divider,Notice,CurrentEntry,NewEntry,Back,ChartArea,ChartReturn;
        public const float RomanceShift=64;
        public BeaconPageGeometry(float canvasWidth,float canvasHeight)
        {
            var l=Layout=JournalLayout.ForCanvas(canvasWidth,canvasHeight);var w=l.Width;var h=l.Height;
            Heading=l.Header;Location=new JournalBox(110,158,w-250,44);Close=l.Close;
            Conditions=new JournalBox(840,86,270,60);Spoilers=new JournalBox(1140,86,320,60);
            MajorTab=new JournalBox(110,222,105,56);RomanceTab=new JournalBox(225,222,105,56);RouteTab=new JournalBox(340,222,110,56);
            CatalogSource=new JournalBox(110,h-186,340,90);
            Details=new JournalBox(506,222,w-650,h-430);Divider=new JournalBox(476,222,4,h-430);
            // 底部提示要放得下两行 24 号字（两步确认的警告约两行），下沿与按钮留 4。
            Notice=new JournalBox(506,h-196,w-650,76);
            CurrentEntry=new JournalBox(506,h-116,390,56);NewEntry=new JournalBox(910,h-116,390,56);Back=new JournalBox(w-480,h-116,340,56);
            ChartReturn=new JournalBox(110,288,170,56);
            ChartArea=new JournalBox(110,352,w-250,h-552);
        }
        // 输入为当前原版字体按可用行宽测得的高度，保留完整的多行标题和日期。
        public static (JournalBox Title,JournalBox When,float Height,float InkHeight) IndexEntry(float width,float titleHeight,float whenHeight)
        {
            float textWidth=width-IndexTextInset*2;
            titleHeight=Math.Max(32,titleHeight);
            // 原版墨条上下是透明边，题名留在中间的实色处；日期落在纸面上。
            float inkHeight=(float)Math.Ceiling(titleHeight/.64f);
            var title=new JournalBox(IndexTextInset,(inkHeight-titleHeight)/2,textWidth,titleHeight);
            var when=new JournalBox(IndexTextInset,inkHeight+2,textWidth,Math.Max(28,whenHeight));
            return (title,when,when.Bottom+8,inkHeight);
        }
        public const float IndexTextInset=16;

        public static string IndexDate(string date,string hint,float width,Func<string,float> measure)
        {
            bool hasHint=!string.IsNullOrEmpty(hint);
            var full=hasHint?date+" · "+hint:date;
            if(measure(full)<=width)return full;
            if(measure(date)>width)
            {
                int range=date.IndexOf('至');
                if(range>0)date=date.Insert(range,"\n");
                else if(date.Contains("、"))date=date.Replace("、","\n");
                else date=date.Replace(" · ","\n");
            }
            return hasHint?date+"\n"+hint:date;
        }

        public static float RevealIndexEntry(float offset,float top,float height,float viewport,float contentHeight)
        {
            if(top<offset || height>=viewport)offset=top;
            else if(top+height>offset+viewport)offset=top+height-viewport;
            return Math.Max(0,Math.Min(offset,contentHeight-viewport));
        }
        // 左栏分类区的实际位置。romance=感情线（多“选择角色”一行）；看流程图按钮与“关键事件”占同一格（主线时只显示前者）。
        public sealed class Column
        {
            public JournalBox Character,Search,Year,Critical,RouteChart,Count,Index;public bool CharacterVisible;
        }
        public Column Categories(bool romance)
        {
            var shift=romance?RomanceShift:0;var h=Layout.Height;
            return new Column{CharacterVisible=romance,Character=new JournalBox(110,286,340,56),
                Search=new JournalBox(110,286+shift,340,56),Year=new JournalBox(110,350+shift,160,56),Critical=new JournalBox(280,350+shift,170,56),
                RouteChart=new JournalBox(280,350+shift,170,56),Count=new JournalBox(110,414+shift,340,40),Index=new JournalBox(110,462+shift,340,h-674-shift)};
        }
        // 同时可见、不能互相压住的几组；mode：0 大事件、1 感情线、2 主线（流程图收起）、3 主线流程图打开。
        public IEnumerable<JournalBox[]> ExclusiveGroups(int mode)
        {
            var c=Categories(mode==1);
            var tabs=new[]{MajorTab,RomanceTab,RouteTab};
            yield return new[]{Heading,Conditions,Spoilers,Close};
            yield return new[]{Location,Conditions};
            foreach(var tab in tabs)yield return new[]{tab,Location,Details,Divider};
            yield return tabs;
            // 流程图打开时搜索、年份、计数、列表、进入按钮都收起，只留看列表按钮与图区。
            if(mode==3){yield return new[]{MajorTab,RomanceTab,RouteTab,ChartReturn,ChartArea};yield return new[]{ChartArea,CatalogSource,CurrentEntry,NewEntry,Back,Notice};yield break;}
            var left=new List<JournalBox>{c.Search,c.Year,mode==2?c.RouteChart:c.Critical,c.Count,c.Index,CatalogSource};
            if(c.CharacterVisible)left.Insert(0,c.Character);
            left.InsertRange(0,tabs);yield return left.ToArray();
            yield return new[]{c.Index,Divider,Details};
            yield return new[]{Details,Notice};
            yield return new[]{Notice,CurrentEntry,NewEntry,Back};
        }
        public IEnumerable<JournalBox> All(int mode)
        {
            var c=Categories(mode==1);
            var list=new List<JournalBox>{Heading,Location,Close,Conditions,Spoilers,MajorTab,RomanceTab,RouteTab,c.Search,c.Year,c.Critical,c.RouteChart,c.Count,c.Index,CatalogSource,Details,Divider,Notice,CurrentEntry,NewEntry,Back,ChartArea};
            if(c.CharacterVisible)list.Add(c.Character);return list;
        }
        public static bool Overlaps(JournalBox a,JournalBox b)=>a.X<b.Right && b.X<a.Right && a.Y<b.Bottom && b.Y<a.Bottom;
        public bool Inside(JournalBox box)=>box.X>=Layout.Sheet.X && box.Y>=Layout.Sheet.Y && box.Right<=Layout.Sheet.Right && box.Bottom<=Layout.Sheet.Bottom;
        // 保守文本估算（没有原版字库度量时用）：汉字/全角按 1 个字号宽，其他按 0.6；行高按 1.5 倍字号。只作上限估计，像素以桌面为准。
        public static float EstimateWidth(string text,int size)
        {
            float width=0;
            foreach(var ch in text??"")width+=ch>=0x2E80 || (ch>=0xFF00 && ch<=0xFFEF)?size:size*.6f;
            return width;
        }
        public static int EstimateLines(string text,int size,float boxWidth)
        {
            int count=0;
            foreach(var line in (text??"").Replace("\r\n","\n").Replace('\r','\n').Split('\n'))
                count+=Math.Max(1,(int)Math.Ceiling(EstimateWidth(line,size)/Math.Max(1,boxWidth)));
            return count;
        }
        public static bool Fits(string text,int size,JournalBox box,int maxLines=int.MaxValue)
        {var lines=EstimateLines(text,size,box.Width);return lines<=maxLines && lines*size*1.5f<=box.Height+.01f;}
    }
}
