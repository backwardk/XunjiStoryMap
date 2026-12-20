using System;
using System.Collections.Generic;
using System.Linq;

namespace Xunji.Product
{
    // 一次打开只持有全局经历和当前出发条件的只读快照。页码、筛选和焦点都不写入游戏。
    public sealed class JournalShelf
    {
        public const int PageSize=8;
        private readonly List<int> starts=new List<int>();
        private readonly StoryJournal book;
        private JournalItem[] matches;
        public int Year {get;private set;}
        public string Query {get;private set;}="";
        public JournalFilter Filter {get;private set;}
        public int Page {get;private set;}
        public int PageCount=>starts.Count;
        public IReadOnlyList<BeaconEvent> Chapters {get;private set;}
        public IEnumerable<BeaconEvent> Cards=>Chapters.Skip(starts[Page])
            .Take((Page+1<PageCount?starts[Page+1]:Chapters.Count)-starts[Page]);
        public int ResultCount=>matches.Length;
        public IReadOnlyList<JournalItem> Rows {get;private set;}=Array.Empty<JournalItem>();
        public JournalItem Selected {get;private set;}
        public bool CanFilter {get;}

        public JournalShelf(StoryJournal source)
        {
            book=source??throw new ArgumentNullException(nameof(source));
            CanFilter=book.Items.Any(x=>x.State!=JourneyState.Unknown);
            Search("",0,JournalFilter.All);
        }
        public bool Search(string query,int year,JournalFilter filter)
        {
            if(year!=0 && !book.Items.Any(x=>x.Chapter.Years.Contains(year)))return false;
            if(filter!=JournalFilter.All && (!CanFilter ||
                filter!=JournalFilter.Experienced && filter!=JournalFilter.NotExperienced))return false;
            Query=(query??"").Trim();Year=year;Filter=filter;Page=0;
            matches=book.Find(filter,Query).Where(x=>year==0 || x.Chapter.Years.Contains(year)).ToArray();
            Chapters=Array.AsReadOnly(matches.Select(x=>x.Chapter).Distinct()
                .OrderBy(x=>year==0?x.Order:x.OrderInYear(year)).ToArray());
            // 历年按首次登场收一篇。指定年份时仍能查到当年所有跨年篇章。
            starts.Clear();
            for(int first=0;first<Chapters.Count;)
            {
                int end=first+1;
                while(end<Chapters.Count && (Year!=0 || Chapters[end].Years[0]==Chapters[first].Years[0]))end++;
                // 同年以后若有增补，平均分到续页，避免八篇挤一页、末篇另占一页。
                int pages=(end-first+PageSize-1)/PageSize;
                for(int n=0;n<pages;n++)starts.Add(first+((end-first)*n+pages-1)/pages);
                first=end;
            }
            if(starts.Count==0)starts.Add(0);
            CloseChapter();
            return true;
        }
        public int Count(BeaconEvent chapter)=>matches.Count(x=>x.Chapter==chapter);
        public bool Turn(int page)
        {
            if(Selected!=null || page<0 || page>=PageCount)return false;
            Page=page;
            return true;
        }
        // 卷首只提供起始页。历年仍能接着前翻、后翻或搜别年。
        public bool TurnToYear(int year)
        {
            if(Year!=0 || year<=0)return false;
            for(int i=0;i<Chapters.Count;i++)
                if(Chapters[i].Years[0]==year)return TurnTo(i);
            return false;
        }
        public bool TurnTo(int chapterIndex)
        {
            if(chapterIndex<0 || chapterIndex>=Chapters.Count)return false;
            int i=starts.BinarySearch(chapterIndex);
            return Turn(i>=0?i:(~i)-1);
        }
        public bool Open(BeaconEvent chapter)
        {
            if(Selected!=null || chapter==null || !Cards.Contains(chapter))return false;
            Rows=Array.AsReadOnly(matches.Where(x=>x.Chapter==chapter).ToArray());
            Selected=Rows[0];
            return true;
        }
        public bool Select(JournalItem row)
        {
            if(row==null || !Rows.Contains(row))return false;
            Selected=row;
            return true;
        }
        public void CloseChapter(){Selected=null;Rows=Array.Empty<JournalItem>();}
        public IReadOnlyList<JournalPath> Starts(BeaconBrowserModel page)=>book.Paths(page,Selected);
        public bool Locate(BeaconBrowserModel page,JournalItem row)=>row!=null && row==Selected && book.Locate(page,row);
        public bool Choose(BeaconBrowserModel page,JournalPath path)=>
            path!=null && path.Item==Selected && book.SelectPath(page,path);
    }
}
