using System;
using System.Linq;
using System.Collections.Generic;

namespace Xunji.Product
{
    public enum StoryScope { All, Chapters, People, Routes, Endings }
    public enum StoryKind { Chapter, Detail, Person, Branch, Reading, Main, Side, Ending }

    // 只持有本次开卷的资料。搜索命中没有执行权限，来路、条件、前情在原入口重新校验。
    public sealed class StoryHit
    {
        public readonly string Key,Title;
        public readonly StoryKind Kind;
        public readonly BeaconEvent Chapter;
        public readonly JournalItem Item;
        public readonly RomanceCharacter Person;
        public readonly RomanceBranch Branch;
        public readonly RomanceEntryContext Entry;
        public readonly PendingReading Reading;
        public readonly RouteJumpEntry Route;
        public readonly RouteChartNode Ending;
        internal readonly string Label,Aliases,Context,Nearby;
        internal StoryHit(StoryKind kind,string key,string title,BeaconEvent chapter=null,JournalItem item=null,
            RomanceCharacter person=null,RomanceBranch branch=null,RomanceEntryContext entry=null,
            PendingReading reading=null,RouteJumpEntry route=null,RouteChartNode ending=null,
            IEnumerable<string> aliases=null,IEnumerable<string> nearby=null,IEnumerable<string> context=null)
        {
            Kind=kind;Key=kind+"/"+key;Title=title;Chapter=chapter;Item=item;Person=person;Branch=branch;
            Entry=entry;Reading=reading;Route=route;Ending=ending;
            Label=StoryQuery.Fold(title);
            Aliases=aliases==null?"":StoryQuery.Words(aliases);
            Nearby=nearby==null?"":StoryQuery.Words(nearby);
            Context=context==null?"":StoryQuery.Words(context);
        }

        public string Category=>Kind switch
        {
            StoryKind.Person=>"人物",StoryKind.Branch=>Entry!=null?"因缘起点":"因缘",
            StoryKind.Reading=>"见闻",StoryKind.Main=>"主线",StoryKind.Side=>"支线",StoryKind.Ending=>"结局线索",
            StoryKind.Detail=>Item.Location!=JournalLocation.None?"须亲往":"片段",_=>"篇章"
        };
        public string When=>Route?.TimeLabel??Ending?.Time??Chapter?.TimeLabel??"";
        public string Where=>Route!=null?Via:Ending?.Title??(Person!=null && Chapter!=null?
            Person.Name+" · "+Chapter.Title:Item!=null?Chapter.Title:Chapter?.Place??"");
        public readonly string Via;
        internal StoryHit(RouteJumpEntry route,RouteJumpRegistry routes,BeaconEvent chapter,string setting,IEnumerable<string> people)
            :this(route.SideStory?StoryKind.Side:StoryKind.Main,route.Id,route.Title,chapter,route:route,
                aliases:new[]{route.Mission},nearby:new[]{routes.ViaCaption(route),routes.OriginHint(route),route.TimeLabel}.Concat(people),
                context:new[]{route.ViaTitle,setting,chapter?.Place})
        {
            Via=routes.ViaCaption(route);
            if(Via=="从本段起" && routes.OriginHint(route).Length>0)Via=routes.OriginHint(route);
        }
        internal bool InScope(StoryScope scope,int year,bool important)
        {
            if(year!=0 && !(Route!=null?Route.Year==year:Ending!=null?Ending.Year==year:Chapter?.Years.Contains(year)==true))return false;
            if(important && (Chapter==null || Chapter.Importance=="normal"))return false;
            return scope switch
            {
                StoryScope.Chapters=>Kind==StoryKind.Detail || Kind==StoryKind.Chapter,
                StoryScope.Routes=>Route!=null,
                StoryScope.People=>Person!=null,
                StoryScope.Endings=>Ending!=null,
                StoryScope.All=>Ending==null,
                _=>false
            };
        }
    }

    public sealed partial class StoryJournal
    {
        public StorySearch Index(BeaconBrowserModel page)=>CanBrowse(page)?new StorySearch(this,page):null;
    }

    public sealed partial class BeaconBrowserModel
    {
        internal IEnumerable<RomanceBranch> SearchBranches()=>ReadBranches()?.Nodes??Array.Empty<RomanceBranch>();
        internal RomanceEntryContext SearchEntry(string id)=>ReadEntries()?.Find(id,Catalog.Build);
    }

    public sealed class StorySearch
    {
        private readonly StoryJournal journal;
        private readonly BeaconBrowserModel page;
        private readonly List<StoryHit> rows=new List<StoryHit>();
        private readonly Dictionary<string,JournalPath> sidePaths=new Dictionary<string,JournalPath>();
        private readonly Dictionary<string,BeaconEvent> origins=new Dictionary<string,BeaconEvent>();
        private readonly Dictionary<string,JournalItem> sameSegment=new Dictionary<string,JournalItem>();
        private readonly Dictionary<string,string[]> people;
        private string[] Who(string id)=>people[id];

        internal StorySearch(StoryJournal story,BeaconBrowserModel browser)
        {
            journal=story;page=browser;
            var catalog=page.Catalog;
            var actors=catalog.Romance.Characters;
            people=actors.ToDictionary(c=>c.Id,c=>StoryTerms.Names(c).Distinct().ToArray());
            var chapters=catalog.Events.ToDictionary(e=>e.Id);
            var settings=catalog.Events.ToDictionary(e=>e.Id,e=>StoryTerms.Setting(catalog,e));
            var items=journal.Items.ToDictionary(i=>i.Detail.Id);
            foreach(var c in catalog.Events)
            {
                var names=catalog.Romance.ForEvent(c.Id).Where(l=>l.CanShowName(false)).SelectMany(l=>Who(l.Character.Id));
                rows.Add(new StoryHit(StoryKind.Chapter,c.Id,c.Title,c,aliases:new[]{c.OriginalTitle},
                    nearby:new[]{c.Place,c.Summary,c.TimeLabel}.Concat(names)));
                foreach(var id in MenuEntryRegistry.Current.RoutesFor(c.Id))
                    if(!origins.ContainsKey(id))origins.Add(id,c);
            }
            foreach(var item in journal.Items)
            {
                var c=item.Chapter;var d=item.Detail;
                var publicWords=StoryTerms.DetailWords(catalog,item);
                rows.Add(new StoryHit(StoryKind.Detail,d.Id,item.BrowseTitle,c,item,aliases:StoryTerms.DetailTitles(item),
                    nearby:publicWords,context:new[]{settings[c.Id],c.TimeLabel,c.Place}));
            }
            foreach(var person in actors)
            {
                var readings=page.ReadingsFor(person.Id);
                if(person.Pending && readings.Length==0)continue;
                rows.Add(new StoryHit(StoryKind.Person,person.Id,person.Name,person:person,aliases:Who(person.Id)));
                foreach(var reading in readings)
                {
                    var item=items[reading.DetailId];var c=item.Chapter;
                    rows.Add(new StoryHit(StoryKind.Reading,reading.Id,reading.Title,c,item,person,reading:reading,
                        aliases:new[]{reading.OriginalTitle},nearby:Who(person.Id).Concat(new[]{reading.Synopsis?.Brief}),
                        context:new[]{settings[c.Id],c.Place,item.BrowseTitle}));
                }
            }
            foreach(var branch in page.SearchBranches())
            {
                var person=actors.Single(a=>a.Id==branch.CharacterId);
                var entry=page.SearchEntry(branch.Id);
                foreach(var target in branch.Targets)
                {
                    var c=chapters[target.EventId];
                    var opening=entry?.EventId==c.Id?entry:null;
                    var scenes=target.Details.Select(d=>items[d.Id].BrowseTitle);
                    rows.Add(new StoryHit(StoryKind.Branch,branch.Id+"/"+c.Id,branch.Title,c,person:person,
                        branch:branch,entry:opening,aliases:StoryTerms.BranchAliases(branch.Title,opening?.EntryTitle,Who(person.Id)),
                        nearby:Who(person.Id).Concat(scenes),context:new[]{settings[c.Id],c.Place,c.TimeLabel}));
                }
            }
            if(!page.RoutesAvailable)return;
            // 只从原菜单和详录已经核过的路径取支线。不要从脚本前缀、地点或同名文字臆造入口。
            var view=new BeaconBrowserModel(catalog,page.AllowedEntryMode,page.Routes,page.RoutesAvailable);
            foreach(var c in catalog.Events)
            {
                if(!view.Select(c.Id))continue;
                foreach(var d in c.Details)
                    foreach(var r in view.RoutesToDetail(d))
                    {
                        if(!origins.ContainsKey(r.Id))origins.Add(r.Id,c);
                        if(r.Title==items[d.Id].BrowseTitle && r.Script==d.Script &&
                            string.Equals(r.ScriptHash,d.SourceHash,StringComparison.OrdinalIgnoreCase))
                            sameSegment[r.Id]=items[d.Id];
                        if(!r.SideStory || sidePaths.ContainsKey(r.Id))continue;
                        sidePaths.Add(r.Id,new JournalPath(items[d.Id],JournalStart.DetailRoute,r.Id,r.Title));
                    }
            }
            foreach(var route in page.Routes.Entries)
            {
                origins.TryGetValue(route.Id,out var c);
                if(route.SideStory && c==null)continue;
                var participants=page.Chart?.Find(route.Mission)?.People??Array.Empty<string>();
                var names=participants.Concat(actors.Where(a=>participants.Any(p=>p.Contains(a.Name)))
                    .SelectMany(a=>Who(a.Id)));
                rows.Add(new StoryHit(route,page.Routes,c,c==null?"":settings[c.Id],names));
            }
            if(page.Chart==null)return;
            foreach(var endings in page.Chart.Endings)
            {
                var node=page.Chart.Find(endings.Mission);
                if(node==null)continue;
                foreach(var title in endings.Titles.Distinct())
                    rows.Add(new StoryHit(StoryKind.Ending,node.Mission+"/"+title,title,ending:node,
                        aliases:title=="相声二人组"?new[]{"说书","大师兄说书","说相声","大师兄","赵活"}:null,
                        context:new[]{node.Title,node.Time}));
            }
        }

        private bool Active=>!page.Closed && page.Draft==null && !page.ChartOpen && !page.ConditionsOpen;
        public StoryHit[] Find(string text,StoryScope scope=StoryScope.All,int year=0,bool important=false)
        {
            if(!Active)return Array.Empty<StoryHit>();
            var q=new StoryQuery(text);
            var matches=new List<(StoryHit row,int score)>();
            foreach(var row in rows)
            {
                if(!row.InScope(scope,year,important))continue;
                if(q.Empty && (!string.IsNullOrWhiteSpace(text) || scope==StoryScope.All && row.Kind!=StoryKind.Chapter))continue;
                int score=q.Empty?0:row.Route!=null && q.NamesOrigin(row.Label,row.Via)?910:
                    q.Match(row.Label,row.Aliases,row.Nearby,row.Context);
                if(score<0)continue;
                // 跨章节点的起点排在后续提及它的篇章前面。同名来路一律保留独立编号。
                matches.Add((row,score+(row.Entry!=null?18:row.Kind==StoryKind.Person?12:row.Kind==StoryKind.Detail?5:0)));
            }
            var found=matches.OrderByDescending(m=>m.score).Select(m=>m.row);
            if(scope!=StoryScope.All || q.Empty)return found.ToArray();
            var hits=new HashSet<JournalItem>(matches.Where(m=>m.row.Kind==StoryKind.Detail).Select(m=>m.row.Item));
            return found.Where(r=>r.Route==null || !sameSegment.TryGetValue(r.Route.Id,out var item) || !hits.Contains(item) ||
                page.Routes.Entries.Count(e=>e.Mission==r.Route.Mission)>1).ToArray();
        }

        // 仅建议缩短到公开题名里的连续词。没有可靠命中时，不擅自打开近似剧情。
        public string[] Suggestions(string text)
        {
            if(!Active || string.IsNullOrWhiteSpace(text))return Array.Empty<string>();
            var q=StoryQuery.Fold(text.Substring(0,Math.Min(120,text.Length)));
            var suggestions=new List<string>();
            for(int len=Math.Min(8,q.Length-1);len>=2;len--)
                for(int at=0;at+len<=q.Length;at++)
                {
                    var word=q.Substring(at,len);
                    if(suggestions.Any(s=>s.Contains(word)) || !rows.Any(r=>r.Ending==null && r.Label.Contains(word)))continue;
                    suggestions.Add(word);
                    if(suggestions.Count==3)return suggestions.ToArray();
                }
            return suggestions.ToArray();
        }

        public bool Open(StoryHit hit)
        {
            if(!Active || hit==null || !rows.Contains(hit))return false;
            switch(hit.Kind)
            {
                case StoryKind.Chapter:return page.Browse(false) && page.Select(hit.Chapter.Id);
                case StoryKind.Detail:return journal.Locate(page,hit.Item);
                case StoryKind.Branch:
                    return journal.SelectRelationship(page,hit.Person.Id,hit.Branch.Id,hit.Chapter.Id);
                case StoryKind.Reading:
                    return journal.OpenCharacterChapter(page,hit.Person.Id,hit.Chapter.Id);
                case StoryKind.Main:return journal.SelectTimeline(page,hit.Route.Mission,hit.Route.Id);
                case StoryKind.Side:
                    if(sidePaths.TryGetValue(hit.Route.Id,out var path))return journal.SelectPath(page,path);
                    return page.Browse(false) && page.Select(hit.Chapter.Id) && page.OpenEventRoute(hit.Route.Id);
                default:return false; // 人物须选篇章，结局须自己走完前情。
            }
        }
    }
}
