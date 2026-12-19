using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
namespace Xunji.Product
{
    // 只登记感情节点的导航关联；前情修改另走经过核定的执行合同。
    public sealed class RomanceBranchRegistry
    {
        private static readonly Lazy<RomanceBranchRegistry> current=new Lazy<RomanceBranchRegistry>(ReadEmbedded);
        public static RomanceBranchRegistry Current=>current.Value;
        public string Build {get;private set;}
        public IReadOnlyList<RomanceBranch> Nodes {get;private set;}
        public void ValidateCatalog(BeaconCatalog catalog)
        {
            if(catalog==null || catalog.Build!=Build)throw new InvalidDataException("感情节点与目录构建不同");
            foreach(var node in Nodes)
            {
                var character=catalog.Romance.Characters.SingleOrDefault(c=>c.Id==node.CharacterId);
                if(character==null || character.Pending)throw new InvalidDataException("感情节点人物尚未收录："+node.Id);
                foreach(var target in node.Targets)
                {
                    var entry=catalog.Events.SingleOrDefault(e=>e.Id==target.EventId);
                    if(entry==null)throw new InvalidDataException("感情节点指向未知事件："+node.Id);
                    if(target.EntryScript.Length>0 && !entry.EntryScriptHashes.ContainsKey(target.EntryScript))
                        throw new InvalidDataException("感情节点入口不是核定任务起点："+node.Id);
                    if(target.EntryScript.Length>0 && MenuEntryRegistry.Current.Find(target.EventId,catalog.Build)?.Script!=target.EntryScript)
                        throw new InvalidDataException("感情节点声明与实际菜单入口不同："+node.Id);
                    var evidence=catalog.Romance.ForEvent(target.EventId,node.CharacterId).SelectMany(l=>l.Evidence).ToArray();
                    foreach(var binding in target.Details)
                    {
                        var detail=entry.Details.SingleOrDefault(d=>d.Id==binding.Id);
                        if(detail==null || detail.Script!=binding.Script || !string.Equals(detail.SourceHash,binding.SourceHash,StringComparison.OrdinalIgnoreCase) ||
                            !evidence.Any(e=>e.Detail==detail))throw new InvalidDataException("感情节点与人物原文不对应："+node.Id);
                    }
                }
            }
        }
        public static RomanceBranchRegistry Read(byte[] bytes)
        {
            if(bytes==null || bytes.Length==0 || bytes.Length>262144)throw new InvalidDataException("感情节点登记大小无效");
            RomanceBranchPacket packet;
            using(var stream=new MemoryStream(bytes))packet=(RomanceBranchPacket)new DataContractJsonSerializer(typeof(RomanceBranchPacket)).ReadObject(stream);
            if(packet==null || packet.Schema!=1 || packet.Scope!="romance-branch-navigation" || packet.RuntimeAccepted ||
                string.IsNullOrEmpty(packet.Build) || packet.Build.Any(c=>c<'0'||c>'9') || packet.Nodes==null || packet.Nodes.Length==0 || packet.Nodes.Length>200)
                throw new InvalidDataException("感情节点登记身份无效");
            var nodes=packet.Nodes.Select(n=>new RomanceBranch(n)).ToArray();
            if(nodes.Select(n=>n.Id).Distinct(StringComparer.Ordinal).Count()!=nodes.Length)throw new InvalidDataException("感情节点ID重复");
            return new RomanceBranchRegistry{Build=packet.Build,Nodes=Array.AsReadOnly(nodes)};
        }
        private static RomanceBranchRegistry ReadEmbedded()
        {
            using(var stream=typeof(RomanceBranchRegistry).Assembly.GetManifestResourceStream("Xunji.RomanceBranches.json"))
            using(var output=new MemoryStream())
            {if(stream==null)throw new InvalidDataException("缺少感情节点登记");stream.CopyTo(output);return Read(output.ToArray());}
        }
        internal static bool Identifier(string value)=>!string.IsNullOrEmpty(value) && value.Length<=128 && value.All(c=>
            c>='a' && c<='z' || c>='A' && c<='Z' || c>='0' && c<='9' || c=='-' || c=='_');
    }
    public sealed class RomanceBranch
    {
        public readonly string Id,CharacterId,Title,Kind;
        public readonly IReadOnlyList<RomanceBranchTarget> Targets;
        internal RomanceBranch(RomanceBranchItem value)
        {
            if(value==null || !RomanceBranchRegistry.Identifier(value.Id) || !RomanceBranchRegistry.Identifier(value.CharacterId) ||
                string.IsNullOrWhiteSpace(value.Title) || value.Title.Length>80 ||
                !new[]{"conditional-choice","branch","outcome"}.Contains(value.Kind) || value.Targets==null || value.Targets.Length==0 || value.Targets.Length>32)
                throw new InvalidDataException("感情节点内容无效");
            Id=value.Id;CharacterId=value.CharacterId;Title=BeaconCatalog.Text(value.Title,80);Kind=value.Kind;
            var targets=value.Targets.Select(t=>new RomanceBranchTarget(t)).ToArray();
            if(targets.Select(t=>t.EventId).Distinct(StringComparer.Ordinal).Count()!=targets.Length)throw new InvalidDataException("感情节点重复关联同一事件");
            Targets=Array.AsReadOnly(targets);
        }
        public bool IncludesEvent(string eventId)=>Targets.Any(t=>t.EventId==eventId);
        public bool IncludesDetail(string eventId,string detailId)=>Targets.Any(t=>t.EventId==eventId && t.Details.Any(d=>d.Id==detailId));
    }
    public sealed class RomanceBranchTarget
    {
        public readonly string EventId,EntryScript;
        public readonly IReadOnlyList<RomanceBranchDetail> Details;
        internal RomanceBranchTarget(RomanceBranchTargetItem value)
        {
            if(value==null || !RomanceBranchRegistry.Identifier(value.EventId) || value.Details==null || value.Details.Length==0 || value.Details.Length>32)
                throw new InvalidDataException("感情节点事件关联无效");
            EventId=value.EventId;
            EntryScript=value.EntryScript??"";
            if(EntryScript.Length>0 && !RomanceBranchRegistry.Identifier(EntryScript))throw new InvalidDataException("感情节点入口标识无效");
            var details=value.Details.Select(d=>new RomanceBranchDetail(d)).ToArray();
            if(details.Select(d=>d.Id).Distinct(StringComparer.Ordinal).Count()!=details.Length)throw new InvalidDataException("感情节点详情重复");
            Details=Array.AsReadOnly(details);
        }
    }
    public sealed class RomanceBranchDetail
    {
        public readonly string Id,Script,SourceHash;
        internal RomanceBranchDetail(RomanceBranchDetailItem value)
        {
            if(value==null || !RomanceBranchRegistry.Identifier(value.Id) || !RomanceBranchRegistry.Identifier(value.Script) || !BeaconCatalog.Hash(value.SourceHash))
                throw new InvalidDataException("感情节点原文绑定无效");
            Id=value.Id;Script=value.Script;SourceHash=value.SourceHash;
        }
    }
    [DataContract] internal sealed class RomanceBranchPacket
    {
        [DataMember(Name="schema",IsRequired=true)] public int Schema {get;set;}
        [DataMember(Name="scope",IsRequired=true)] public string Scope {get;set;}
        [DataMember(Name="build",IsRequired=true)] public string Build {get;set;}
        [DataMember(Name="runtimeAccepted",IsRequired=true)] public bool RuntimeAccepted {get;set;}
        [DataMember(Name="nodes",IsRequired=true)] public RomanceBranchItem[] Nodes {get;set;}
    }
    [DataContract] internal sealed class RomanceBranchItem
    {
        [DataMember(Name="id",IsRequired=true)] public string Id {get;set;}
        [DataMember(Name="characterId",IsRequired=true)] public string CharacterId {get;set;}
        [DataMember(Name="title",IsRequired=true)] public string Title {get;set;}
        [DataMember(Name="kind",IsRequired=true)] public string Kind {get;set;}
        [DataMember(Name="targets",IsRequired=true)] public RomanceBranchTargetItem[] Targets {get;set;}
    }
    [DataContract] internal sealed class RomanceBranchTargetItem
    {
        [DataMember(Name="eventId",IsRequired=true)] public string EventId {get;set;}
        [DataMember(Name="entryScript")] public string EntryScript {get;set;}
        [DataMember(Name="details",IsRequired=true)] public RomanceBranchDetailItem[] Details {get;set;}
    }
    [DataContract] internal sealed class RomanceBranchDetailItem
    {
        [DataMember(Name="id",IsRequired=true)] public string Id {get;set;}
        [DataMember(Name="script",IsRequired=true)] public string Script {get;set;}
        [DataMember(Name="sourceHash",IsRequired=true)] public string SourceHash {get;set;}
    }
}
