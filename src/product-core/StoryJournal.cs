using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;

namespace Xunji.Product
{
    // 原版跨周目记录只用于查阅。记录不可用时仅显示全部，不把读取失败当作空记录。
    internal enum JourneyState { Unknown, Experienced, NotExperienced }
    public enum JournalFilter { All, Experienced, NotExperienced }
    public enum JournalLocation { None, IronFistAlley, TangmenGate }
    public enum JournalStart { Direct, DetailRoute, ChapterRoute, Chapter, Romance }

    internal sealed class JournalKeys
    {
        internal readonly string Id,Script,Hash;
        internal readonly bool RequiredMarker;
        internal readonly string[] Stories,Lines;
        internal JournalKeys(string id,string script,string hash,bool mandatory,string marks,string lines)
        {
            Id=id;Script=script;Hash=hash;RequiredMarker=mandatory;
            Stories=Expand(marks).ToArray();Lines=Expand(lines).ToArray();
        }
        private static IEnumerable<string> Expand(string packed)
        {
            foreach(string run in packed.Split(new[]{' '},StringSplitOptions.RemoveEmptyEntries))
            {
                int split=run.IndexOf(':');
                if(split<0){yield return run;continue;}
                string prefix=run.Substring(0,split-3);
                int first=int.Parse(run.Substring(split-3,3),CultureInfo.InvariantCulture);
                int count=int.Parse(run.Substring(split+1),CultureInfo.InvariantCulture);
                for(int i=0;i<count;i++)yield return prefix+(first+i).ToString("D3",CultureInfo.InvariantCulture);
            }
        }
    }

    public sealed class JournalItem
    {
        public readonly BeaconEvent Chapter;
        public readonly BeaconDetail Detail;
        public string BrowseTitle=>Detail.DisplayTitle(State==JourneyState.Experienced);
        internal readonly JourneyState State;
        public readonly JournalOpportunity Opportunity;

        // 地点活动要在地图上亲自触发。全局经历不代表本局此刻满足条件。
        public string LocationHint=>Location==JournalLocation.None?"":Opportunity switch
        {
            JournalOpportunity.AlreadyPassed=>"本局已过了这一段，须读早些的档。",
            JournalOpportunity.TooEarly=>"时日未到。",JournalOpportunity.TooLate=>"这趟已赶不及了，须读早些的档。",
            JournalOpportunity.NeedCampus=>"须在崆峒留学时前往。",
            JournalOpportunity.NeedFreeMap=>"到自由行动时再去。",JournalOpportunity.NoActions=>"本旬已无余暇。",
            JournalOpportunity.MoreVisits=>"先去铁拳巷走动，凑足四回。",
            JournalOpportunity.LowAffinity=>Location==JournalLocation.TangmenGate?"与小竹的交情须满五十。":"与小竹的交情须满二十五。",
            JournalOpportunity.NotAcquainted=>"还须先相识。",JournalOpportunity.MeiAway=>"小梅须在唐门。",
            JournalOpportunity.ZhuAway=>"小竹须在唐门。",JournalOpportunity.RestFirst=>"这一趟兴许要先歇脚。",
            JournalOpportunity.ErrandFirst=>"这一趟还有别的差事。",JournalOpportunity.RequiresForgeOutcome=>"先帮小竹铸剑，再看她的打算。",
            JournalOpportunity.GateMet=>"可去"+DeparturePlace+"走一趟。",
            _=>"须亲往"+DeparturePlace+"。"
        };
        // 原版活动从地点触发，只提供目的地与定位，不把调度脚本包装成跳转。
        public JournalLocation Location=>Detail.Id switch
        {
            "zhu-first-forge" or "zhu-forging" or "zhu-forge-challenge"=>JournalLocation.IronFistAlley,
            "zhu-work-together"=>JournalLocation.TangmenGate,
            _=>JournalLocation.None
        };
        // 目的地按出发处检索。战帖虽在广场交手，仍须从铁拳巷铸剑起步。
        public string DeparturePlace=>Location switch
        {
            JournalLocation.IronFistAlley=>"铁拳巷",
            JournalLocation.TangmenGate=>"唐门大门",
            _=>""
        };
        // 详录标明这一段的开场。篇章行程另见年卷，不拿整条路线充作某一幕的所在地。
        // 亲往的四段一律先标触发处。未能从剧情确定场所时，只排时间。
        public string OpeningPlace=>Location!=JournalLocation.None?DeparturePlace:Detail.Id switch
        {
            "exam-open" or "exam-after" or "jiangling-courtyard"=>"唐门 · 校场",
            "exam-sister-comfort" or "ye-rumor" or "ye-war-fireworks"=>"唐门 · 弟子房",
            "birthday-meeting" or "birthday-after" or "study-meeting" or "study-apply" or
                "marriage-talk" or "fate-meeting" or "ye-battle-ending"=>"唐门 · 正心堂",
            "birthday-herbs" or "birthday-elixir" or "woyungang-sister-care" or "ye-farewell"=>"唐门 · 炼丹房",
            "study-school-draw" or "study-daily" or "jiangling-depart" or "jiangling-lan-farewell" or
                "mei-kongtong-sendoff" or "meizhu-prison" or "mei-prison-reunion" or "zhu-prison-reunion" or
                "mei-rescue-turn" or "zhu-betrothal" or "mei-betrothal" or "meizhu-vows"=>"崆峒",
            "mei-xiangyang" or "zhu-jiangling-carriage"=>"江陵",
            "mei-xiangyang-separation"=>"襄阳 · 别第",
            "mei-lone-return"=>"襄阳归途",
            "mei-travel-road" or "ye-impression" or "rain-xiang-rescue" or "ye-recovery-daily" or
                "mei-poison-separation"=>"山道",
            "ye-inn" or "tangmen-study-inn" or "zhu-married-repair" or "meizhu-journey-home"=>"客栈",
            "tangmen-study-temple"=>"破庙",
            "rain-xiang-night"=>"山庙",
            "ye-qingcheng" or "ye-qingcheng-rescue"=>"青城",
            "ye-qingcheng-return"=>"归途",
            "ye-qingcheng-trust"=>"庙中",
            "zhu-family" or "zhu-family-conflict" or "zhu-past" or "zhu-mutual-trust" or "zhu-leave-family"=>"临安",
            "lantern-xiang-company"=>"山下夜市",
            "ye-sword-parry" or "ye-cliff"=>"栈道",
            "ye-valley-sword" or "ye-valley" or "ye-valley-rescue"=>"谷底",
            "snow-arrival" or "snow-turning-point" or "snow-burial" or "snow-confession" or "snow-together"=>"大雪山",
            "snow-home-together"=>"归途",
            "congress-eve" or "mei-married-company"=>"锦香宫",
            "ye-sword-gift"=>"唐门 · 外堡",
            "battle-end" or "meishan-verdict"=>"眉山",
            "tangmen-study-leave" or "birthday-travel" or "pinball" or "tangmen-study-count" or "jiangling-sister-return" or
                "zhu-study-tangmen" or "mei-tangmen-confession" or "woyungang-start" or "snow-invitation" or
                "snow-farewell" or "snow-departure" or "congress-letter" or "fate-call" or "fate-response" or
                "fate-wei-counsel"=>"唐门",
            "mei-inner-world" or "mei-rescue-failure" or "zhu-battle-loss"=>"",
            _=>Chapter.Place is "唐门" or "崆峒山"?Chapter.Place:""
        };

        internal JournalItem(BeaconEvent chapter,BeaconDetail detail,JournalKeys keys,
            HashSet<string> history,JournalWorld world)
        {
            Chapter=chapter;Detail=detail;
            if(keys.Script!=detail.Script || !string.Equals(keys.Hash,detail.SourceHash,StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("剧情索引与细目不符 "+detail.Id);
            State=history==null?JourneyState.Unknown:
                keys.Lines.Any(history.Contains)?JourneyState.Experienced:JourneyState.NotExperienced;
            Opportunity=Location==JournalLocation.None?JournalOpportunity.NotApplicable:
                world?.Inspect(this)??JournalOpportunity.Unknown;
        }
        public bool Matches(JournalFilter filter)=>Matches(filter,State);
        internal static bool Matches(JournalFilter filter,JourneyState state)
        {
            switch(filter)
            {
                case JournalFilter.All:return true;
                case JournalFilter.Experienced:return state==JourneyState.Experienced;
                case JournalFilter.NotExperienced:return state==JourneyState.NotExperienced;
                default:throw new ArgumentOutOfRangeException(nameof(filter));
            }
        }
    }

    // 一份实例只属于一次读取。换档后旧条目和旧来路不能拿到新索引里继续用。
    public sealed class JournalPath
    {
        public readonly JournalItem Item;
        public readonly JournalStart Kind;
        public readonly string Id,Title;
        // 同名来路给出承接处。感情入口用人物区分，不泄露分支结局。
        public string Caption(BeaconBrowserModel page,IReadOnlyList<JournalPath> choices,bool compact=false)
        {
            string name=Title,via="";
            if(compact && name.StartsWith(Item.Chapter.Title+" · ",StringComparison.Ordinal))
                name=name.Substring(Item.Chapter.Title.Length+3);
            var route=page.Routes?.Find(Id,page.Catalog.Build);
            bool earlier=Kind==JournalStart.Chapter || Kind==JournalStart.ChapterRoute ||
                route!=null && route.Script!=Item.Detail.Script;
            if(Kind==JournalStart.Romance)
            {
                var entry=RomanceEntryContextRegistry.Current.Entries.Single(e=>e.BranchId==Id);
                earlier=entry.PreludeScript!=Item.Detail.Script;
                via=page.Catalog.Romance.Characters.Single(c=>c.Id==entry.CharacterId).Name;
            }
            else if(route!=null && choices.Count(p=>p.Title==Title)>1)via=page.Routes.ViaCaption(route);
            return (earlier?"先从「":"从「")+name+"」起"+(via.Length==0?"":" · "+via);
        }
        // 仅共用起点标题。每一行仍指向原 JournalPath，不合并来路，不从文案推断脚本。
        public static string SharedOrigin(BeaconBrowserModel page,IReadOnlyList<JournalPath> choices)
        {
            if(page?.Routes==null || choices==null || choices.Count<2)return "";
            var first=choices[0];
            if(first.Kind!=JournalStart.ChapterRoute && first.Kind!=JournalStart.DetailRoute)return "";
            // 隐去的是目标片段的结局，不能据此误隐藏原来已可见的公共起点。
            // 起点自身如经改名则保留逐行展示，绝不用剧透题名补标题。
            var route=page.Routes.Find(first.Id,page.Catalog.Build);
            if(route==null || first.Title!=route.Title)return "";
            var labels=new HashSet<string>(StringComparer.Ordinal);
            foreach(var choice in choices)
            {
                if(choice.Item!=first.Item || choice.Kind!=first.Kind || choice.Title!=first.Title)return "";
                var other=page.Routes.Find(choice.Id,page.Catalog.Build);
                if(other==null || other.Title!=route.Title || other.Mission!=route.Mission || other.Script!=route.Script ||
                   other.ScriptHash!=route.ScriptHash || !labels.Add(page.Routes.ViaCaption(other)))return "";
            }
            bool earlier=first.Kind==JournalStart.ChapterRoute || route.Script!=first.Item.Detail.Script;
            return (earlier?"先从「":"从「")+first.Title+"」起";
        }

        public string ChoiceLabel(BeaconBrowserModel page,IReadOnlyList<JournalPath> choices,string sharedOrigin)=>
            string.IsNullOrEmpty(sharedOrigin)?Caption(page,choices):page.Routes.ViaCaption(page.Routes.Find(Id,page.Catalog.Build));

        internal JournalPath(JournalItem item,JournalStart kind,string id,string title)
        {Item=item;Kind=kind;Id=id;Title=title;}
    }

    public sealed partial class StoryJournal
    {
        public static bool Supports(string build)=>build==StoryJournalKeys.Build;
        private readonly BeaconCatalog catalog;
        private readonly HashSet<string> history;
        public IReadOnlyList<JournalItem> Items {get;}
        public StoryJournal(BeaconCatalog source,IEnumerable<string> universeLines,
            JournalWorld world=null)
        {
            catalog=source??throw new ArgumentNullException(nameof(source));
            if(!Supports(catalog.Build))throw new InvalidDataException("剧情索引版本不符");
            history=Snapshot(universeLines);
            var map=StoryJournalKeys.Rows.ToDictionary(k=>k.Id,StringComparer.Ordinal);
            var rows=new List<JournalItem>();
            foreach(var chapter in catalog.Events)
                foreach(var detail in chapter.Details)
                {
                    if(!map.TryGetValue(detail.Id,out var keys))throw new InvalidDataException("细目未登记或重复");
                    rows.Add(new JournalItem(chapter,detail,keys,history,world));
                    map.Remove(detail.Id);
                }
            if(map.Count!=0)throw new InvalidDataException("细目缺失");
            Items=rows.AsReadOnly();
        }
        private static HashSet<string> Snapshot(IEnumerable<string> keys)=>
            keys==null?null:new HashSet<string>(keys.Where(k=>!string.IsNullOrEmpty(k)),StringComparer.Ordinal);

        public IEnumerable<JournalItem> Find(JournalFilter filter=JournalFilter.All,string query="",string chapterId=null)
        {
            var terms=new StoryQuery(query);
            bool all=string.IsNullOrWhiteSpace(query);
            foreach(var row in Items)
            {
                if(chapterId!=null && row.Chapter.Id!=chapterId || !row.Matches(filter))continue;
                if(all || terms.Match(StoryQuery.Fold(row.Chapter.Title),StoryQuery.Fold(row.Chapter.OriginalTitle),StoryQuery.Fold(row.Chapter.Place),"")>=0 ||
                    terms.Match(StoryQuery.Fold(row.BrowseTitle),StoryQuery.Words(StoryTerms.DetailTitles(row)),
                    StoryQuery.Words(StoryTerms.DetailWords(catalog,row)),StoryQuery.Words(new[]{
                        StoryTerms.Setting(catalog,row.Chapter),row.Chapter.Place,row.Chapter.TimeLabel}))>=0)
                    yield return row;
            }
        }

        // 时间链只列原版已登记的节点，间接项单列可玩的前驱，绝不虚构任务或默认选择来路。
        public IReadOnlyList<RouteJumpEntry> TimelineStarts(BeaconBrowserModel page,string mission)
        {
            if(page==null || page.Catalog!=catalog || page.Closed || page.Draft!=null || page.ConditionsOpen ||
               !page.RoutesAvailable || page.Chart==null)return Array.Empty<RouteJumpEntry>();
            var node=page.Chart.Find(mission);
            if(node==null)return Array.Empty<RouteJumpEntry>();
            var ids=node.Routes.Count>0?node.Routes.AsEnumerable():
                page.Chart.PlayablePredecessors(mission).SelectMany(n=>n.Routes);
            return ids.Distinct().Select(id=>page.Routes.Find(id,catalog.Build)).Where(r=>r!=null && !r.SideStory).ToArray();
        }
        public bool SelectTimeline(BeaconBrowserModel page,string mission,string routeId)
        {
            if(!TimelineStarts(page,mission).Any(r=>r.Id==routeId))return false;
            return page.BrowseRoutes() && page.Select(routeId);
        }

        // 同名事件可归入不同人物。同一分支也可能横跨数章，三者必须一同命中。
        public bool SelectRelationship(BeaconBrowserModel page,string character,string branch,string chapter)
        {
            if(page==null || page.Catalog!=catalog || page.Closed || page.Draft!=null || page.ConditionsOpen ||
               string.IsNullOrEmpty(character) || string.IsNullOrEmpty(branch) || string.IsNullOrEmpty(chapter))return false;
            bool LocateBranch(BeaconBrowserModel m)=>m.Browse(true,character) && m.SelectBranch(branch) &&
                m.SelectedBranch?.IncludesEvent(chapter)==true && m.Select(chapter) &&
                m.Browse(false,"",true) && m.SelectedBranch?.Id==branch && m.SelectedId==chapter;
            var preview=new BeaconBrowserModel(catalog,page.AllowedEntryMode,page.Routes);
            return LocateBranch(preview) && LocateBranch(page);
        }

        private bool Ready(BeaconBrowserModel page,JournalItem row)=>
            page!=null && page.Catalog==catalog && !page.Closed && !page.ConditionsOpen && page.Draft==null &&
            row!=null && Items.Contains(row);

        public bool Locate(BeaconBrowserModel page,JournalItem row)
        {
            if(!Ready(page,row) || !page.Browse(false) || !page.Select(row.Chapter.Id))return false;
            return page.Expanded(row.Detail.Id) || page.ToggleDetail(row.Detail.Id);
        }

        // 用独立的浏览模型计算选择，不挪动当前页面，也不执行选项或前情调整。
        public IReadOnlyList<JournalPath> Paths(BeaconBrowserModel page,JournalItem row)
        {
            if(!Ready(page,row) || !page.RoutesAvailable)return Array.Empty<JournalPath>();
            var preview=new BeaconBrowserModel(catalog,page.AllowedEntryMode,page.Routes,page.AllowedEntryMode==EntryMode.NewRole);
            preview.SetSpoilers(page.ShowSpoilers);
            if(!Locate(preview,row))return Array.Empty<JournalPath>();
            var paths=new List<JournalPath>();
            foreach(var branch in preview.BranchesToDetail(row.Detail))
                paths.Add(new JournalPath(row,JournalStart.Romance,branch.BranchId,branch.EntryTitle));
            // 上元出游是已实测的小梅遇伏前段。采用原入口，是否同行、掷骰和回答仍由原版决定。
            if(row.Detail.Id=="mei-poison-separation" && row.Chapter.Id=="woyungang-lantern" &&
                preview.AllowedEntryMode!=EntryMode.NewRole)
            {
                var lead=row.Chapter.Details.Single(d=>d.Id=="lantern-xiang-company");
                var branch=preview.BranchesToDetail(lead).SingleOrDefault(b=>b.BranchId=="xiang-lantern-company");
                if(branch!=null)paths.Add(new JournalPath(row,JournalStart.Romance,branch.BranchId,branch.EntryTitle));
            }
            foreach(var route in preview.RoutesToDetail(row.Detail))
                paths.Add(new JournalPath(row,JournalStart.DetailRoute,route.Id,route.Title));
            var direct=MenuEntryRegistry.Current.Find(row.Chapter.Id,catalog.Build);
            if(direct!=null && !preview.HasEventRouteChoices && direct.Script==row.Detail.Script &&
                string.Equals(direct.ScriptHash,row.Detail.SourceHash,StringComparison.OrdinalIgnoreCase))
                paths.Add(new JournalPath(row,JournalStart.Direct,row.Chapter.Id,direct.Title));
            if(paths.Count==0)
            {
                // 只借用同脚本、同摘要的锚点。只有章节而无细目锚点时留在详情，不推测支线。
                bool Anchor(string name,string hash)=>row.Detail.AnchorScript==name &&
                    string.Equals(row.Detail.AnchorScriptHash,hash,StringComparison.OrdinalIgnoreCase);
                foreach(var route in preview.SelectedEventRoutes.Where(r=>Anchor(r.Script,r.ScriptHash)))
                    paths.Add(new JournalPath(row,JournalStart.ChapterRoute,route.Id,route.Title));
                if(direct!=null && !preview.HasEventRouteChoices && Anchor(direct.Script,direct.ScriptHash))
                    paths.Add(new JournalPath(row,JournalStart.Chapter,row.Chapter.Id,direct.Title));
            }
            return paths.AsReadOnly();
        }

        // 返回核对页所需的选中状态。预览、原版条件复查和最终确认仍走原执行端。
        public bool SelectPath(BeaconBrowserModel page,JournalPath path)
        {
            if(path==null || !Paths(page,path.Item).Any(p=>p.Kind==path.Kind && p.Id==path.Id))return false;
            if(!Locate(page,path.Item))return false;
            switch(path.Kind)
            {
                case JournalStart.DetailRoute:return page.OpenEventRoute(path.Id,path.Item.Detail);
                case JournalStart.ChapterRoute:return page.OpenEventRoute(path.Id);
                case JournalStart.Romance:
                    var lead=path.Item.Detail.Id=="mei-poison-separation"
                        ?path.Item.Chapter.Details.Single(d=>d.Id=="lantern-xiang-company"):path.Item.Detail;
                    return (page.Expanded(lead.Id) || page.ToggleDetail(lead.Id)) && page.OpenDetailBranch(lead,path.Id);
                case JournalStart.Direct:
                case JournalStart.Chapter:return page.SelectedId==path.Id;
                default:return false;
            }
        }
    }
}
