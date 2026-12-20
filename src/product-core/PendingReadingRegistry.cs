using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
namespace Xunji.Product
{
    // 待核定人物的共通片段只供查阅，不登记感情入口或前情修改能力。
    public sealed class PendingReadingRegistry
    {
        public string Build {get;private set;}
        private PendingReading[] items;
        private static readonly Lazy<PendingReadingRegistry> current=new Lazy<PendingReadingRegistry>(ReadEmbedded);
        public static PendingReadingRegistry Current=>current.Value;
        public PendingReading[] ForCharacter(string id)=>items.Where(x=>x.CharacterId==id).ToArray();
        public void ValidateCatalog(BeaconCatalog catalog)
        {
            if(catalog==null || catalog.Build!=Build)throw new InvalidDataException("共通片段构建不同");
            foreach(var item in items)
            {
                var character=catalog.Romance.Characters.SingleOrDefault(c=>c.Id==item.CharacterId);
                var entry=catalog.Events.SingleOrDefault(e=>e.Id==item.EventId);
                var detail=entry?.Details.SingleOrDefault(d=>d.Id==item.DetailId);
                if(character==null || !character.Pending || detail==null || detail.Script!=item.Script ||
                    !string.Equals(detail.SourceHash,item.SourceHash,StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException("共通片段与待核定人物/原文不符");
            }
        }
        public static PendingReadingRegistry Read(byte[] bytes)
        {
            if(bytes==null || bytes.Length==0 || bytes.Length>65536)throw new InvalidDataException("共通片段登记大小无效");
            PendingReadingPacket data;
            using(var stream=new MemoryStream(bytes))data=(PendingReadingPacket)new DataContractJsonSerializer(typeof(PendingReadingPacket)).ReadObject(stream);
            if(data==null || data.Schema!=1 || data.Scope!="pending-character-reading" || data.RuntimeAccepted ||
                string.IsNullOrEmpty(data.Build) || data.Build.Any(c=>c<'0'||c>'9') || data.Items==null || data.Items.Length==0 || data.Items.Length>32)
                throw new InvalidDataException("共通片段身份无效");
            var items=data.Items.Select(x=>new PendingReading(x)).ToArray();
            if(items.Select(x=>x.Id).Distinct().Count()!=items.Length || items.Select(x=>x.CharacterId+"/"+x.EventId+"/"+x.DetailId).Distinct().Count()!=items.Length)
                throw new InvalidDataException("共通片段重复");
            return new PendingReadingRegistry{Build=data.Build,items=items};
        }
        private static PendingReadingRegistry ReadEmbedded()
        {
            using(var stream=typeof(PendingReadingRegistry).Assembly.GetManifestResourceStream("Xunji.PendingReadings.json"))
            using(var memory=new MemoryStream())
            {if(stream==null)throw new InvalidDataException("缺少共通片段登记");stream.CopyTo(memory);return Read(memory.ToArray());}
        }
    }
    public sealed class PendingReading
    {
        public readonly string Id,CharacterId,EventId,DetailId,Script,SourceHash,Title,Premise;
        public readonly StorySynopsis Synopsis;
        internal readonly string OriginalTitle;
        public readonly IReadOnlyList<string> Speech;
        internal readonly IReadOnlyList<string> SpeechKeys;
        internal PendingReading(PendingReadingItem x)
        {
            if(x==null || !RomanceBranchRegistry.Identifier(x.Id) || !RomanceBranchRegistry.Identifier(x.CharacterId) ||
                !RomanceBranchRegistry.Identifier(x.EventId) || !RomanceBranchRegistry.Identifier(x.DetailId) || !RomanceBranchRegistry.Identifier(x.Script) ||
                x.Kind!="common-dialogue" || x.EntryAllowed || !string.IsNullOrEmpty(x.EntryScript) ||
                x.SourceHash==null || x.SourceHash.Length!=64 || x.SourceHash.Any(c=>!Uri.IsHexDigit(c)))
                throw new InvalidDataException("共通片段不得携带进入能力，且须绑定原文");
            Id=x.Id;CharacterId=x.CharacterId;EventId=x.EventId;DetailId=x.DetailId;Script=x.Script;SourceHash=x.SourceHash;
            Title=OriginalTitle=BeaconCatalog.Text(x.Title??"",64);
            Synopsis=StorySynopsis.Find(Id,SourceHash);
            if(Synopsis!=null)Title=Synopsis.Title;
            Premise=BeaconCatalog.Text(x.Premise??"",160);
            var lines=x.Speech??Array.Empty<PendingSpeechItem>();
            if(lines.Length>8 || lines.Any(line=>line==null || !RomanceBranchRegistry.Identifier(line.Key) || string.IsNullOrWhiteSpace(line.Text))
                || lines.Select(line=>line.Key).Distinct().Count()!=lines.Length)throw new InvalidDataException("人物见闻的对白无效");
            SpeechKeys=Array.AsReadOnly(lines.Select(line=>line.Key).ToArray());
            Speech=Array.AsReadOnly(lines.Select(line=>RomanceEvidence.WithoutSizeTags(BeaconCatalog.Text(line.Text))).ToArray());
        }
    }
    [DataContract] internal sealed class PendingReadingPacket
    {
        [DataMember(Name="schema",IsRequired=true)]public int Schema {get;set;}
        [DataMember(Name="scope",IsRequired=true)]public string Scope {get;set;}
        [DataMember(Name="build",IsRequired=true)]public string Build {get;set;}
        [DataMember(Name="runtimeAccepted",IsRequired=true)]public bool RuntimeAccepted {get;set;}
        [DataMember(Name="items",IsRequired=true)]public PendingReadingItem[] Items {get;set;}
    }
    [DataContract] internal sealed class PendingReadingItem
    {
        [DataMember(Name="id",IsRequired=true)]public string Id {get;set;}
        [DataMember(Name="title")]public string Title {get;set;}
        [DataMember(Name="premise")]public string Premise {get;set;}
        [DataMember(Name="speech")]public PendingSpeechItem[] Speech {get;set;}
        [DataMember(Name="characterId",IsRequired=true)]public string CharacterId {get;set;}
        [DataMember(Name="eventId",IsRequired=true)]public string EventId {get;set;}
        [DataMember(Name="detailId",IsRequired=true)]public string DetailId {get;set;}
        [DataMember(Name="script",IsRequired=true)]public string Script {get;set;}
        [DataMember(Name="sourceHash",IsRequired=true)]public string SourceHash {get;set;}
        [DataMember(Name="kind",IsRequired=true)]public string Kind {get;set;}
        [DataMember(Name="entryAllowed",IsRequired=true)]public bool EntryAllowed {get;set;}
        [DataMember(Name="entryScript")]public string EntryScript {get;set;}
    }
    [DataContract] internal sealed class PendingSpeechItem
    {
        [DataMember(Name="key",IsRequired=true)]public string Key {get;set;}
        [DataMember(Name="text",IsRequired=true)]public string Text {get;set;}
    }
}
