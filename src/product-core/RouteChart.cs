using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
namespace Xunji.Product
{
    // 主线流程图的布局：只用来画和选中节点，能不能进入仍由进入方案登记决定。由 routemap/export_chart.py 生成。
    public sealed class RouteChart
    {
        public const string Scope="isolated-route-chart";
        private static readonly Lazy<RouteChart> current=new Lazy<RouteChart>(ReadEmbedded);
        public static RouteChart Current=>current.Value;
        public string Build {get;private set;}
        public int Lanes {get;private set;}
        public int Rows {get;private set;}
        public IReadOnlyList<RouteChartNode> Nodes {get;private set;}
        public IReadOnlyList<RouteChartEdge> Edges {get;private set;}
        public IReadOnlyList<RouteChartEndings> Endings {get;private set;}
        public RouteChartNode Find(string mission)=>Nodes.FirstOrDefault(n=>n.Mission==mission);
        public IEnumerable<RouteChartNode> PlayablePredecessors(string mission)
        {
            var incoming=Edges.Where(e=>e.To==mission && !e.Weak).Select(e=>e.From);
            return Nodes.Where(n=>n.Routes.Count>0 && incoming.Contains(n.Mission));
        }
        public static RouteChart Read(byte[] bytes)
        {
            if(bytes==null || bytes.Length==0 || bytes.Length>262144)throw new InvalidDataException("流程图大小无效");
            RouteChartPacket packet;
            using(var stream=new MemoryStream(bytes))packet=(RouteChartPacket)new DataContractJsonSerializer(typeof(RouteChartPacket)).ReadObject(stream);
            if(packet==null || packet.Schema!=1 || packet.Scope!=Scope || packet.RuntimeAccepted || string.IsNullOrEmpty(packet.Build) || packet.Build.Any(c=>c<'0'||c>'9') ||
                packet.Lanes<1 || packet.Lanes>8 || packet.Rows<1 || packet.Rows>200 || packet.Nodes==null || packet.Nodes.Length==0 || packet.Nodes.Length>200 ||
                packet.Edges==null || packet.Edges.Length>800 || packet.Endings==null || packet.Endings.Length>200)throw new InvalidDataException("流程图身份或许可无效");
            var nodes=packet.Nodes.Select(n=>new RouteChartNode(n,packet.Lanes,packet.Rows)).ToArray();
            var missions=new HashSet<string>(nodes.Select(n=>n.Mission),StringComparer.Ordinal);
            if(missions.Count!=nodes.Length)throw new InvalidDataException("流程图节点重复");
            if(nodes.GroupBy(n=>n.Row*100+n.Lane).Any(g=>g.Count()>1))throw new InvalidDataException("流程图两个节点占了同一格");
            var edges=packet.Edges.Select(e=>new RouteChartEdge(e)).ToArray();
            if(edges.Any(e=>!missions.Contains(e.From) || !missions.Contains(e.To) || e.From==e.To))throw new InvalidDataException("流程图连线两端不在图上");
            var row=nodes.ToDictionary(n=>n.Mission,n=>n.Row,StringComparer.Ordinal);
            if(edges.Any(e=>row[e.To]<=row[e.From]))throw new InvalidDataException("流程图连线不是从上往下");
            var endings=packet.Endings.Select(e=>new RouteChartEndings(e)).ToArray();
            if(endings.Any(e=>!missions.Contains(e.Mission)) || endings.Select(e=>e.Mission).Distinct(StringComparer.Ordinal).Count()!=endings.Length)throw new InvalidDataException("结局卡挂的节点无效");
            return new RouteChart{Build=packet.Build,Lanes=packet.Lanes,Rows=packet.Rows,Nodes=new ReadOnlyCollection<RouteChartNode>(nodes),
                Edges=new ReadOnlyCollection<RouteChartEdge>(edges),Endings=new ReadOnlyCollection<RouteChartEndings>(endings)};
        }
        // 图上能点的节点和进入方案登记必须一一对上：登记里有的节点图上都能点，图上能点的编号登记里都有、且同属这个节点。
        public void RequireMatches(RouteJumpRegistry routes)
        {
            if(routes==null || routes.Build!=Build)throw new InvalidDataException("流程图与进入方案的构建不同");
            foreach(var node in Nodes)
                foreach(var id in node.Routes)
                {var entry=routes.Find(id,Build);if(entry==null || entry.SideStory || entry.Mission!=node.Mission)throw new InvalidDataException("流程图节点的进入方案未登记："+node.Title);}
            var clickable=new HashSet<string>(Nodes.SelectMany(n=>n.Routes),StringComparer.Ordinal);
            // 支线开场只从大事件详情进入，不在主线流程图上。
            var missing=routes.Entries.FirstOrDefault(e=>!e.SideStory && !clickable.Contains(e.Id));
            if(missing!=null)throw new InvalidDataException("进入方案不在流程图上："+missing.Title);
        }
        private static RouteChart ReadEmbedded()
        {
            using(var stream=typeof(RouteChart).Assembly.GetManifestResourceStream("Xunji.RouteChart.json"))
            using(var output=new MemoryStream())
            {if(stream==null)throw new InvalidDataException("缺少流程图");stream.CopyTo(output);return Read(output.ToArray());}
        }
    }
    public sealed class RouteChartNode
    {
        public readonly string Mission,Title,Role,Time,Note;
        public readonly int Year,Row,Lane,EndingCount;
        public readonly bool Incoming;
        public readonly IReadOnlyList<string> People,Routes;
        public bool Finale=>Role=="finale";
        internal RouteChartNode(RouteChartItem value,int lanes,int rows)
        {
            if(value==null || !RouteJumpEntry.Identifier(value.Mission) || value.Mission.Contains("@") || string.IsNullOrWhiteSpace(value.Title) || string.IsNullOrWhiteSpace(value.Time) ||
                value.Role!="story" && value.Role!="finale" || value.Year<1 || value.Year>9 || value.Row<0 || value.Row>=rows || value.Lane<0 || value.Lane>=lanes ||
                value.Endings<0 || value.Endings>64 || value.People==null || value.People.Length>3 || value.Routes==null || value.Routes.Length>16 || value.Note==null)throw new InvalidDataException("流程图节点字段无效");
            if(value.Role=="finale" && value.Routes.Length>0)throw new InvalidDataException("终章只看画面，不能挂进入方案："+value.Title);
            if(value.Routes.Any(r=>!RouteJumpRegistry.IsRoute(r)) || value.Routes.Distinct(StringComparer.Ordinal).Count()!=value.Routes.Length)throw new InvalidDataException("流程图节点的进入方案编号无效");
            Mission=value.Mission;Title=BeaconCatalog.Text(value.Title,64);Role=value.Role;Time=BeaconCatalog.Text(value.Time,32);Note=value.Note.Length==0?"":BeaconCatalog.Text(value.Note,160);
            Year=value.Year;Row=value.Row;Lane=value.Lane;EndingCount=value.Endings;Incoming=value.Incoming;
            People=new ReadOnlyCollection<string>(value.People.Select(p=>BeaconCatalog.Text(p,32)).ToArray());
            Routes=new ReadOnlyCollection<string>(value.Routes.ToArray());
        }
    }
    public sealed class RouteChartEdge
    {
        public readonly string From,To;public readonly bool Weak;
        internal RouteChartEdge(RouteChartEdgeItem value)
        {
            if(value==null || !RouteJumpEntry.Identifier(value.From) || !RouteJumpEntry.Identifier(value.To))throw new InvalidDataException("流程图连线字段无效");
            From=value.From;To=value.To;Weak=value.Weak;
        }
    }
    public sealed class RouteChartEndings
    {
        public readonly string Mission;public readonly IReadOnlyList<string> Titles;
        internal RouteChartEndings(RouteChartEndingItem value)
        {
            if(value==null || !RouteJumpEntry.Identifier(value.Mission) || value.Titles==null || value.Titles.Length==0 || value.Titles.Length>64)throw new InvalidDataException("结局卡字段无效");
            Mission=value.Mission;Titles=new ReadOnlyCollection<string>(value.Titles.Select(t=>BeaconCatalog.Text(t,32)).ToArray());
        }
    }
    [DataContract] internal sealed class RouteChartPacket
    {
        [DataMember(Name="schema",IsRequired=true)] public int Schema {get;set;}
        [DataMember(Name="scope",IsRequired=true)] public string Scope {get;set;}
        [DataMember(Name="build",IsRequired=true)] public string Build {get;set;}
        [DataMember(Name="runtimeAccepted",IsRequired=true)] public bool RuntimeAccepted {get;set;}
        [DataMember(Name="lanes",IsRequired=true)] public int Lanes {get;set;}
        [DataMember(Name="rows",IsRequired=true)] public int Rows {get;set;}
        [DataMember(Name="nodes",IsRequired=true)] public RouteChartItem[] Nodes {get;set;}
        [DataMember(Name="edges",IsRequired=true)] public RouteChartEdgeItem[] Edges {get;set;}
        [DataMember(Name="endings",IsRequired=true)] public RouteChartEndingItem[] Endings {get;set;}
    }
    [DataContract] internal sealed class RouteChartItem
    {
        [DataMember(Name="mission",IsRequired=true)] public string Mission {get;set;}
        [DataMember(Name="title",IsRequired=true)] public string Title {get;set;}
        [DataMember(Name="role",IsRequired=true)] public string Role {get;set;}
        [DataMember(Name="year",IsRequired=true)] public int Year {get;set;}
        [DataMember(Name="time",IsRequired=true)] public string Time {get;set;}
        [DataMember(Name="row",IsRequired=true)] public int Row {get;set;}
        [DataMember(Name="lane",IsRequired=true)] public int Lane {get;set;}
        [DataMember(Name="incoming",IsRequired=true)] public bool Incoming {get;set;}
        [DataMember(Name="people",IsRequired=true)] public string[] People {get;set;}
        [DataMember(Name="endings",IsRequired=true)] public int Endings {get;set;}
        [DataMember(Name="note",IsRequired=true)] public string Note {get;set;}
        [DataMember(Name="routes",IsRequired=true)] public string[] Routes {get;set;}
    }
    [DataContract] internal sealed class RouteChartEdgeItem
    {
        [DataMember(Name="from",IsRequired=true)] public string From {get;set;}
        [DataMember(Name="to",IsRequired=true)] public string To {get;set;}
        [DataMember(Name="weak",IsRequired=true)] public bool Weak {get;set;}
    }
    [DataContract] internal sealed class RouteChartEndingItem
    {
        [DataMember(Name="mission",IsRequired=true)] public string Mission {get;set;}
        [DataMember(Name="titles",IsRequired=true)] public string[] Titles {get;set;}
    }
}
