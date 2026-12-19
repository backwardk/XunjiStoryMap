using System;
using System.Collections.Generic;
using System.Linq;

namespace Xunji.Product
{
    // 时间只用于浏览。相邻节点不代表原版有通路，动身必须重新查询 TimelineStarts。
    public sealed class ChroniclePeriod
    {
        public readonly int Year;
        public readonly string Time;
        public readonly IReadOnlyList<RouteChartNode> Nodes;
        internal readonly int Order;
        internal ChroniclePeriod(RouteChartNode[] nodes,int order)
        {
            Year=nodes[0].Year;Time=nodes[0].Time;
            Nodes=Array.AsReadOnly(nodes);Order=order;
        }
    }

    public sealed class CharacterChapter
    {
        public readonly BeaconEvent Chapter;
        public readonly IReadOnlyList<RomanceBranch> Branches;
        internal CharacterChapter(BeaconEvent chapter,IEnumerable<RomanceBranch> choices)
        {
            Chapter=chapter;
            Branches=Array.AsReadOnly(choices.Where(b=>b.IncludesEvent(chapter.Id)).ToArray());
        }
    }

    public sealed partial class StoryJournal
    {
        private bool CanBrowse(BeaconBrowserModel page)=>page!=null && page.Catalog==catalog && !page.Closed &&
            page.Draft==null && !page.ConditionsOpen && !page.ChartOpen;

        public IReadOnlyList<ChroniclePeriod> Calendar(BeaconBrowserModel page)
        {
            if(!CanBrowse(page) || !page.RoutesAvailable || page.Chart==null)return Array.Empty<ChroniclePeriod>();
            var dated=new Dictionary<string,int>(StringComparer.Ordinal);
            foreach(var node in page.Chart.Nodes)
            {
                var stamp=node.Routes.Select(id=>page.Routes.Find(id,catalog.Build)?.Time).FirstOrDefault(t=>t!=null);
                if(stamp!=null && stamp.Label==node.Time)dated[node.Time]=stamp.Order;
            }
            var periods=new List<ChroniclePeriod>();
            foreach(var group in page.Chart.Nodes.GroupBy(n=>(n.Year,n.Time)))
            {
                var nodes=group.OrderBy(n=>n.Row).ToArray();
                // 议事与决战的时机由原版决定，只排在本年相应前段之后，不写入年月。
                if(dated.TryGetValue(group.Key.Time,out int value))value*=2;
                else value=page.Chart.Nodes.Where(n=>n.Year==group.Key.Year && n.Row<nodes[0].Row && dated.ContainsKey(n.Time))
                    .Select(n=>dated[n.Time]).DefaultIfEmpty(group.Key.Year*1000).Max()*2+1;
                periods.Add(new ChroniclePeriod(nodes,value));
            }
            return Array.AsReadOnly(periods.OrderBy(p=>p.Year).ThenBy(p=>p.Order).ToArray());
        }

        public IReadOnlyList<CharacterChapter> ChaptersFor(BeaconBrowserModel page,string character)
        {
            if(!CanBrowse(page) || !catalog.Romance.Characters.Any(c=>c.Id==character))return Array.Empty<CharacterChapter>();
            var preview=new BeaconBrowserModel(catalog,page.AllowedEntryMode,page.Routes);
            preview.SetSpoilers(page.ShowSpoilers);
            if(!preview.Browse(true,character))return Array.Empty<CharacterChapter>();
            var choices=preview.RomanceBranches;
            return Array.AsReadOnly(preview.Visible.OrderBy(e=>e.Order).Select(e=>new CharacterChapter(e,choices)).ToArray());
        }

        // 见闻和未有独立前情的章节只作定位，原来的可用性检查和人物筛选照常保留。
        public bool OpenCharacterChapter(BeaconBrowserModel page,string character,string chapter,string branch=null)
        {
            var row=ChaptersFor(page,character).FirstOrDefault(c=>c.Chapter.Id==chapter);
            if(row==null)return false;
            if(branch!=null)return row.Branches.Any(b=>b.Id==branch) && SelectRelationship(page,character,branch,chapter);
            return page.Browse(true,character) && page.Select(chapter);
        }
    }
}
