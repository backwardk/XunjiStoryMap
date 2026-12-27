using System;
using System.Linq;
using System.Collections.Generic;
namespace Xunji.Product
{
    // 页面状态与运行权限分离。过期草稿/关闭页面不允许继续改变选择。
    public sealed partial class BeaconBrowserModel
    {
        public readonly BeaconCatalog Catalog;
        public readonly EntryMode? AllowedEntryMode;
        public string Query {get;private set;}="";
        public int Year {get;private set;}
        public bool CriticalOnly {get;private set;}
        public bool RomanceMode {get;private set;}
        public string CharacterId {get;private set;}="";
        public RomanceCharacter Character=>RomanceMode?Catalog.Romance.Characters.FirstOrDefault(c=>c.Id==CharacterId):null;
        public bool OtherDetailsOpen {get;private set;}
        public bool ShowSpoilers {get;private set;}
        // 只留本次开卷已见的细目 ID。局部展开不反写经历，也不令搜索结果换行。
        private readonly HashSet<string> experienced=new HashSet<string>(StringComparer.Ordinal);
        public void SetExperiencedDetails(IEnumerable<string> ids)
        {
            experienced.Clear();
            if(ids!=null)experienced.UnionWith(ids);
        }
        public string BrowseTitle(BeaconDetail detail)=>detail.DisplayTitle(experienced.Contains(detail.Id));
        public string DetailTitle(BeaconDetail detail)=>ShowSpoilers?detail.Title:BrowseTitle(detail);
        public bool ConditionsOpen {get;private set;}
        public bool Closed {get;private set;}
        public BeaconEvent Selected {get;private set;}
        // 标题仅在宿主接通新人物时开放主线。
        public readonly RouteJumpRegistry Routes;
        private readonly bool newCharacterRoutes;
        public bool RoutesAvailable=>Routes!=null && Routes.Build==Catalog.Build && (AllowedEntryMode!=EntryMode.NewRole || newCharacterRoutes);
        // 当前大事件可转去的主线来路；查不到的不列出，不替玩家默选。
        public RouteJumpEntry[] SelectedEventRoutes
        {
            get
            {
                if(!RoutesAvailable || RouteMode || Selected==null)return Array.Empty<RouteJumpEntry>();
                var routes=MenuEntryRegistry.Current.RoutesFor(Selected.Id).Select(id=>Routes.Find(id,Catalog.Build)).Where(route=>route!=null);
                if(SelectedBranch==null)return RouteLookup.Prioritize(this,routes);
                var leadIns=Selected.Details.Where(d=>d.LeadInRoute!=null && SelectedBranch.IncludesDetail(Selected.Id,d.Id))
                    .SelectMany(ChapterStarts);
                return routes.Concat(leadIns).Distinct().OrderByDescending(IsBranchRoute).ToArray();
            }
        }
        public bool IsBranchRoute(RouteJumpEntry route)=>SelectedBranch?.Targets.FirstOrDefault(t=>t.EventId==Selected?.Id)?.Details
            .Any(d=>d.Script==route.Script && string.Equals(d.SourceHash,route.ScriptHash,StringComparison.OrdinalIgnoreCase) ||
                Selected.Details.Any(detail=>detail.Id==d.Id && (AtAnchor(detail,route) ||
                    detail.LeadInRoute==route.Id && IsChapterRoute(route) || IsPreparation(detail,route))))==true;
        // 已邀约可直接动身；尚未邀约可回到前一章。只接受目录逐项核过的主线前驱。
        private bool IsPreparation(BeaconDetail detail,RouteJumpEntry route)
        {
            if(route==null || route.Id!=detail.PreparationRoute || route.SideStory ||
                !string.Equals(route.ScriptHash,detail.PreparationScriptHash,StringComparison.OrdinalIgnoreCase))return false;
            var next=Routes.Find(detail.LeadInRoute,Catalog.Build);
            return next!=null && !next.SideStory && next.Via==route.Mission && IsChapterRoute(next);
        }
        private IEnumerable<RouteJumpEntry> ChapterStarts(BeaconDetail detail)
        {
            var next=Routes.Find(detail.LeadInRoute,Catalog.Build);
            if(next==null || !IsChapterRoute(next))yield break;
            yield return next;
            if(detail.PreparationRoute==null)yield break;
            var earlier=Routes.Find(detail.PreparationRoute,Catalog.Build);
            if(IsPreparation(detail,earlier))yield return earlier;
        }
        private static bool AtAnchor(BeaconDetail detail,RouteJumpEntry route)=>route.Mission==detail.AnchorMission &&
            route.Script==detail.AnchorScript && string.Equals(route.ScriptHash,detail.AnchorScriptHash,StringComparison.OrdinalIgnoreCase);
        private bool IsChapterRoute(RouteJumpEntry route)
        {
            var menu=MenuEntryRegistry.Current;
            var opening=menu.Find(Selected.Id,Catalog.Build);
            return menu.RoutesFor(Selected.Id).Contains(route.Id) ||
                opening!=null && opening.Script==route.Script && string.Equals(opening.ScriptHash,route.ScriptHash,StringComparison.OrdinalIgnoreCase) ||
                Selected.Details.Any(detail=>AtAnchor(detail,route));
        }
        public bool RouteMode {get;private set;}
        private bool sideFromEvent;
        private EventPage eventSource;
        public BeaconDetail RouteDestination
        {
            get
            {
                var detail=eventSource?.Detail;
                if(!RouteMode || SelectedRoute==null || detail==null || detail.Script==SelectedRoute.Script)return null;
                if(ZhuLastStand.KeepsTarget(detail,SelectedRoute))return detail;
                return detail.LeadInRoute==SelectedRoute.Id || detail.PreparationRoute==SelectedRoute.Id ||
                    detail.LeadInRoute==null && AtAnchor(detail,SelectedRoute)?detail:null;
            }
        }
        // 过年这段家会在别的时日也能看。只有专程请行或抽签时，才核对原版的当旬条件。
        public bool StudyRequest
        {
            get
            {
                if(SelectedRoute?.Mission!="M2005_01")return false;
                var id=RouteDestination?.Id;
                return id=="study-apply" || id=="study-school-draw";
            }
        }
        public string StudyDateIssue(int? today)=>StudyRequest?StudyDeparture.DateIssue(today):null;
        public string NewRoleIssue=>SeekingZhuLastStand?ZhuLastStand.NeedsSave:
            SeekingYeAid?YeHealing.NeedsSave:
            FarewellDetail==KongtongFarewell.Teacher?"须读已拜夏侯兰为师的存档。":
            StudyDateIssue(null)??(RouteMode?SelectedRoute?.NewRoleUnavailable:null);
        public bool CanReturnToPage=>eventSource!=null && !Closed && Draft==null && !ConditionsOpen && !ChartOpen;

        // 只记册页浏览位置。出发设定、前情选择和游戏状态都不随返回恢复。
        private sealed class EventPage
        {
            internal readonly EventPage Previous;
            internal readonly BeaconEvent Event;
            internal readonly BeaconDetail Detail;
            internal readonly RomanceBranch Branch;
            internal readonly bool Romance,Critical,OtherDetails;
            internal readonly int Year;
            internal readonly string Character,Query;
            internal readonly string[] Expanded;
            internal EventPage(BeaconBrowserModel page,BeaconDetail detail=null)
            {
                Previous=page.eventSource;Event=page.Selected;Detail=detail;Branch=page.SelectedBranch;Romance=page.RomanceMode;Character=page.CharacterId;
                Query=page.Query;Year=page.Year;Critical=page.CriticalOnly;OtherDetails=page.OtherDetailsOpen;
                Expanded=page.expanded.ToArray();
            }
        }
        public bool OpenEventRoute(string id,BeaconDetail detail=null)
        {
            if(Closed || Draft!=null || ConditionsOpen || RouteMode || ReadingMode || Selected==null)return false;
            if(detail!=null && !Expanded(detail.Id))return false;
            var offered=detail!=null?RoutesToDetail(detail):
                SelectedBranchContext==null?SelectedEventRoutes:Array.Empty<RouteJumpEntry>();
            if(!offered.Any(r=>r.Id==id))return false;
            var origin=new EventPage(this,detail);
            if(!Select(id))return false;
            eventSource=origin;
            return true;
        }
        public void ForgetPageHistory(){eventSource=null;}
        public bool ReturnToPage()
        {
            if(!CanReturnToPage)return false;
            var origin=eventSource;eventSource=origin.Previous;
            RouteMode=false;sideFromEvent=false;SelectedRoute=null;Selected=origin.Event;
            RomanceMode=origin.Romance;CharacterId=origin.Character;SelectedBranch=origin.Branch;BranchPremise=null;
            Query=origin.Query;Year=origin.Year;CriticalOnly=origin.Critical;OtherDetailsOpen=origin.OtherDetails;
            expanded.Clear();expanded.UnionWith(origin.Expanded);
            return true;
        }
        public bool ShowRouteIndex=>RouteMode && !sideFromEvent;
        public bool HasEventRouteChoices=>!ReadingMode && SelectedBranchContext==null &&
            (SelectedEventRoutes.Length>0 || SelectedBranch!=null && !RomanceMode && !RouteMode &&
             PrimaryDetails.Any(detail=>RoutesToDetail(detail).Length>0));
        public RouteJumpEntry[] RoutesToDetail(BeaconDetail detail)
        {
            if(!RoutesAvailable || RouteMode || RomanceMode || detail==null || Selected==null ||
                !Selected.Details.Contains(detail) || SelectedBranch!=null &&
                (SelectedBranchContext!=null && SelectedBranch.Id!="ye-valley-journey" || !SelectedBranch.IncludesDetail(Selected.Id,detail.Id)))return Array.Empty<RouteJumpEntry>();
            var menu=MenuEntryRegistry.Current;
            var listed=menu.RoutesFor(Selected.Id);
            // 西武林盟各派回信没有单列任务锚点。只借本章同一篇原文的开场，前夜的两路分别保留。
            if(detail.AnchorMission==null && detail.LeadInRoute==null)
            {
                if(detail.BranchLeadDetail!=null)return Array.Empty<RouteJumpEntry>();
                return Routes.Entries.Where(r=>listed.Contains(r.Id) && r.Script==detail.Script &&
                    string.Equals(r.ScriptHash,detail.SourceHash,StringComparison.OrdinalIgnoreCase) &&
                    (SelectedBranch==null || IsBranchRoute(r))).ToArray();
            }
            if(detail.PreparationRoute!=null)return ChapterStarts(detail).ToArray();
            var opening=menu.Find(Selected.Id,Catalog.Build);
            bool chapterOpensAnchor=opening!=null && opening.Script==detail.AnchorScript &&
                string.Equals(opening.ScriptHash,detail.AnchorScriptHash,StringComparison.OrdinalIgnoreCase);
            // 搜索会直接滚到细目，章首来路可能已在屏幕外。只重用本章登记、原文相同的开场。
            if(opening==null && detail.LeadInRoute==null && detail.Script==detail.AnchorScript &&
               string.Equals(detail.SourceHash,detail.AnchorScriptHash,StringComparison.OrdinalIgnoreCase))
            {
                var starts=Routes.Entries.Where(r=>listed.Contains(r.Id) && AtAnchor(detail,r) &&
                    (SelectedBranch==null || IsBranchRoute(r))).ToArray();
                if(starts.Length>0)return starts;
            }
            // 练武场的章节入口沿用本局。若同一开场另有登记过的前情，展开细目时让玩家自行选定。
            if(chapterOpensAnchor && SelectedBranch==null && detail.LeadInRoute==null && detail.Script==detail.AnchorScript)
            {
                var variants=Routes.Entries.Where(r=>AtAnchor(detail,r) && !listed.Contains(r.Id)).ToArray();
                if(variants.Any(r=>r.Flags.Count>0 && r.CustomPremise.Length>0) && variants.Any(r=>r.Flags.Count==0))
                    return variants.OrderBy(r=>r.Flags.Count>0).ToArray();
            }
            // 相关细目可以共用前面的出发点；只有本篇已登记或原文摘要相合的来路才能显示。
            // 小梅送行与邀去襄阳相隔一程。人物页也须记住这次点的是送行。
            bool sendoff=SelectedBranch?.Id=="mei-xiangyang-journey" && detail.Id==KongtongFarewell.Mei;
            bool hasChapterPath=(SelectedBranch==null || sendoff) && detail.LeadInRoute==null && detail.AnchorScript!=detail.Script;
            return Routes.Entries.Where(route=>route.Id==detail.LeadInRoute
                ? IsChapterRoute(route)
                : AtAnchor(detail,route) && (hasChapterPath || !chapterOpensAnchor && !listed.Contains(route.Id))).ToArray();
        }
        public RouteJumpEntry SelectedRoute {get;private set;}
        public string SelectedId=>RouteMode?SelectedRoute?.Id:Selected?.Id;
        public CharacterDraft Draft {get;private set;}
        // 流程图：进入方案可用、内嵌布局读得出且与登记一一对上才显示；读不出只记原因，列表照常可用。
        private readonly Func<RouteChart> chartSource;private RouteChart chart;private bool chartRead;
        public string ChartIssue {get;private set;}
        public RouteChart Chart
        {
            get
            {
                if(!chartRead && RoutesAvailable)
                {chartRead=true;try{var value=chartSource();value.RequireMatches(Routes);chart=value;}catch(Exception error){ChartIssue=error.Message;}}
                return chart;
            }
        }
        public bool ChartOpen {get;private set;}
        private readonly HashSet<string> expanded=new HashSet<string>(StringComparer.Ordinal);
        public BeaconBrowserModel(BeaconCatalog catalog,EntryMode? allowedEntryMode=null,RouteJumpRegistry routes=null,Func<RouteChart> chart=null,Func<RomanceBranchRegistry> branches=null)
            :this(catalog,allowedEntryMode,routes,chart,branches,null){}
        public BeaconBrowserModel(BeaconCatalog catalog,EntryMode? allowedEntryMode,RouteJumpRegistry routes,bool newCharacterRoutes)
            :this(catalog,allowedEntryMode,routes){this.newCharacterRoutes=newCharacterRoutes;}
        public BeaconBrowserModel(BeaconCatalog catalog,EntryMode? allowedEntryMode,RouteJumpRegistry routes,Func<RouteChart> chart,Func<RomanceBranchRegistry> branches,Func<PendingReadingRegistry> readings)
        {Catalog=catalog??throw new ArgumentNullException(nameof(catalog));if(allowedEntryMode.HasValue && !Enum.IsDefined(typeof(EntryMode),allowedEntryMode.Value))throw new ArgumentException("宿主入口模式无效");AllowedEntryMode=allowedEntryMode;Selected=catalog.Events[0];Routes=routes;chartSource=chart??(()=>RouteChart.Current);branchSource=branches??(()=>RomanceBranchRegistry.Current);readingSource=readings??(()=>PendingReadingRegistry.Current);}
        private bool InCategory(BeaconEvent entry)=>!RomanceMode || (Catalog.Romance.Contains(entry.Id,CharacterId) || ReadingIncludes(entry.Id)) && (SelectedBranch==null || SelectedBranch.IncludesEvent(entry.Id));
        public BeaconEvent[] Visible=>ReadingMode?VisibleReadingEvents():RouteLookup.IncludeSideRoutes(this,Catalog.Filter(RomanceMode && SelectedBranch!=null && SelectedBranch.Title.IndexOf(Query,StringComparison.OrdinalIgnoreCase)>=0?"":Query,Year,CriticalOnly,CharacterId,BrowseTitle).Where(InCategory).ToArray());
        public int[] Years=>ShowRouteIndex?Routes.Entries.Where(e=>!e.SideStory).Select(e=>e.Year).Distinct().OrderBy(y=>y).ToArray():
            Catalog.Events.Where(InCategory).SelectMany(e=>e.Years).Distinct().OrderBy(y=>y).ToArray();
        // 一个节点按来路有几个方案；列表按流程图顺序，每个节点只列一次，选中时默认第一条来路。
        // 支线开场只从大事件详情进入，不进主线列表。
        public RouteJumpEntry[] VisibleRoutes
        {
            get
            {
                if(!RouteMode)return Array.Empty<RouteJumpEntry>();
                var nodes=Routes.Entries.Where(r=>!r.SideStory && (Year==0 || r.Year==Year)).GroupBy(r=>r.Mission).ToArray();
                var terms=BeaconCatalog.QueryTerms(Query);
                if(terms.Length==0)return nodes.Select(node=>node.First()).ToArray();
                var exact=nodes.Select(node=>node.First()).Where(r=>r.Title==Query || string.Equals(r.Mission,Query,StringComparison.OrdinalIgnoreCase)).ToArray();
                if(exact.Length>0)return exact;
                return nodes.Where(node=>node.Any(route=>RouteLookup.Matches(Routes,Chart,route,terms)))
                    .Select(node=>node.First()).ToArray();
            }
        }
        // 左栏一行代表一项任务。重选当前行时，保留玩家已挑好的来路。
        public bool SelectListedRoute(string mission)
        {
            if(!ShowRouteIndex || Closed || Draft!=null)return false;
            var listed=VisibleRoutes.FirstOrDefault(route=>route.Mission==mission);
            if(listed==null)return false;
            return Select(SelectedRoute?.Mission==mission?SelectedRoute.Id:listed.Id);
        }
        public RouteJumpEntry[] RouteVariants=>SelectedRoute==null?new RouteJumpEntry[0]:Routes.Entries.Where(e=>e.Mission==SelectedRoute.Mission).ToArray();
        public bool BrowseRoutes()
        {
            if(Closed || Draft!=null || !RoutesAvailable)return false;
            eventSource=null;sideFromEvent=false;
            RouteMode=true;RomanceMode=false;CharacterId="";SelectedBranch=null;BranchPremise=null;Query="";Year=0;CriticalOnly=false;ConditionsOpen=false;OtherDetailsOpen=false;expanded.Clear();
            var visible=VisibleRoutes;if(SelectedRoute==null || !visible.Any(e=>e.Mission==SelectedRoute.Mission))SelectedRoute=visible.FirstOrDefault();return true;
        }
        public string BranchFocusDetailId=>SelectedBranch?.Targets.FirstOrDefault(t=>t.EventId==Selected?.Id)?.Details.FirstOrDefault()?.Id;
        public BeaconDetail[] PrimaryDetails=>Selected==null?new BeaconDetail[0]:Selected.Details.Where(d=>!RomanceMode || (SelectedBranch!=null?SelectedBranch.IncludesDetail(Selected.Id,d.Id):ReadingIncludesDetail(d.Id) || Catalog.Romance.ForEvent(Selected.Id,CharacterId).Any(l=>l.Evidence.Any(e=>e.Detail==d)))).ToArray();
        public BeaconDetail[] OtherDetails=>Selected==null?new BeaconDetail[0]:Selected.Details.Except(PrimaryDetails).ToArray();
        public bool ToggleOtherDetails()
        {
            if(Closed || Draft!=null || !RomanceMode || OtherDetails.Length==0)return false;
            OtherDetailsOpen=!OtherDetailsOpen;if(!OtherDetailsOpen)foreach(var detail in OtherDetails)expanded.Remove(detail.Id);return true;
        }
        public bool OpenRelatedCharacter(string id)
        {
            if(Closed || Selected==null || Draft!=null || ConditionsOpen || RomanceMode || RouteMode ||
               !Catalog.Romance.ForEvent(Selected.Id,id).Any(l=>l.Character.Id==id && l.CanShowName(ShowSpoilers)))return false;
            var origin=new EventPage(this);
            if(!Browse(true,id))return false;
            eventSource=origin;
            return true;
        }
        public bool Browse(bool romance,string characterId="",bool keepEventBranch=false)
        {
            characterId=characterId??"";
            if(Closed || Draft!=null || !romance && characterId.Length>0 || romance && Catalog.Romance.Characters.Count==0 ||
                characterId.Length>0 && !Catalog.Romance.Characters.Any(c=>c.Id==characterId))return false;
            var origin=keepEventBranch && RomanceMode && !romance && Selected!=null?new EventPage(this):null;
            if (!(keepEventBranch && RomanceMode && !romance && Selected!=null && SelectedBranch?.IncludesEvent(Selected.Id)==true)) SelectedBranch=null;
            eventSource=origin;sideFromEvent=false;
            RouteMode=false;ChartOpen=false;RomanceMode=romance;CharacterId=characterId;BranchPremise=null;Query="";Year=0;CriticalOnly=false;ConditionsOpen=false;OtherDetailsOpen=false;expanded.Clear();
            var visible=Visible;if(Selected==null || !visible.Contains(Selected))Selected=visible.FirstOrDefault();
            FocusBranchDetails();return true;
        }
        public BeaconDetail[] SearchDetails(BeaconEvent entry)
        {
            if(entry==null || Query.Length==0 || RouteMode || ReadingMode)return Array.Empty<BeaconDetail>();
            if(RomanceMode && SelectedBranch!=null && SelectedBranch.Title.IndexOf(Query,StringComparison.OrdinalIgnoreCase)>=0)
                return Array.Empty<BeaconDetail>();
            var hits=Catalog.FindDetails(entry,Query,CharacterId,BrowseTitle);
            if(SelectedBranch!=null && (RomanceMode || entry==Selected))
                return hits.Where(d=>SelectedBranch.IncludesDetail(entry.Id,d.Id)).ToArray();
            if(!RomanceMode)return hits;
            var links=Catalog.Romance.ForEvent(entry.Id,CharacterId);
            return hits.Where(d=>links.Any(l=>l.Evidence.Any(e=>e.Detail==d))).ToArray();
        }
        public string SingleSearchDetailId
        {
            get{var hits=SearchDetails(Selected);return hits.Length==1?hits[0].Id:null;}
        }
        public bool SelectSearchDetail(string eventId,string detailId)
        {
            if(Closed || Draft!=null || ConditionsOpen || RouteMode)return false;
            var entry=Visible.FirstOrDefault(e=>e.Id==eventId);
            if(!SearchDetails(entry).Any(d=>d.Id==detailId) || !Select(eventId))return false;
            expanded.Add(detailId);
            return true;
        }
        private void ExpandSelectedDetails()
        {
            expanded.Clear();
            FocusBranchDetails();
            var single=SingleSearchDetailId;
            if(single!=null)expanded.Add(single);
        }
        public bool Filter(string query,int year,bool criticalOnly)
        {
            if(Closed || Draft!=null || year!=0 && !Years.Contains(year))return false;
            eventSource=null;
            if(sideFromEvent){sideFromEvent=false;RouteMode=false;}
            Query=(query??"").Trim();if(Query.Length>120)Query=Query.Substring(0,120);Year=year;CriticalOnly=criticalOnly && !RouteMode;
            if(RouteMode){var routes=VisibleRoutes;if(SelectedRoute==null || !routes.Any(e=>e.Mission==SelectedRoute.Mission))SelectedRoute=routes.FirstOrDefault();return true;}
            var visible=Visible;if(Selected==null || !visible.Contains(Selected)){Selected=visible.FirstOrDefault();if(!RomanceMode)SelectedBranch=null;}OtherDetailsOpen=false;ExpandSelectedDetails();return true;
        }
        public bool Select(string id)
        {
            if(Closed || Draft!=null)return false;
            if(RouteJumpRegistry.IsRoute(id))
            {
                var route=RoutesAvailable?Routes.Find(id,Catalog.Build):null;if(route==null)return false;
                if(SelectedRoute?.Mission!=route.Mission)eventSource=null;
                bool linkedSide=route.SideStory && !RomanceMode && Selected!=null && !ShowRouteIndex &&
                    (sideFromEvent && SelectedRoute?.Mission==route.Mission || MenuEntryRegistry.Current.RoutesFor(Selected.Id).Contains(route.Id) ||
                     Selected.Details.Any(detail=>RoutesToDetail(detail).Contains(route)));
                if(!RouteMode && !linkedSide)BrowseRoutes();
                if(linkedSide){SelectedBranch=null;BranchPremise=null;}
                RouteMode=true;sideFromEvent=linkedSide;SelectedRoute=route;ConditionsOpen=false;return true;
            }
            if(ShowRouteIndex)return false;
            var found=Visible.FirstOrDefault(e=>e.Id==id);if(found==null)return false;
            // 从篇内点人物后，左右翻阅她的其他篇章仍应能退回最初的篇章。
            if(RouteMode || found!=Selected && !(RomanceMode && eventSource?.Romance==false))eventSource=null;
            RouteMode=false;sideFromEvent=false;
            if(!RomanceMode && found!=Selected)SelectedBranch=null;
            Selected=found;ConditionsOpen=false;OtherDetailsOpen=false;ExpandSelectedDetails();return true;
        }
        public bool OpenChart()
        {if(Closed || Draft!=null || !ShowRouteIndex || Chart==null)return false;eventSource=null;ChartOpen=true;ConditionsOpen=false;return true;}
        public void CloseChart(){ChartOpen=false;}
        // 点图上的节点：只认能进入的节点，同一节点保留玩家选定的来路，其余节点按登记顺序展示；清掉筛选，免得选中的节点被筛掉。
        public bool SelectMission(string mission)
        {
            if(Closed || Draft!=null || !RouteMode || Chart==null)return false;
            var node=Chart.Find(mission);if(node==null || node.Routes.Count==0)return false;
            var id=SelectedRoute?.Mission==mission && node.Routes.Contains(SelectedRoute.Id)?SelectedRoute.Id:node.Routes[0];
            var route=Routes.Find(id,Catalog.Build);if(route==null)return false;
            eventSource=null;Query="";Year=0;SelectedRoute=route;ChartOpen=false;ConditionsOpen=false;return true;
        }
        public bool ToggleDetail(string id)
        {
            if(Closed || Draft!=null || Selected==null || !Selected.Details.Any(d=>d.Id==id))return false;
            if(!OtherDetailsOpen && !PrimaryDetails.Any(d=>d.Id==id))return false;
            if(!expanded.Add(id))expanded.Remove(id);return true;
        }
        public bool Expanded(string id)=>expanded.Contains(id);
        public void SetSpoilers(bool enabled){if(!Closed)ShowSpoilers=enabled;}
        public bool OpenConditions()
        {if(Closed || Draft!=null)return false;ConditionsOpen=true;return true;}
        public void CloseConditions(){ConditionsOpen=false;}
        public bool Preview(EntryMode mode)
        {
            if(Closed || Draft!=null || BranchEntryIssue!=null || AllowedEntryMode.HasValue && AllowedEntryMode.Value!=mode)return false;
            if(RouteMode?SelectedRoute==null || mode!=EntryMode.CurrentWorld && AllowedEntryMode!=EntryMode.NewRole:Selected==null)return false;
            bool needsSave=SelectedBranchContext!=null || StudyRequest;
            if(mode==EntryMode.NewRole && (needsSave || !string.IsNullOrEmpty(NewRoleIssue)))return false;
            Draft=new CharacterDraft(mode,AllowedEntryMode.HasValue || needsSave);
            BranchPremise=null;ChartOpen=false;ConditionsOpen=false;return true;
        }
        public void CancelDraft(){Draft?.Close();Draft=null;BranchPremise=null;}
        public void Close(){Closed=true;eventSource=null;CancelDraft();ChartOpen=false;ConditionsOpen=false;OtherDetailsOpen=false;SelectedBranch=null;expanded.Clear();}
    }
}
