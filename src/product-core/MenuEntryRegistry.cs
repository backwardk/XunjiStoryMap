using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
namespace Xunji.Product
{
    // 与浏览目录分开登记有限执行合同；不自动提升生产准入。
    public sealed class MenuEntryRegistry
    {
        private static readonly Lazy<MenuEntryRegistry> current=new Lazy<MenuEntryRegistry>(ReadEmbedded);
        public static MenuEntryRegistry Current=>current.Value;
        public string Build {get;private set;}
        public IReadOnlyList<MenuEntryContract> Entries {get;private set;}
        public MenuEntryContract Find(string eventId,string build)=>build==Build?Entries.SingleOrDefault(e=>e.EventId==eventId):null;
        // CL-008：没有入口的大事件也登记一行原因，界面标“无法跳转”并显示原因；不能同时又有入口。
        public IReadOnlyDictionary<string,string> Unavailable {get;private set;}
        public string UnavailableReason(string eventId)=>eventId!=null && Unavailable.TryGetValue(eventId,out var reason)?reason:null;
        // 大事件直达和主线共用原版开场。只借用相同脚本、无预设来路的后继期限，不套用其他前情。
        public string DirectDateIssue(string eventId,Func<int?> currentDate)
        {
            var direct=Find(eventId,Build);
            if(direct==null)return null;
            foreach(var route in RouteJumpRegistry.Current.Entries)
                if(!route.SideStory && !route.SetsDateOnEntry && route.Flags.Count==0 &&
                    route.Script==direct.Script && string.Equals(route.ScriptHash,direct.ScriptHash,StringComparison.OrdinalIgnoreCase) &&
                    route.SuccessorIssue(currentDate) is string reason)return reason;
            return null;
        }
        // 这些大事件没有自己的起点，要补前情才进得去：从详情转到已登记的主线来路，确认和交接仍走来路那条路。有多条时由玩家选。
        public IReadOnlyDictionary<string,IReadOnlyList<string>> RouteLinks {get;private set;}
        public IReadOnlyList<string> RoutesFor(string eventId)=>eventId!=null && RouteLinks.TryGetValue(eventId,out var routes)?routes:new string[0];
        public void ValidateCatalog(BeaconCatalog catalog)
        {
            if(catalog==null || catalog.Build!=Build)throw new InvalidDataException("入口合同与游戏构建不同");
            foreach(var entry in Entries)
            {
                var target=catalog.Events.SingleOrDefault(e=>e.Id==entry.EventId);
                if(target==null || !target.EntryScriptHashes.TryGetValue(entry.Script,out var hash) || !string.Equals(hash,entry.ScriptHash,StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException("入口合同与当前原文不同："+entry.Title);
            }
            // 每个大事件都必须要么有入口、要么登记了无法跳转的原因，目录里不能有对不上的事件。
            var covered=new HashSet<string>(Entries.Select(e=>e.EventId).Concat(Unavailable.Keys).Concat(RouteLinks.Keys),StringComparer.Ordinal);
            if(catalog.Events.Any(e=>!covered.Contains(e.Id)) || covered.Any(id=>catalog.Events.All(e=>e.Id!=id)))throw new InvalidDataException("入口登记与大事件目录对不上");
        }
        public MenuEntryContract Require(BeaconCatalog catalog,string eventId,string script)
        {
            ValidateCatalog(catalog);
            var entry=Find(eventId,catalog.Build);
            if(entry==null || entry.Script!=script)throw new InvalidDataException("这不是已登记的大事件起点，不能从详情或其他脚本直接动身。");
            return entry;
        }
        public static MenuEntryRegistry Read(byte[] bytes)
        {
            if(bytes==null || bytes.Length==0 || bytes.Length>65536)throw new InvalidDataException("入口合同大小无效");
            MenuEntryPacket packet;
            using(var stream=new MemoryStream(bytes))packet=(MenuEntryPacket)new DataContractJsonSerializer(typeof(MenuEntryPacket)).ReadObject(stream);
            if(packet==null || packet.Schema!=1 || packet.Scope!="isolated-menu-entry-contracts" || packet.RuntimeAccepted || string.IsNullOrEmpty(packet.Build) || packet.Build.Any(c=>c<'0'||c>'9') ||
                packet.Entries==null || packet.Entries.Length==0 || packet.Entries.Length>100)throw new InvalidDataException("入口合同身份或许可无效");
            var entries=packet.Entries.Select(e=>new MenuEntryContract(e)).ToArray();
            if(entries.Select(e=>e.EventId).Distinct(StringComparer.Ordinal).Count()!=entries.Length)throw new InvalidDataException("同一事件的起点不唯一；须先提供玩家入口选择，不能默选");
            var unavailable=new Dictionary<string,string>(StringComparer.Ordinal);
            foreach(var item in packet.Unavailable??new MenuUnavailableItem[0])
            {
                if(item==null || string.IsNullOrEmpty(item.EventId) || item.EventId.Length>128 || string.IsNullOrWhiteSpace(item.Reason) || unavailable.ContainsKey(item.EventId) || entries.Any(e=>e.EventId==item.EventId))
                    throw new InvalidDataException("无法跳转登记无效、重复或与入口冲突");
                unavailable[item.EventId]=BeaconCatalog.Text(item.Reason,256);
            }
            var links=new Dictionary<string,IReadOnlyList<string>>(StringComparer.Ordinal);
            foreach(var item in packet.RouteLinks??new MenuRouteLinkItem[0])
            {
                if(item==null || string.IsNullOrEmpty(item.EventId) || item.EventId.Length>128 || item.Routes==null || item.Routes.Length==0 || item.Routes.Length>32 ||
                    item.Routes.Any(r=>!RouteJumpRegistry.IsRoute(r)) || item.Routes.Distinct(StringComparer.Ordinal).Count()!=item.Routes.Length ||
                    links.ContainsKey(item.EventId) || unavailable.ContainsKey(item.EventId) || entries.Any(e=>e.EventId==item.EventId))
                    throw new InvalidDataException("来路入口登记无效、重复或与入口冲突");
                links[item.EventId]=Array.AsReadOnly((string[])item.Routes.Clone());
            }
            return new MenuEntryRegistry{Build=packet.Build,Entries=new ReadOnlyCollection<MenuEntryContract>(entries),Unavailable=new ReadOnlyDictionary<string,string>(unavailable),RouteLinks=new ReadOnlyDictionary<string,IReadOnlyList<string>>(links)};
        }
        private static MenuEntryRegistry ReadEmbedded()
        {
            using(var stream=typeof(MenuEntryRegistry).Assembly.GetManifestResourceStream("Xunji.MenuEntries.json"))
            using(var output=new MemoryStream())
            {if(stream==null)throw new InvalidDataException("缺少入口合同");stream.CopyTo(output);return Read(output.ToArray());}
        }
    }
    public sealed class MenuEntryContract
    {
        public readonly string EventId,Script,Title,ScriptHash,Note;
        internal MenuEntryContract(MenuEntryItem value)
        {
            if(value==null || !Identifier(value.EventId) || !Identifier(value.Script) || !BeaconCatalog.Hash(value.ScriptHash) || value.Source!="FreeStable" || value.Return!="FreeStable" ||
                string.IsNullOrWhiteSpace(value.Title) || string.IsNullOrWhiteSpace(value.Note))throw new InvalidDataException("入口合同字段无效");
            EventId=value.EventId;Script=value.Script;Title=BeaconCatalog.Text(value.Title,128);ScriptHash=value.ScriptHash;Note=BeaconCatalog.Text(value.Note,512);
        }
        private static bool Identifier(string text)=>!string.IsNullOrEmpty(text) && text.Length<=128 && text.All(c=>c>='a' && c<='z' || c>='A' && c<='Z' || c>='0' && c<='9' || c=='_' || c=='-');
    }
    [DataContract] internal sealed class MenuRouteLinkItem
    {
        [DataMember(Name="eventId",IsRequired=true)] public string EventId {get;set;}
        [DataMember(Name="routes",IsRequired=true)] public string[] Routes {get;set;}
    }
    [DataContract] internal sealed class MenuEntryPacket
    {
        [DataMember(Name="routeLinks",IsRequired=false)] public MenuRouteLinkItem[] RouteLinks {get;set;}
        [DataMember(Name="schema",IsRequired=true)] public int Schema {get;set;}
        [DataMember(Name="scope",IsRequired=true)] public string Scope {get;set;}
        [DataMember(Name="build",IsRequired=true)] public string Build {get;set;}
        [DataMember(Name="runtimeAccepted",IsRequired=true)] public bool RuntimeAccepted {get;set;}
        [DataMember(Name="entries",IsRequired=true)] public MenuEntryItem[] Entries {get;set;}
        [DataMember(Name="unavailable",IsRequired=false)] public MenuUnavailableItem[] Unavailable {get;set;}
    }
    [DataContract] internal sealed class MenuUnavailableItem
    {
        [DataMember(Name="eventId",IsRequired=true)] public string EventId {get;set;}
        [DataMember(Name="reason",IsRequired=true)] public string Reason {get;set;}
    }
    [DataContract] internal sealed class MenuEntryItem
    {
        [DataMember(Name="eventId",IsRequired=true)] public string EventId {get;set;}
        [DataMember(Name="script",IsRequired=true)] public string Script {get;set;}
        [DataMember(Name="title",IsRequired=true)] public string Title {get;set;}
        [DataMember(Name="scriptHash",IsRequired=true)] public string ScriptHash {get;set;}
        [DataMember(Name="source",IsRequired=true)] public string Source {get;set;}
        [DataMember(Name="return",IsRequired=true)] public string Return {get;set;}
        [DataMember(Name="note",IsRequired=true)] public string Note {get;set;}
    }
}
