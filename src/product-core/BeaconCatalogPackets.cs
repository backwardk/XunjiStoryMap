using System.Collections.Generic;
using System.Runtime.Serialization;
namespace Xunji.Product
{
    // 字段由DataContractJsonSerializer填充；只在这组传输类型内关闭未赋值提示。
#pragma warning disable CS0649
    // JSON传输结构留在模型边界，不把可变字段暴露给原生视图。
    [DataContract] internal sealed class CatalogPacket
    {
        [DataMember(Name="schema",IsRequired=true)] public int Schema;
        [DataMember(Name="scope",IsRequired=true)] public string Scope;
        [DataMember(Name="build",IsRequired=true)] public string Build;
        [DataMember(Name="release",IsRequired=true)] public string Release;
        [DataMember(Name="navigationAllowed",IsRequired=true)] public bool NavigationAllowed;
        [DataMember(Name="runtimeAcceptance",IsRequired=true)] public bool RuntimeAcceptance;
        [DataMember(Name="completeCatalog",IsRequired=true)] public bool CompleteCatalog;
        [DataMember(Name="assemblyHashes",IsRequired=true)] public Dictionary<string,string> AssemblyHashes;
        [DataMember(Name="assemblyMvids",IsRequired=true)] public Dictionary<string,string> AssemblyMvids;
        [DataMember(Name="events",IsRequired=true)] public EventPacket[] Events;
        [DataMember(Name="romance")] public RomancePacket Romance;
    }
    [DataContract] internal sealed class EventPacket
    {
        [DataMember(Name="id",IsRequired=true)] public string Id;
        [DataMember(Name="title",IsRequired=true)] public string Title;
        [DataMember(Name="place",IsRequired=true)] public string Place;
        [DataMember(Name="summary",IsRequired=true)] public string Summary;
        [DataMember(Name="landing",IsRequired=true)] public string Landing;
        [DataMember(Name="importance",IsRequired=true)] public string Importance;
        [DataMember(Name="impact",IsRequired=true)] public string Impact;
        [DataMember(Name="canJump",IsRequired=true)] public bool CanJump;
        [DataMember(Name="runtimeAcceptance",IsRequired=true)] public bool RuntimeAcceptance;
        [DataMember(Name="periodLabel")] public string PeriodLabel;
        [DataMember(Name="periodYear")] public int PeriodYear;
        [DataMember(Name="tasks",IsRequired=true)] public TaskPacket[] Tasks;
        [DataMember(Name="details",IsRequired=true)] public DetailPacket[] Details;
    }
    [DataContract] internal sealed class TaskPacket
    {
        [DataMember(Name="script",IsRequired=true)] public string Script;
        [DataMember(Name="scriptHash",IsRequired=true)] public string ScriptHash;
        [DataMember(Name="specificTime",IsRequired=true)] public TimePacket SpecificTime;
    }
    [DataContract] internal sealed class TimePacket
    {
        [DataMember(IsRequired=true)] public int Year;
        [DataMember(IsRequired=true)] public int Month;
        [DataMember(IsRequired=true)] public int Stage;
    }
    [DataContract] internal sealed class DetailPacket
    {
        [DataMember(Name="id",IsRequired=true)] public string Id;
        [DataMember(Name="title",IsRequired=true)] public string Title;
        [DataMember(Name="kind",IsRequired=true)] public string Kind;
        [DataMember(Name="note",IsRequired=true)] public string Note;
        [DataMember(Name="script",IsRequired=true)] public string Script;
        [DataMember(Name="sourceHash",IsRequired=true)] public string SourceHash;
        [DataMember(Name="timingNote")] public string TimingNote;
        [DataMember(Name="anchorMission")] public string AnchorMission;
        [DataMember(Name="leadInRoute")] public string LeadInRoute;
        [DataMember(Name="branchLeadDetail")] public string BranchLeadDetail;
        [DataMember(Name="preparationRoute")] public string PreparationRoute;
        [DataMember(Name="preparationScriptHash")] public string PreparationScriptHash;
        [DataMember(Name="scriptPath")] public string[] ScriptPath;
        [DataMember(Name="associationEvidence")] public DetailEvidencePacket Evidence;
        [DataMember(Name="playerNote")] public string PlayerNote;
        [DataMember(Name="options",IsRequired=true)] public OptionPacket[] Options;
        [DataMember(Name="optionMenus")] public int[][] OptionMenus;
    }
    [DataContract] internal sealed class DetailEvidencePacket
    {
        [DataMember(Name="anchor")] public DetailAnchorPacket Anchor;
    }
    [DataContract] internal sealed class DetailAnchorPacket
    {
        [DataMember(Name="minTime")] public TimePacket MinTime;
        [DataMember(Name="maxTime")] public TimePacket MaxTime;
        [DataMember(Name="key")] public string Mission;
        [DataMember(Name="script")] public string Script;
        [DataMember(Name="scriptHash")] public string ScriptHash;
    }
    [DataContract] internal sealed class OptionPacket
    {
        [DataMember(Name="text",IsRequired=true)] public string Text;
        [DataMember(Name="lockedText")] public string LockedText;
    }
#pragma warning restore CS0649
}
