using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;

namespace Xunji.Setup
{
    public partial class Engine
    {
        public enum Op { Install, Rollback, Uninstall, Enable, Disable, Recover }
        public class Plan
        {
            internal List<Change> Steps=new List<Change>();
            internal List<string> NewDirs=new List<string>(),RemoveDirs=new List<string>();
            public string Details="",Result="";
            public int Changes {get{return Steps.Count;}}
            internal void Note(string note){Details+=note+"\n";}
            internal string Stamp;
        }

        void Track(Plan p,string name,byte[] next)
        {
            Need(Allowed(name)&&!p.Steps.Any(c=>c.Name==name),"重复或不支持的文件。");
            var before=Read(name);
            if(Hash(before)==Hash(next))return;
            ValidateBackup(name,before);
            p.Steps.Add(new Change{Name=name,Before=before==null?null:Convert.ToBase64String(before),After=Hash(next),Data=next});
        }
        static IEnumerable<string> LoaderFiles(){return Payload.Keys.Where(x=>x!=Plugin && x!=Config);}
        void Install(Plan p, Status s, string source, bool adopt)
        {
            Need(s.Failure=="",s.Failure);
            var h=s.History??new History();
            if(s.CanImport){
                Need(adopt||!String.IsNullOrWhiteSpace(source),"已有插件。GMM 用户请在原管理器更新。自行维护的玩家可导入旧安装记录或明确接管插件。");
                var bytes=Read(Plugin);
                if(!String.IsNullOrWhiteSpace(source)){
                    var older=Import(source,Hash(bytes));
                    if(s.CurrentVersion)h.Previous=older;else h.Older=older;
                    p.Note("已核对旧备份。原解压目录不会被修改。");
                }else p.Note("接管当前插件。旧安装器的备份、共用前置和个人配置保留。");
                if(s.CurrentVersion)p.Note("游戏插件版本相同，仅接入安装管理。");
            }
            if(!s.CurrentVersion && s.HasPlugin){
                if(s.Managed && h.Previous!=null){
                    if(h.Older!=null)h.Earlier.Insert(0,h.Older);
                    h.Older=h.Previous;
                }
                h.Previous=Convert.ToBase64String(Read(Plugin));
                p.Note("备份 "+Known(h.Previous)+"，更新至 "+Versions[Current]+"。");
            }
            if(s.Legacy){
                Track(p,Parked,Read(Old)); Track(p,Old,null); h.Legacy=true;
                p.Note("停用并保留 0.3.41，卸载时恢复。");
            }
            if(s.Front=="缺少"){
                Need(!s.Other,"已有其他模组但未找到加载器。请先用原工具检查前置。");
                foreach(string r in LoaderFiles())Track(p,r,Payload[r]);
                h.Loader=true;p.Note("补装 BepInEx 5.4.23.5 x64。");
            }else if(s.Front=="旧入口"){
                Need(!h.Loader && !h.Switch,"共用入口已经改变，请先核对。");
                Track(p,Saved,Read(Proxy)); Track(p,Proxy,null); Track(p,"winhttp.dll",Payload["winhttp.dll"]);
                h.Switch=true;
                p.Note("将共用 version.dll 备份后切换为 winhttp.dll，其他模组也会使用新入口。");
            }else p.Note("沿用 BepInEx "+s.Front+"。");
            if(!s.HasConfig){h.MadeConfig=true;Track(p,Config,Payload[Config]);}
            else p.Note(s.On?"沿用原配置。":"保留关闭设置。需要时点「开启」。");
            if(!s.Managed || !s.CurrentVersion)Track(p,Plugin,Payload[Plugin]);
            h.Active=Current;
            if(!s.Managed||p.Steps.Count>0){
                p.NewDirs=p.Steps.SelectMany(c=>Ancestors(c.Name)).Concat(Ancestors(State)).Distinct().Where(d=>!Directory.Exists(At(d))).ToList();
                h.Dirs=h.Dirs.Union(p.NewDirs).ToList();
                var record=PackHistory(h);
                Need(record.Length<=12582912,"安装记录过大，已保留原插件和所有回退副本。");
                Track(p,State,record);
            }
            p.Result=p.Changes==0?"文件完整，已是当前版本。":(s.CurrentVersion&&s.HasConfig?"安装管理已接入。":"已安装并核对文件。");
            if(s.HasConfig&&!s.On)p.Result+="模组保持关闭。";
            else if(s.Advice=="")p.Result+="下次启动时可从标题或 Esc 菜单进入。";
        }

        void Remove(Plan p,Status s)
        {
            var h=s.History;
            Track(p,Plugin,null);
            if(h.MadeConfig&&Hash(Read(Config))==Hash(Payload[Config]))Track(p,Config,null);
            else if(s.HasConfig)p.Note("保留原有或已修改的配置。");
            if(h.Legacy){
                Need(Hash(Read(Parked))==Original&&Read(Old)==null,"旧版保留文件已变化，请先核对。");
                Track(p,Old,Read(Parked)); Track(p,Parked,null);
                p.Note("将恢复原来使用的 0.3.41。");
            }
            if(h.Switch){
                Need(Hash(Read(Saved))==OldProxy && Read(Proxy)==null && Hash(Read("winhttp.dll"))==Hash(Payload["winhttp.dll"]),"共用入口已变更，已保留记录。");
                Need(!s.Other,"共用入口正在供其他模组使用。请先停用其他模组并核实入口，或暂时关闭寻迹江湖。");
                Track(p,"winhttp.dll",null); Track(p,Proxy,Read(Saved)); Track(p,Saved,null);
                p.Note("恢复原有 version.dll 启动入口。");
            }
            if(h.Loader && !h.Legacy && !s.Other && s.Front=="5.4.23.5" && LoaderFiles().All(r=>Hash(Read(r))==Hash(Payload[r]))){
                foreach(var r in LoaderFiles())Track(p,r,null);
                p.Note("移除本次安装且未被共用、改动的 BepInEx。");
            }else if(!h.Switch)p.Note("保留原有、共用或改动过的前置。");
            p.RemoveDirs=h.Dirs;
            Track(p,State,null);
            p.Note("会一并移除新版管理记录和其中的回退副本。存档不受影响。");
            p.Result=h.Legacy?"已移除本版，恢复原插件 0.3.41。":"已卸载寻迹江湖。";
        }
        Plan Prepare(Op op,string source,bool adopt)
        {
            var p=new Plan();
            var s=Inspect();
            if(s.Recover){
                Need(op==Op.Recover,"请先恢复上次操作。");p.Note("按中断记录还原上次操作前的文件。");
                p.Result="已恢复，重新检查后再操作。";p.Stamp=Hash(Read(Pending));return p;
            }
            if(s.Advice!="")p.Details=s.Advice;
            if(op==Op.Install)Install(p,s,source,adopt);
            else {
                Need(s.Managed,"未接管这个插件，请使用原工具。");
                var h=s.History;
                if(op==Op.Rollback){
                    Need(s.Last!="" && s.HasPlugin && s.Failure=="" && s.Front!="缺少" && s.Front!="旧入口","没有可用的上一版，或游戏环境已变化。");
                    var bytes=Convert.FromBase64String(h.Previous);
                    Track(p,Plugin,bytes);h.Active=Hash(bytes); h.Previous=h.Older;
                    h.Older=h.Earlier.FirstOrDefault();
                    if(h.Earlier.Count>0)h.Earlier.RemoveAt(0);
                    Track(p,State,PackHistory(h));p.Note("恢复 "+s.Last+" 的插件。保留配置，存档进度不变。");
                    p.Result="已退回 "+s.Last+"。";
                }else if(op==Op.Uninstall)Remove(p,s);
                else {
                    Need((op==Op.Enable||op==Op.Disable)&&s.HasPlugin && s.HasConfig,"请先检查安装和配置。");
                    if(op==Op.Enable)Need(s.Failure=="",s.Failure);
                    bool on;
                    Track(p,Config,Switch(Read(Config),op==Op.Enable,out on));
                    p.Note(op==Op.Enable?"开启寻迹江湖。":"关闭寻迹江湖。");
                    p.Result="已保存，下次启动生效。";
                }
            }
            // 不写入的配置和插件也可能在用户阅读确认框时被其他工具替换。
            p.Stamp=Hash(Pack(new object[]{root,op,s.Game,s.Front,s.Installed,s.Failure,p.Details,
                Hash(Read(State)),Hash(Read(Plugin)),Hash(Read(Config)),p.Steps}));
            return p;
        }
        public Plan Preview(Op op,string source=null,bool adopt=false)
        {
            Plan p=null;Locked(()=>p=Prepare(op,source,adopt));return p;
        }
        public string Apply(Plan approved, Op op,string source=null,bool adopt=false)
        {
            string result=null;
            Locked(()=>{
                var p=Prepare(op,source,adopt);
                Need(p.Stamp==approved.Stamp,"预览后文件已变化，请重新核对。");
                if(op==Op.Recover)Restore();else Execute(p);
                result=p.Result;
            });
            return result;
        }
    }
}
