using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace Xunji.Setup
{
    public partial class Engine
    {
        static string Value(string source,string name)
        {
            var entries=Regex.Matches(source,@"(?im)^[ \t]*"""+name+@"""[ \t]+""([^""\r\n]+)""[ \t]*\r?$");
            Need(entries.Count<=1,"Steam 清单有重复项，请在 Steam 中检查安装。");
            return entries.Count==1?entries[0].Groups[1].Value:"";
        }
        public static string[] Locations()
        {
            var list=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var paths=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            try{
                var steam=Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam","SteamPath","") as string;
                if(!String.IsNullOrEmpty(steam)){
                    paths.Add(steam);
                    string libs=Path.Combine(steam,@"steamapps\libraryfolders.vdf");
                    if(File.Exists(libs))foreach(Match m in Regex.Matches(File.ReadAllText(libs),@"(?im)^\s*""path""\s+""([^""]+)"""))
                        paths.Add(m.Groups[1].Value.Replace(@"\\",@"\"));
                }
            }catch(Exception){}
            foreach(string lib in paths)try{
                if(!Path.IsPathRooted(lib)||lib.StartsWith(@"\"))continue;
                var a=Path.Combine(lib,"steamapps");
                var name=Value(File.ReadAllText(Path.Combine(a,"appmanifest_1859910.acf")),"installdir");
                if(name.Length==0 || name==".." || name=="." || name.IndexOfAny(Path.GetInvalidFileNameChars())>=0)continue;
                var dir=Path.GetFullPath(Path.Combine(a,"common",name));
                if(File.Exists(Path.Combine(dir,"Mortal.exe")))list.Add(dir);
            }catch(Exception){}
            return list.ToArray();
        }
        string GameBuild(){
            var g=new DirectoryInfo(root);
            var c=g.Parent;
            if(c==null || c.Parent==null || !c.Name.Equals("common",StringComparison.OrdinalIgnoreCase) ||
                !c.Parent.Name.Equals("steamapps",StringComparison.OrdinalIgnoreCase)) return "未核实";
            var acf=Path.Combine(c.Parent.FullName,"appmanifest_1859910.acf");
            if(!File.Exists(acf))return "未核实";
            var text=File.ReadAllText(acf);
            if(Value(text,"appid")!="1859910" || !String.Equals(g.Name,Value(text,"installdir"),StringComparison.OrdinalIgnoreCase))return "未核实";
            string b=Value(text,"buildid"),t=Value(text,"TargetBuildID");
            if(Value(text,"StateFlags")!="4" || (t!=""&&t!="0"&&t!=b))return "更新中";
            return Regex.IsMatch(b,@"^\d+$")?b:"未核实";
        }
        static Group SectionMatch(string text,string name)
        {
            var sections=Regex.Matches(text,@"(?ims)^[ \t]*\["+name+@"\][ \t]*\r?\n(.*?)(?=^[ \t]*\[|\z)");
            Need(sections.Count==1,"请核对配置的 ["+name+"] 段。");return sections[0].Groups[1];
        }
        static Match Setting(string text,string name)
        {
            var matches=Regex.Matches(text,@"(?im)^[ \t]*"+name+@"[ \t]*=[ \t]*([^\r\n]*?)\s*(?=\r?$)");
            Need(matches.Count==1,"请核对配置项 "+name+"。");return matches[0];
        }
        static byte[] Switch(byte[] data,bool? enable,out bool on){
            var cfg=Utf8.GetString(data);
            var text=cfg.TrimStart('\uFEFF');
            var section=SectionMatch(text,"General");
            var sec=section.Value;
            var value=Setting(sec,"Enabled").Groups[1];
            Need(bool.TryParse(value.Value,out on),"请将寻迹江湖配置中 [General] 的 Enabled 设为 true 或 false。");
            if(enable==null || enable.Value==on)return data;
            int i=cfg.Length-text.Length+section.Index+value.Index;
            return Utf8.GetBytes(cfg.Substring(0,i)+(enable.Value?"true":"false")+cfg.Substring(i+value.Length));
        }
        string Loader()
        {
            var old=Read(Proxy);var win=Read("winhttp.dll");
            var ini=Read("doorstop_config.ini");
            bool core=Directory.Exists(At(@"BepInEx\core"));
            if(!core && win==null && old==null && ini==null)return "缺少";
            Need(!File.Exists(At(@"BepInEx\core\BepInEx.Core.dll")),"检测到 BepInEx 6。请另用完整的 5 系环境，不要混装。");
            Need(win==null||old==null,"加载入口重复。请先核对原加载器。");
            Need(core && ini!=null && (win!=null||old!=null),"前置文件不完整，请用原安装工具修复。");
            string version;
            if(old!=null){
                Need(Hash(old)==OldProxy && Read(Saved)==null,"无法确认 version.dll，已保留原件。");
                version="5.4.23.5";
            }else{
                version=Profiles.Keys.SingleOrDefault(k=>Profiles[k].files["winhttp.dll"].ToUpperInvariant()==Hash(win));
                Need(version!=null,"现有 winhttp.dll 未经核对，不替换共用入口。");
            }
            var files=Profiles[version].files;
            foreach(var f in files)if(f.Key!="winhttp.dll")
                Need(Hash(Read(f.Key.Replace('/','\\')))==f.Value.ToUpperInvariant(),"前置文件缺失或版本混用，请先修复 BepInEx。");
            foreach(string file in Directory.GetFiles(At(@"BepInEx\core"),"*.dll"))
                Need(files.ContainsKey("BepInEx/core/"+Path.GetFileName(file)),"前置目录有其他组件，请先检查 BepInEx。");
            var general=SectionMatch(Utf8.GetString(ini).TrimStart('\uFEFF'),"General").Value;
            var v=Setting(general,"enabled").Groups[1].Value.ToLowerInvariant();
            var target=Setting(general,"target_assembly").Groups[1].Value.ToLowerInvariant().Replace('/','\\');
            Need((v=="true"||v=="1") && (target==@"bepinex\core\bepinex.preloader.dll" || target==@".\bepinex\core\bepinex.preloader.dll"),"请核对 doorstop_config.ini 的启用状态和预加载入口。");
            return old==null?version:"旧入口";
        }
        IEnumerable<string> Modules(string rel)
        {
            var d=At(rel);if(!Directory.Exists(d))yield break;
            foreach(string f in Directory.GetFiles(d,"*.dll"))yield return At(rel+"\\"+Path.GetFileName(f));
            foreach(string sub in Directory.GetDirectories(d))
                foreach(var f in Modules(rel+"\\"+Path.GetFileName(sub)))yield return f;
        }
        public class Status
        {
            public string Game,Front,Installed,Failure="",Advice="",Last="";
            public bool On,HasConfig,Managed,HasPlugin,Other,Recover,Legacy,CurrentVersion,CanImport;
            internal History History;
            internal void Reject(string reason){
                if(!Failure.Split('\n').Contains(reason))Failure+=(Failure==""?"":"\n")+reason;
            }
        }
        public Status Inspect()
        {
            var s=new Status();
            if(Read(Pending)!=null){s.Recover=true;s.Advice="上次操作中断。请先恢复。";return s;}
            var bytes=Read(State);
            if(bytes!=null){
                var h=Parse<History>(bytes);
                Need(h!=null&&h.Format==1&&h.Dirs!=null&&h.Dirs.All(ValidFolder)&&Versions.ContainsKey(h.Active),"安装记录异常，请先保留原文件。");
                s.History=h; s.Managed=true;
                if(h.Previous!=null)s.Last=Known(h.Previous);
                if(h.Older!=null)Known(h.Older);
                Need(h.Earlier!=null && (h.Earlier.Count==0 || h.Older!=null) &&
                     (h.Older==null || h.Previous!=null),"回退记录不连续，请先保留原文件。");
                foreach(var prior in h.Earlier)Known(prior);
            }
            var dll=Read(Plugin);
            var hash=Hash(dll);
            s.HasPlugin=dll!=null;
            Need(!s.HasPlugin||Versions.ContainsKey(hash),"发现非发布版或更新的寻迹江湖，请用原工具管理。");
            Need(!s.Managed||!s.HasPlugin||s.History.Active==hash,"插件已由其他工具更改，未自动覆盖。");
            s.CurrentVersion=hash==Current;
            s.Installed=s.HasPlugin?Versions[hash]+(s.Managed?" · 已接入":" · 未接入"):s.Managed?"插件缺失":"未安装";
            try{
                s.Game=GameBuild();
                if(s.Game!=Build)s.Reject("游戏版本为 "+s.Game+"。本版仅适用 Steam Build "+Build+"。");
            }catch(Exception e){s.Reject(e.Message);}
            try{s.Front=Loader();}catch(Exception e){s.Reject(e.Message);}
            var cfg=Read(Config);
            if(cfg!=null)try{Switch(cfg,null,out s.On);s.HasConfig=true;}catch(Exception e){s.Reject(e.Message);}
            bool coffee=false,save=false;
            foreach(var folder in new[]{@"BepInEx\plugins",@"BepInEx\patchers"})
            foreach(var path in Modules(folder)){
                if(String.Equals(path,At(Plugin),StringComparison.OrdinalIgnoreCase))continue;
                s.Other=true;
                string name;
                try{name=AssemblyName.GetAssemblyName(path).Name;}catch(BadImageFormatException){continue;}
                if(name=="MortalStoryMap" && String.Equals(path,At(Old),StringComparison.OrdinalIgnoreCase)
                   && Hash(Read(Old))==Original && Read(Parked)==null)s.Legacy=true;
                else if(name=="MortalStoryMap"||name=="Xunji.StoryMap"||name=="Xunji.RuntimeValidation")s.Reject("其他位置已有旧版或测试插件，请先用原工具停用。");
                coffee|=String.Equals(name,"LOMAssistant",StringComparison.OrdinalIgnoreCase);
                save|=String.Equals(name,"LOMSave2",StringComparison.OrdinalIgnoreCase);
            }
            // 同名程序集仅作提示。只说明已核对的版本，不擅自移动其他插件。
            if(coffee)s.Advice+="发现咖啡伴侣。若用 3.9.1 整合包，请分开安装。\n";
            if(save)s.Advice+="发现自由存档。若用 LOMSave2 2.0.8，请只启用一个，以免入口消失。\n";
            if(s.Legacy && (s.HasPlugin||s.Managed))s.Reject("发现多份寻迹江湖，请先核对旧版。");
            if(s.Other && s.Front=="缺少")s.Reject("已有其他模组但未找到加载器。请先用原工具检查前置。");
            s.CanImport=s.HasPlugin&&!s.Managed;
            return s;
        }
        static string Known(string data)
        {
            var h=Hash(Convert.FromBase64String(data));
            Need(Versions.ContainsKey(h),"备份不是已核对的发布版。");
            return Versions[h];
        }

        // 只按旧清单的相对位置找备份，绝不追随其中的外部绝对路径。
        class Manifest {public string gameDir,snapshotSha256;public Entry[] files;}
        class Entry {public string rel,action,sha256,oldSha256;}
        string Import(string dir,string installed)
        {
            string key=Hash(Utf8.GetBytes(root.ToLowerInvariant())).Substring(0,12);
            var options=new[]{dir,Path.Combine(dir,key),Path.Combine(dir,"backups",key)};
            string d=options.FirstOrDefault(p=>File.Exists(Path.Combine(p,"install-manifest.json")));
            Need(d!=null,"请选择原安装包的解压目录，需包含 backups 和本次安装记录。");
            var m=Parse<Manifest>(ReadFile(Path.Combine(d,"install-manifest.json")));
            Need(String.Equals(root,m.gameDir,StringComparison.OrdinalIgnoreCase),"原记录属于其他游戏目录。");
            var raw=ReadFile(Path.Combine(d,"snapshot-before.json"));
            Need(m.snapshotSha256!=null&&Hash(raw)==m.snapshotSha256.ToUpperInvariant(),"原始快照校验失败，请保留旧备份。");
            var snapshot=Parse<Dictionary<string,string>>(raw);
            var f=m.files.SingleOrDefault(e=>e.rel==Plugin);
            Need(snapshot.ContainsKey("Mortal.exe") && f!=null && f.sha256==installed,"安装记录与当前插件不符。");
            if(f.action=="added"&&!snapshot.ContainsKey(Plugin))return null;
            Need(f.action=="replaced" && snapshot.ContainsKey(Plugin) && snapshot[Plugin]==f.oldSha256 && Versions.ContainsKey(f.oldSha256),"无法确认上一版，未接管。");
            var previous=ReadFile(Path.Combine(d,"files",Plugin));
            Need(Hash(previous)==f.oldSha256,"旧插件备份校验失败。");
            return Hash(previous)==installed?null:Convert.ToBase64String(previous);
        }
    }
}
