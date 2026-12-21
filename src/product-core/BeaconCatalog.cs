using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
namespace Xunji.Product
{
    // 原生与浏览模型共享同一事件语义；此目录没有执行权限。
    public sealed class BeaconCatalog
    {
        public string Build {get;private set;}
        public string Release {get;private set;}
        public IReadOnlyList<BeaconEvent> Events {get;private set;}
        public BeaconRomance Romance {get;private set;}
        public IReadOnlyDictionary<string,string> AssemblyHashes {get;private set;}
        public IReadOnlyDictionary<string,string> AssemblyMvids {get;private set;}
        public bool CanExecute=>false;
        public bool Complete=>false;
        public static BeaconCatalog Read(byte[] bytes)
        {
            if(bytes==null || bytes.Length==0 || bytes.Length>1024*1024)throw new InvalidDataException("大事件目录大小无效");
            CatalogPacket packet;
            using(var stream=new MemoryStream(bytes))packet=(CatalogPacket)new DataContractJsonSerializer(typeof(CatalogPacket),new DataContractJsonSerializerSettings{UseSimpleDictionaryFormat=true,MaxItemsInObjectGraph=100000}).ReadObject(stream);
            if(packet==null || packet.Schema!=1 || packet.Scope!="native-beacon-candidate-catalog" || packet.NavigationAllowed || packet.RuntimeAcceptance || packet.CompleteCatalog ||
                string.IsNullOrEmpty(packet.Build) || packet.Build.Any(c=>c<'0'||c>'9') || string.IsNullOrWhiteSpace(packet.Release))throw new InvalidDataException("大事件目录身份或许可不符");
            if(packet.AssemblyHashes==null || packet.AssemblyHashes.Count!=3 || new[]{"Mortal.Core.dll","Mortal.Story.dll","Mortal.Free.dll"}.Any(k=>!packet.AssemblyHashes.ContainsKey(k) || !Hash(packet.AssemblyHashes[k])))throw new InvalidDataException("大事件程序集身份缺失");
            if(packet.AssemblyMvids==null || packet.AssemblyMvids.Count!=3 || packet.AssemblyHashes.Keys.Any(k=>!packet.AssemblyMvids.TryGetValue(k,out var id) || !Guid.TryParseExact(id,"D",out var guid) || guid==Guid.Empty))throw new InvalidDataException("程序集模块身份缺失");
            if(packet.Events==null || packet.Events.Length==0 || packet.Events.Length>1000)throw new InvalidDataException("大事件目录数量无效");
            var entries=packet.Events.Select(e=>new BeaconEvent(e)).OrderBy(e=>e.Order).ToArray();
            if(entries.Select(e=>e.Id).Distinct(StringComparer.Ordinal).Count()!=entries.Length || entries.SelectMany(e=>e.Details).Select(d=>d.Id).Distinct().Count()!=entries.Sum(e=>e.Details.Count))throw new InvalidDataException("事件或详情身份重复");
            return new BeaconCatalog{Build=packet.Build,Release=packet.Release,Events=Array.AsReadOnly(entries),
                Romance=new BeaconRomance(packet.Romance,entries),
                AssemblyHashes=new ReadOnlyDictionary<string,string>(new Dictionary<string,string>(packet.AssemblyHashes,StringComparer.Ordinal)),
                AssemblyMvids=new ReadOnlyDictionary<string,string>(new Dictionary<string,string>(packet.AssemblyMvids,StringComparer.Ordinal))};
        }
        public BeaconEvent[] Filter(string query="",int year=0,bool criticalOnly=false)=>Filter(query,year,criticalOnly,"");
        internal BeaconEvent[] Filter(string query,int year,bool criticalOnly,string characterId,Func<BeaconDetail,string> title=null)
        {
            var terms=QueryTerms(query);
            return Events.Where(e=>(year==0 || e.Years.Contains(year)) && (!criticalOnly || e.Importance!="normal"))
                .Where(e=>{
                    if(terms.Length==0)return true;
                    string chapter=e.SearchTitle+" "+e.Place+" "+e.Summary;
                    if(terms.All(t=>ContainsTerm(chapter,t) || Romance.ForEvent(e.Id).Any(l=>l.Character.Matches(t) && l.CanShowName(l.Character.Id==characterId))))return true;
                    return MatchingDetails(e,terms,characterId,title).Any();
                }).ToArray();
        }
        private static string DetailText(BeaconDetail detail)=>detail.SearchTitles(detail.Title)+" "+detail.PlayerNote+JianglingJourney.SearchWords(detail);
        private static bool ContainsTerm(string text,string term)=>text.IndexOf(term,StringComparison.OrdinalIgnoreCase)>=0;
        internal BeaconDetail[] FindDetails(BeaconEvent entry,string query,string characterId,Func<BeaconDetail,string> title=null)
        {
            var terms=QueryTerms(query);
            if(terms.Length==0)return Array.Empty<BeaconDetail>();
            var heading=entry.SearchTitle+" "+entry.Place;
            var links=Romance.ForEvent(entry.Id);
            // 只搜篇名、篇章地点或人物时，保留整篇；细目结果必须同时符合其余关键词。
            if(terms.All(t=>ContainsTerm(heading,t) || links.Any(l=>l.Character.Matches(t))))
                return Array.Empty<BeaconDetail>();
            return MatchingDetails(entry,terms,characterId,title).ToArray();
        }
        private IEnumerable<BeaconDetail> MatchingDetails(BeaconEvent entry,string[] terms,string characterId,Func<BeaconDetail,string> title)
        {
            string heading=entry.SearchTitle+" "+entry.Place;
            var links=Romance.ForEvent(entry.Id);
            return entry.Details.Where(d=>{
                var label=title?.Invoke(d)??d.DisplayTitle(false);
                // 未揭示的片段只搜可见题名，不能从旧题和完整攻略文字猜出结果。
                string text=label==d.Title?DetailText(d):label;
                return terms.Any(t=>ContainsTerm(text,t)) && terms.All(t=>ContainsTerm(heading,t) || ContainsTerm(text,t) ||
                    links.Any(l=>l.Character.Matches(t) && l.CanShowName(l.Character.Id==characterId,d)) ||
                    ContainsTerm(entry.Summary,t) && !links.Any(l=>l.Character.Matches(t)));
            });
        }
        internal static string[] QueryTerms(string query)=>(query??"").Split((char[])null,StringSplitOptions.RemoveEmptyEntries);
        internal static bool Hash(string value)=>value!=null && value.Length==64 && value.All(Uri.IsHexDigit);
        internal static string Text(string value,int limit=4096)
        {if(value==null || value.Length>limit)throw new InvalidDataException("目录文本缺失或过长");return value;}
    }
    public sealed class BeaconEvent
    {
        public readonly string Id,Title,Place,Summary,Landing,Importance,Impact;
        internal readonly string OriginalTitle;
        internal string SearchTitle=>OriginalTitle==Title?Title:Title+" "+OriginalTitle;
        public readonly IReadOnlyList<BeaconDetail> Details;
        public readonly IReadOnlyList<BeaconTime> Times;
        public readonly IReadOnlyList<string> Scripts;
        public readonly IReadOnlyDictionary<string,string> EntryScriptHashes;
        public readonly IReadOnlyList<int> Years;
        public int Order=>OrderInYear(Years[0]);
        // 只知年份的篇章排在该年有明确日期的篇章之后。
        public int OrderInYear(int year)=>Times.FirstOrDefault(t=>t.Year==year)?.Order??year*1000+999;
        public string TimeLabel {get;}
        public string PeriodLabel {get;}
        internal BeaconEvent(EventPacket value)
        {
            if(value==null || value.CanJump || value.RuntimeAcceptance || string.IsNullOrWhiteSpace(value.Id) || !new[]{"normal","route","ending"}.Contains(value.Importance))throw new InvalidDataException("事件身份或许可不符");
            Id=BeaconCatalog.Text(value.Id,128);
            OriginalTitle=BeaconCatalog.Text(value.Title,128);
            Title=Id switch
            {
                "rain-encounter"=>"山道初遇龙湘",
                "ye-tangmen"=>"叶家兄妹客居唐门",
                "kongtong-meizhu"=>"崆峒的小梅与小竹",
                "tangmen-study"=>"唐门留学与出走",
                _=>OriginalTitle
            };
            Place=BeaconCatalog.Text(value.Place,256);
            Summary=BeaconCatalog.Text(value.Summary);Landing=BeaconCatalog.Text(value.Landing);Importance=value.Importance;Impact=BeaconCatalog.Text(value.Impact);
            if(value.Tasks==null || value.Tasks.Length==0 || value.Tasks.Length>20 || value.Tasks.Any(t=>t==null || string.IsNullOrWhiteSpace(t.Script)))throw new InvalidDataException("事件入口任务缺失");
            Scripts=Array.AsReadOnly(value.Tasks.Select(t=>BeaconCatalog.Text(t.Script,128)).Distinct().ToArray());
            if(value.Tasks.Any(t=>!BeaconCatalog.Hash(t.ScriptHash)) || value.Tasks.GroupBy(t=>t.Script,StringComparer.Ordinal).Any(g=>g.Select(t=>t.ScriptHash.ToUpperInvariant()).Distinct().Count()!=1))throw new InvalidDataException("入口脚本摘要缺失或冲突");
            EntryScriptHashes=new ReadOnlyDictionary<string,string>(value.Tasks.GroupBy(t=>t.Script,StringComparer.Ordinal).ToDictionary(g=>g.Key,g=>g.First().ScriptHash,StringComparer.Ordinal));
            if(value.Details==null || value.Details.Length>200)throw new InvalidDataException("事件详情数量无效");
            Details=Array.AsReadOnly(value.Details.Select(d=>new BeaconDetail(d)).ToArray());
            foreach(var detail in Details.Where(d=>d.BranchLeadDetail!=null))
                if(detail.LeadInRoute!=null || !Details.Any(d=>d.Id==detail.BranchLeadDetail && d.BranchLeadDetail==null))
                    throw new InvalidDataException("前段须是本章另一项独立细目："+detail.Title);
            var dates=value.Tasks.Select(t=>new BeaconTime(t.SpecificTime)).ToList();
            if(value.PeriodYear!=0)
            {
                if(value.PeriodYear<1 || value.PeriodYear>99 || string.IsNullOrWhiteSpace(value.PeriodLabel))
                    throw new InvalidDataException("剧情年份缺少相应时段："+Title);
                dates.Clear();
            }
            // 同期插曲有自己的期限，不能据此把崆峒留学提前到第一年。
            var windows=Details.Where(d=>d.WindowStart!=null && d.Kind!="同期独立支线").ToArray();
            foreach(var detail in windows)
            {
                dates.Add(detail.WindowStart);
                // 跨年的连续时段在每年总览都能找到；当年从正月上旬算起。
                for(int year=detail.WindowStart.Year+1;year<=detail.WindowEnd.Year;year++)
                    dates.Add(new BeaconTime(new TimePacket{Year=year,Month=1,Stage=1}));
                dates.Add(detail.WindowEnd);
            }
            Times=Array.AsReadOnly(dates.GroupBy(t=>t.Order).Select(g=>g.First()).OrderBy(t=>t.Order).ToArray());
            var years=Times.Select(t=>t.Year).ToList();
            if(value.PeriodYear!=0)years.Add(value.PeriodYear);
            Years=Array.AsReadOnly(years.Distinct().OrderBy(year=>year).ToArray());
            // 含随校内活动触发的篇章，任务的固定日期只能说明其中几段。
            PeriodLabel=BeaconCatalog.Text(value.PeriodLabel??"",64);
            if(PeriodLabel.Length>0)
            {
                TimeLabel=PeriodLabel;
                return;
            }
            TimeLabel=windows.Length>0 && Times.Count>1?Times[0].Label+"至"+Times[Times.Count-1].Label:
                string.Join(" / ",Times.Select(t=>t.Label));
        }
    }
    public sealed class BeaconDetail
    {
        public readonly string Id,Title,Kind,Note,PlayerNote,Script,SourceHash,TimingNote;

        public readonly StorySynopsis Synopsis;
        // 同一细目的旧名只在不暴露分支时参与检索。定位始终使用 Id。
        private readonly string originalTitle;
        internal string SearchTitles(string label)=>label==Title && originalTitle!=Title?label+" "+originalTitle:label;

        // 未经历时保留有辨识度的短题，点开梗概才讲清来龙去脉。
        public string DisplayTitle(bool reveal)=>reveal?Title:Id switch
        {
            "mei-lone-return"=>"襄阳归途",
            "ye-qingcheng-rescue"=>"青城疗伤",
            "zhu-family-conflict"=>"郁家争执",
            "meizhu-island-ending"=>"江湖之外",
            "mei-poison-separation"=>"归途风波",
            "ye-treatment-road"=>"问诊之后",
            "ye-illness"=>"云裳病中",
            "ye-farewell"=>"云裳榻前",
            "ye-sword-parry"=>"栈道交锋",
            "ye-cliff"=>"栈道遇险",
            "ye-valley-rescue"=>"谷底疗伤",
            "ye-betrothal"=>"归山见家人",
            "mei-prison-reunion"=>"崆峒再会小梅",
            "zhu-prison-reunion"=>"崆峒再会小竹",
            "mei-rescue-failure"=>"救人遇险",
            "mei-rescue-turn"=>"掌派仙剑",
            "meizhu-vows"=>"崆峒席间",
            "snow-turning-point"=>"师父的嘱托",
            "snow-burial"=>"雪山临别",
            "snow-home-together"=>"雪山归途",
            "zhu-married-repair"=>"小竹的心事",
            "ye-war-fireworks"=>"山中烟火",
            "ye-sword-gift"=>"外堡旧屋",
            "ye-battle-ending"=>"堂中见云裳",
            "zhu-battle-loss"=>"与小竹并肩",
            "meishan-verdict"=>"眉山对谈",
            _=>Title
        };
        public readonly string AnchorMission,AnchorScript,AnchorScriptHash,LeadInRoute;
        public readonly string BranchLeadDetail;
        public readonly string PreparationRoute,PreparationScriptHash;
        internal readonly BeaconTime WindowStart,WindowEnd;
        public readonly IReadOnlyList<string> Options;
        public readonly IReadOnlyList<IReadOnlyList<string>> OptionMenus;
        public readonly IReadOnlyList<string> OptionParagraphs;
        internal BeaconDetail(DetailPacket value)
        {
            if(value==null || string.IsNullOrWhiteSpace(value.Id))throw new InvalidDataException("详情身份缺失");
            Id=BeaconCatalog.Text(value.Id,128);
            originalTitle=BeaconCatalog.Text(value.Title,128);
            Synopsis=StorySynopsis.Find(Id,value.SourceHash);
            Title=Synopsis?.Title??originalTitle;
            Kind=BeaconCatalog.Text(value.Kind,128);Note=BeaconCatalog.Text(value.Note);
            Script=BeaconCatalog.Text(value.Script,128);SourceHash=value.SourceHash;
            if(value.BranchLeadDetail!=null)BranchLeadDetail=BeaconCatalog.Text(value.BranchLeadDetail,128);
            TimingNote=BeaconCatalog.Text(value.TimingNote??"",256);
            PlayerNote=BeaconCatalog.Text(value.PlayerNote??Note);
            if(string.IsNullOrWhiteSpace(Script) || !BeaconCatalog.Hash(SourceHash))throw new InvalidDataException("详情脚本证据缺失");
            if(value.LeadInRoute!=null)
            {
                LeadInRoute=BeaconCatalog.Text(value.LeadInRoute,128);
                if(!RouteJumpRegistry.IsRoute(LeadInRoute))throw new InvalidDataException("细目前情来路无效："+Title);
            }
            if(value.PreparationRoute!=null || value.PreparationScriptHash!=null)
            {
                PreparationRoute=BeaconCatalog.Text(value.PreparationRoute??"",128);
                PreparationScriptHash=value.PreparationScriptHash;
                if(LeadInRoute==null || PreparationRoute==LeadInRoute || !RouteJumpRegistry.IsRoute(PreparationRoute) ||
                    !BeaconCatalog.Hash(PreparationScriptHash))
                    throw new InvalidDataException("细目前置章节无效："+Title);
            }
            var anchor=value.Evidence?.Anchor;
            if(anchor!=null && !string.IsNullOrEmpty(anchor.Mission) && anchor.Mission==value.AnchorMission && BeaconCatalog.Hash(anchor.ScriptHash))
            {
                var path=value.ScriptPath;
                bool same=anchor.Script==Script && string.Equals(anchor.ScriptHash,SourceHash,StringComparison.OrdinalIgnoreCase);
                bool linked=path!=null && path.Length>1 && path[0]==anchor.Script && path[path.Length-1]==Script;
                if(same && (anchor.MinTime!=null || anchor.MaxTime!=null))
                {
                    WindowStart=new BeaconTime(anchor.MinTime);
                    WindowEnd=new BeaconTime(anchor.MaxTime);
                    if(WindowEnd.Order<WindowStart.Order)throw new InvalidDataException("剧情时段终点早于起点："+Title);
                }
                if(same || linked){AnchorMission=anchor.Mission;AnchorScript=anchor.Script;AnchorScriptHash=anchor.ScriptHash;}
            }
            if(value.Options==null || value.Options.Length>200)throw new InvalidDataException("详情选项数量无效");
            Options=Array.AsReadOnly(value.Options.Select(o=>BeaconCatalog.Text(o?.Text)).ToArray());
            var menus=value.OptionMenus??Array.Empty<int[]>();
            if(menus.Length>200 || menus.Any(group=>group==null || group.Length==0 || group.Length>200 ||
                group.Any(index=>index<0 || index>=Options.Count)) ||
                menus.Length>0 && menus.SelectMany(group=>group).Distinct().Count()!=Options.Count)
                throw new InvalidDataException("详情选项分组与原文不符："+Title);
            OptionMenus=Array.AsReadOnly(menus.Select(group=>(IReadOnlyList<string>)Array.AsReadOnly(group.Select(i=>Options[i]).ToArray())).ToArray());
            var lines=value.Options.Select((option,i)=>string.IsNullOrWhiteSpace(option.LockedText)
                ?"· "+Options[i]:"· "+Options[i]+"　"+BeaconCatalog.Text(option.LockedText)).ToArray();
            OptionParagraphs=Array.AsReadOnly(menus.Length==0?lines:menus.Select(group=>string.Join("\n",group.Select(i=>lines[i]))).ToArray());
        }
    }
    public sealed class BeaconTime
    {
        public readonly int Year,Month,Stage;
        public int Order=>Year*1000+Month*10+Stage;
        public string StageLabel=>new[]{"","上旬","中旬","下旬"}[Stage];
        public string Label=>"第"+Year+"年"+Month+"月"+StageLabel;
        internal BeaconTime(TimePacket value)
        {if(value==null || value.Year<1 || value.Year>99 || value.Month<1 || value.Month>12 || value.Stage<1 || value.Stage>3)throw new InvalidDataException("事件入口日期无效");Year=value.Year;Month=value.Month;Stage=value.Stage;}
    }
}
