using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
namespace Xunji.Product
{
    // 角色只是同一目录的索引；关联证据不是当前存档条件或执行凭证。
    public sealed class BeaconRomance
    {
        public readonly IReadOnlyList<RomanceCharacter> Characters;
        public readonly IReadOnlyList<RomanceLink> Links;
        public bool Complete=>false;
        public bool CurrentSaveEvaluated=>false;
        internal BeaconRomance(RomancePacket packet,IReadOnlyList<BeaconEvent> events)
        {
            if(packet==null){Characters=Array.AsReadOnly(new RomanceCharacter[0]);Links=Array.AsReadOnly(new RomanceLink[0]);return;}
            if(packet.Scope!="romance-event-associations" || packet.Complete || packet.CurrentSaveEvaluated || !BeaconCatalog.Hash(packet.SourceSha256) ||
                packet.Characters==null || packet.Characters.Length==0 || packet.Characters.Length>32 || packet.Links==null || packet.Links.Length>1000)throw new InvalidDataException("感情线范围或身份无效");
            var characters=packet.Characters.Select(c=>new RomanceCharacter(c)).ToArray();
            if(characters.Select(c=>c.Id).Distinct().Count()!=characters.Length)throw new InvalidDataException("感情线角色重复");
            var links=packet.Links.Select(l=>new RomanceLink(l,characters,events)).ToArray();
            if(links.Select(l=>l.Character.Id+"/"+l.Event.Id).Distinct().Count()!=links.Length || characters.Any(c=>c.Pending==links.Any(l=>l.Character==c)))throw new InvalidDataException("感情线关联重复或角色收录状态不符");
            Characters=Array.AsReadOnly(characters);Links=Array.AsReadOnly(links);
        }
        public RomanceLink[] ForEvent(string eventId,string characterId="")=>Links.Where(l=>l.Event.Id==eventId && (string.IsNullOrEmpty(characterId) || l.Character.Id==characterId)).ToArray();
        public bool Contains(string eventId,string characterId="")=>ForEvent(eventId,characterId).Length>0;
        public bool Matches(string eventId,string term)=>ForEvent(eventId).Any(l=>l.Character.Matches(term));
    }
    public sealed class RomanceCharacter
    {
        public readonly string Id,Name;
        // 目录收录状态不是原版路线发布状态；待补全项不冒充可玩入口。
        public readonly bool Pending;
        public readonly string CoverageNote;
        public readonly IReadOnlyList<string> Aliases;
        internal RomanceCharacter(RomanceCharacterPacket value)
        {
            if(value==null || string.IsNullOrWhiteSpace(value.Id) || string.IsNullOrWhiteSpace(value.Name) || value.Aliases==null || value.Aliases.Length>12)throw new InvalidDataException("感情线角色无效");
            var coverage=value.Coverage??"indexed";
            if(coverage!="indexed" && coverage!="pending" || (value.CoverageNote??"").Length>512 || coverage=="pending" && string.IsNullOrWhiteSpace(value.CoverageNote))throw new InvalidDataException("角色收录状态或说明无效");
            Pending=coverage=="pending";CoverageNote=BeaconCatalog.Text(value.CoverageNote??"",512);
            Id=BeaconCatalog.Text(value.Id,64);Name=BeaconCatalog.Text(value.Name,64);Aliases=Array.AsReadOnly(value.Aliases.Select(a=>BeaconCatalog.Text(a,64)).ToArray());
        }
        internal bool Matches(string term)=>(Name+" "+string.Join(" ",Aliases)).IndexOf(term,StringComparison.OrdinalIgnoreCase)>=0;
    }
    public sealed class RomanceLink
    {
        public readonly RomanceCharacter Character;
        public readonly BeaconEvent Event;
        public readonly string Note;
        public readonly IReadOnlyList<RomanceEvidence> Evidence;
        public bool CanShowName(bool showSpoilers,BeaconDetail detail=null)
            =>Evidence.Any(e=>(detail==null || e.Detail==detail) && (showSpoilers || !e.NameIsSpoiler));
        internal RomanceLink(RomanceLinkPacket value,RomanceCharacter[] characters,IReadOnlyList<BeaconEvent> events)
        {
            if(value==null)throw new InvalidDataException("感情线关联缺失");
            Character=characters.FirstOrDefault(c=>c.Id==value.CharacterId);Event=events.FirstOrDefault(e=>e.Id==value.EventId);
            if(Character==null || Event==null || value.Evidence==null || value.Evidence.Length==0 || value.Evidence.Length>100)throw new InvalidDataException("感情线角色/事件/证据缺失");
            Note=BeaconCatalog.Text(value.Note);var evidence=value.Evidence.Select(e=>new RomanceEvidence(e,Event)).ToArray();
            if(evidence.Select(e=>e.Detail.Id+"/"+e.TextKey).Distinct().Count()!=evidence.Length)throw new InvalidDataException("感情线证据重复");
            Evidence=Array.AsReadOnly(evidence);
        }
    }
    public sealed class RomanceEvidence
    {
        public readonly BeaconDetail Detail;
        public readonly string TextKey,Text;
        public readonly bool NameIsSpoiler;
        // 原文与摘要保留不变；展示时仅去掉游戏自己的字号控制符，避免露出排版代码。
        public string DisplayText=>WithoutSizeTags(Text);
        internal static string WithoutSizeTags(string text)=>Regex.Replace(text,@"\{(?:size=\d{1,3}|/size)\}","");
        internal RomanceEvidence(RomanceEvidencePacket value,BeaconEvent entry)
        {
            if(value==null)throw new InvalidDataException("感情线证据缺失");
            Detail=entry.Details.FirstOrDefault(d=>d.Id==value.DetailId);
            NameIsSpoiler=value.NameIsSpoiler;
            if(Detail==null || Detail.Script!=value.Script || !string.Equals(Detail.SourceHash,value.SourceHash,StringComparison.OrdinalIgnoreCase) || !BeaconCatalog.Hash(value.TextHash) || string.IsNullOrWhiteSpace(value.TextKey))throw new InvalidDataException("感情线证据与详情不符");
            TextKey=BeaconCatalog.Text(value.TextKey,128);Text=BeaconCatalog.Text(value.Text);
            using(var sha=SHA256.Create())if(!string.Equals(BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(Text))).Replace("-",""),value.TextHash,StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("感情线原文摘要不符");
        }
    }
}
