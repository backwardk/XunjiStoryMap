using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
namespace Xunji.Product
{
    public sealed class SourceTraceEvent
    {
        public readonly int Sequence;public readonly string Kind,Key,Result;
        internal SourceTraceEvent(int sequence,string kind,string key,string result)
        {Sequence=sequence;Kind=kind;Key=key;Result=result;}
    }
    public sealed class SourceTraceSnapshot
    {
        public readonly string Build,ScriptSha256,Failure;public readonly SourceCursor Start;
        public readonly ReadOnlyCollection<SourceTraceEvent> Events;
        public bool Sealed=>Start!=null && string.IsNullOrEmpty(Failure);
        public bool ExactRestoreAccepted=>false;
        internal SourceTraceSnapshot(string build,string sha,SourceCursor start,string failure,IEnumerable<SourceTraceEvent> events)
        {Build=build;ScriptSha256=sha;Start=start;Failure=failure;Events=Array.AsReadOnly(events.ToArray());}
    }
    // 有限轨迹只记录实际发生的回执，不重新判定；溢出失效而不是静默截断。
    public sealed class SourceTraceBuffer
    {
        public const int Limit=256;
        private SourceCursor start;private string build,sha,failure="没有首脚本前封存";
        private readonly List<SourceTraceEvent> events=new List<SourceTraceEvent>();
        public void Invalidate(string reason){start=null;events.Clear();failure=string.IsNullOrEmpty(reason)?"来源失效":reason;}
        public void Begin(SourceCursor cursor,string currentBuild,string scriptSha256)
        {
            Invalidate("起始身份不完整");
            if(cursor==null || cursor.SceneHandle==0 || cursor.LuaOwnerId==0 || cursor.Generation<1 ||
                string.IsNullOrEmpty(cursor.Script) || cursor.TextKey!=null || string.IsNullOrWhiteSpace(currentBuild) ||
                scriptSha256==null || scriptSha256.Length!=64 || scriptSha256.Any(c=>!Uri.IsHexDigit(c)))return;
            start=cursor;build=currentBuild;sha=scriptSha256.ToUpperInvariant();failure=null;
        }
        public bool Matches(SourceCursor cursor)=>start!=null && cursor!=null && start.SceneHandle==cursor.SceneHandle &&
            start.LuaOwnerId==cursor.LuaOwnerId && start.Generation==cursor.Generation && start.Script==cursor.Script;
        public bool Append(SourceCursor cursor,string kind,string key,string result)
        {
            if(!Matches(cursor))return false;
            if(!new[]{"Text","Switch","Condition","AddStory"}.Contains(kind) || string.IsNullOrEmpty(key) || key.Length>256 || result==null || result.Length>256)
            {Invalidate("原生回执不完整");return false;}
            if(events.Count>=Limit){Invalidate("来源轨迹超出有限范围");return false;}
            events.Add(new SourceTraceEvent(events.Count+1,kind,key,result));return true;
        }
        public SourceTraceSnapshot Snapshot()=>new SourceTraceSnapshot(build,sha,start,failure,events);
    }
}
