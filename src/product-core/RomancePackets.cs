using System.Runtime.Serialization;
namespace Xunji.Product
{
#pragma warning disable CS0649
    [DataContract] internal sealed class RomancePacket
    {
        [DataMember(Name="scope",IsRequired=true)] public string Scope;
        [DataMember(Name="complete",IsRequired=true)] public bool Complete;
        [DataMember(Name="currentSaveEvaluated",IsRequired=true)] public bool CurrentSaveEvaluated;
        [DataMember(Name="sourceSha256",IsRequired=true)] public string SourceSha256;
        [DataMember(Name="characters",IsRequired=true)] public RomanceCharacterPacket[] Characters;
        [DataMember(Name="links",IsRequired=true)] public RomanceLinkPacket[] Links;
    }
    [DataContract] internal sealed class RomanceCharacterPacket
    {
        [DataMember(Name="id",IsRequired=true)] public string Id;
        [DataMember(Name="name",IsRequired=true)] public string Name;
        [DataMember(Name="aliases",IsRequired=true)] public string[] Aliases;
        [DataMember(Name="coverage")] public string Coverage;
        [DataMember(Name="coverageNote")] public string CoverageNote;
    }
    [DataContract] internal sealed class RomanceLinkPacket
    {
        [DataMember(Name="characterId",IsRequired=true)] public string CharacterId;
        [DataMember(Name="eventId",IsRequired=true)] public string EventId;
        [DataMember(Name="note",IsRequired=true)] public string Note;
        [DataMember(Name="evidence",IsRequired=true)] public RomanceEvidencePacket[] Evidence;
    }
    [DataContract] internal sealed class RomanceEvidencePacket
    {
        [DataMember(Name="detailId",IsRequired=true)] public string DetailId;
        [DataMember(Name="script",IsRequired=true)] public string Script;
        [DataMember(Name="sourceHash",IsRequired=true)] public string SourceHash;
        [DataMember(Name="textKey",IsRequired=true)] public string TextKey;
        [DataMember(Name="text",IsRequired=true)] public string Text;
        [DataMember(Name="nameIsSpoiler")] public bool NameIsSpoiler;
        [DataMember(Name="textHash",IsRequired=true)] public string TextHash;
    }
#pragma warning restore CS0649
}
