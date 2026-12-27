using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;

namespace Xunji.Setup
{
    // 只在游戏目录内处理固定清单里的文件。安装包、旧备份及管理器都不能指定目标路径。
    public partial class Engine
    {
        public const string Plugin = @"BepInEx\plugins\XunjiStoryMap\Xunji.StoryMap.dll";
        public const string Config = @"BepInEx\config\local.mortal.storymap.xunji.cfg";
        public const string Old = @"BepInEx\plugins\MortalStoryMap\MortalStoryMap.dll";
        const string Parked = Old + ".xunji-disabled", Proxy = "version.dll", Saved = "version.dll.xunji-disabled";
        const string State = @"XunjiStoryMap.Install\state.json", Pending = @"XunjiStoryMap.Install\pending.json";
        public const string Current = "47F5E6C955CCFE5E5B2330B706C8949F157D38555B62456DCD67C2614ED0274E";
        public const string Stable041 = "DB41B7FC1B8BE59678B6BE6BED621C2625DF0DDF3D684FEB27F85CCE6914A9E4";
        public const string PreviousRelease = "2805026EDDE44D5927E6B466049D685D7B22C2F43D1AEB48572A6D40C674A5F8";
        const string Original = "D7D53C9557B0A3A6EDD389299D1F67F58A2ACB47A239D75C87E770E893B90ED1";
        const string OldProxy = "CC643B54484F694A8E0E6641CAC79D74141009AFC9E24D826F6FD7FD48FD182A";
        public const string ReleaseVersion = "0.5.0", Build = "27412509";
        public const string DisplayVersion = "v"+ReleaseVersion;
        static readonly Dictionary<string,string> Versions = new Dictionary<string,string> {
            { "118C5D59451B0189F05B6713E01BC24502FBD46A2EC11E15143A40C34CDEDC93","R469" },
            { "9A01890E4036834312A20B9EE443A7EF217A4B6C03E5941272BA55B46806666E","R471" },
            { "709DA4422B962BFCC3317F16ACEF8C436AB48C0F6CE5D8E8C43928AF19530959","R473" },
            { "F996F5528D5105F6050ED0DA0E0B073DE529809B183603F5181990203DDB6E92","R485" },
            { "536D45CC248A7356ADF54DA6302A631A7C537BB94564DB50B133F0485065C5A3","R491" },
            { "27F64960C819B0A56150B5FD2105383907A0C8A17240A4CE07698E3058C886E8","R495" },
            { PreviousRelease,"v0.4.0" },
            { Stable041,"v0.4.1" },
            { Current,DisplayVersion }
        };
        static readonly UTF8Encoding Utf8 = new UTF8Encoding(false,true);
        static JavaScriptSerializer Json() { return new JavaScriptSerializer { MaxJsonLength=32*1024*1024, RecursionLimit=18 }; }
        static byte[] Pack(object o) {return Utf8.GetBytes(Json().Serialize(o));}
        // 退回旧版且只剩原来的两层备份时，仍写回原结构，供原安装器识别。
        static byte[] PackHistory(History h)
        {
            if(h.Earlier.Count>0)return Pack(h);
            return Pack(new {h.Format,h.Active,h.Previous,h.Older,h.Loader,h.Switch,h.Legacy,h.MadeConfig,h.Dirs});
        }
        static T Parse<T>(byte[] b) {return Json().Deserialize<T>(Utf8.GetString(b).TrimStart('\uFEFF'));}
        public static string Hash(byte[] b)
        {
            if (b==null) return "-";
            using(var h=SHA256.Create()) return BitConverter.ToString(h.ComputeHash(b)).Replace("-","");
        }
        static void Need(bool ok,string reason){if(!ok)throw new InvalidOperationException(reason);}
        static readonly Dictionary<string,byte[]> Payload = new Dictionary<string,byte[]>();
        static readonly Dictionary<string,Profile> Profiles;
        public class Profile {public Dictionary<string,string> files {get;set;}}
        static Engine()
        {
            using(var z=new ZipArchive(typeof(Engine).Assembly.GetManifestResourceStream("payload"),ZipArchiveMode.Read))
            foreach(var e in z.Entries)
            {
                using(var s=e.Open()) using(var m=new MemoryStream()){
                    s.CopyTo(m);
                    var key=e.FullName.Replace('/','\\');
                    if(key=="profiles.json") Profiles=Parse<Dictionary<string,Profile>>(m.ToArray());
                    else if(key.StartsWith("files\\"))Payload.Add(key.Substring(6),m.ToArray());
                }
            }
            Need(Hash(Payload[Plugin])==Current && Profiles.Count==2,"安装器内容不完整，请重新下载。");
            foreach(var p in Profiles["5.4.23.5"].files)
                Need(Hash(Payload[p.Key.Replace('/','\\')])==p.Value.ToUpperInvariant(),"前置组件校验失败。");
        }

        readonly string root;
        public Engine(string path)
        {
            Need(!String.IsNullOrWhiteSpace(path) && Path.IsPathRooted(path),"请选择含 Mortal.exe 的游戏目录。");
            root=Path.GetFullPath(path).TrimEnd('\\');
            Need(Directory.Exists(root) && !root.StartsWith(@"\\") && root.Length>3,"请选择本地游戏目录。");
            Need((File.GetAttributes(root)&FileAttributes.ReparsePoint)==0,"所选游戏目录为链接，请核对原安装位置。");
            Need(File.Exists(At("Mortal.exe")) && Directory.Exists(At("Mortal_Data")),"未找到 Mortal.exe 和 Mortal_Data。");
        }
        string At(string rel)
        {
            string path=root;
            foreach(string part in rel.Split('\\')){
                Need(part!="" && part!="." && part!=".." && part.IndexOfAny(Path.GetInvalidFileNameChars())<0,"文件位置无效。");
                path=Path.Combine(path,part);
                try {Need((File.GetAttributes(path)&FileAttributes.ReparsePoint)==0,"检测到链接，已停止操作。请用原管理工具。");}
                catch(FileNotFoundException){} catch(DirectoryNotFoundException){}
            }
            return path;
        }
        static byte[] ReadFile(string p,int max=8*1024*1024)
        {
            var file=new FileInfo(p);
            Need(file.Length<=max,"文件大小异常，已停止操作。");
            return File.ReadAllBytes(p);
        }
        byte[] Read(string r)
        {
            string p=At(r);
            Need(!Directory.Exists(p),"目标位置已被文件夹占用。");
            return File.Exists(p)?ReadFile(p,r==Pending?33554432:r==State?12582912:8388608):null;
        }
        // 现有文件在同一目录原子替换，第三方在预览后更改文件时不覆盖。
        void Put(string rel,byte[] bytes,string expected)
        {
            var p=At(rel);
            Need(Hash(Read(rel))==expected,"文件已变化，请重新检查。");
            if(bytes==null){if(expected!="-")File.Delete(p);return;}
            Directory.CreateDirectory(Path.GetDirectoryName(p));
            string temp=Path.Combine(Path.GetDirectoryName(p),".xunji-"+Guid.NewGuid().ToString("N")+".tmp");
            try{
                using(var f=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
                    f.Write(bytes,0,bytes.Length); f.Flush(true);
                }
                Need(Hash(File.ReadAllBytes(temp))==Hash(bytes) && Hash(Read(rel))==expected,"写入前校验失败。");
                if(expected=="-")File.Move(temp,p);else File.Replace(temp,p,null);
            }finally{if(File.Exists(temp))File.Delete(temp);}
        }

        public class Change
        {
            public string Name,Before,After;
            [ScriptIgnore] public byte[] Data;
        }
        public class Journal {public List<Change> Steps; public List<string> Dirs;}
        public class History
        {
            public int Format=1;
            public string Active,Previous,Older;
            // 前两份保持旧格式。仅在两份备份都已占用时才向后顺延。
            public List<string> Earlier=new List<string>();
            public bool Loader,Switch,Legacy,MadeConfig;
            public List<string> Dirs=new List<string>();
        }
        static bool Allowed(string r){return r==State || r==Proxy || r==Saved || r==Old || r==Parked || (r!=null && Payload.ContainsKey(r));}
        static bool ValidFolder(string r){return !String.IsNullOrWhiteSpace(r) && Payload.Keys.Concat(new[]{State}).Any(x=>x.StartsWith(r+"\\"));}
        static IEnumerable<string> Ancestors(string r)
        {
            for(string d=Path.GetDirectoryName(r);!String.IsNullOrEmpty(d);d=Path.GetDirectoryName(d))yield return d;
        }
        void Clean(IEnumerable<string> dirs)
        {
            foreach(string dir in dirs.Where(ValidFolder).Distinct().OrderByDescending(x=>x.Length)){
                try{string p=At(dir);if(Directory.Exists(p) && !Directory.EnumerateFileSystemEntries(p).Any())Directory.Delete(p);}
                catch(IOException){}catch(UnauthorizedAccessException){}
            }
        }
        static void ValidateBackup(string name,byte[] b)
        {
            if(b==null || name==Config || name==State)return;
            string h=Hash(b);
            bool ok=name==Plugin?Versions.ContainsKey(h):name==Old||name==Parked?h==Original:
                name==Proxy||name==Saved?h==OldProxy:Payload.ContainsKey(name) && Hash(Payload[name])==h;
            Need(ok,"备份包含无法识别的文件，保留现场。");
        }
        void Restore()
        {
            var data=Read(Pending);
            Need(data!=null,"没有待恢复的操作。");
            var log=Parse<Journal>(data);
            Need(log.Steps.Count>0 && log.Steps.Select(c=>c.Name).Distinct().Count()==log.Steps.Count,"恢复记录无效。");
            foreach(var c in log.Steps){
                Need(Allowed(c.Name),"恢复记录超出范围。");
                c.Data=c.Before==null?null:Convert.FromBase64String(c.Before);
                ValidateBackup(c.Name,c.Data);
                var h=Hash(Read(c.Name));
                Need(h==c.After || h==Hash(c.Data),"中断后文件有变化，已保留记录。");
            }
            foreach(var c in log.Steps.AsEnumerable().Reverse())
                if(Hash(Read(c.Name))!=Hash(c.Data))Put(c.Name,c.Data,c.After);
            Put(Pending,null,Hash(data)); Clean(log.Dirs);
        }
        void Execute(Plan p)
        {
            var steps=p.Steps;
            if(steps.Count==0)return;
            foreach(var c in steps) Need(Hash(Read(c.Name))==Hash(c.Before==null?null:Convert.FromBase64String(c.Before)),"文件已更改，请检查。");
            var log=Pack(new Journal {Steps=steps,Dirs=p.NewDirs});
            Need(log.Length<33554432,"恢复记录过大。");
            Put(Pending,log,"-");
            try{
                foreach(var c in steps){
                    Put(c.Name,c.Data,Hash(c.Before==null?null:Convert.FromBase64String(c.Before)));
#if FIXTURE
                    if(Interrupt==c.Name)throw new IOException("fixture");
                    if(Interrupt=="stop:"+c.Name)return;
#endif
                }
                foreach(var c in steps)Need(Hash(Read(c.Name))==c.After,"安装后复核失败。");
                Put(Pending,null,Hash(log));
            }catch(Exception e){
                try{Restore();}catch{throw new IOException("未完成，已保留恢复记录。请先关闭占用文件的程序，再点恢复。",e);}
                throw new IOException("操作失败，已恢复原文件。"+e.Message,e);
            }
            Clean(p.RemoveDirs);
        }
#if FIXTURE
        public static string Interrupt;
#endif
        void Locked(Action action)
        {
            string key=Hash(Utf8.GetBytes(root.ToLowerInvariant())).Substring(0,12);
            using(var mutex=new Mutex(false,@"Local\XunjiStoryMapInstall"+key)){
                bool owned=false;
                try{
                    try{owned=mutex.WaitOne(0);}catch(AbandonedMutexException){owned=true;}
                    Need(owned,"有另一份安装器正在工作。");
                    Need(Process.GetProcessesByName("Mortal").Length==0,"请先退出《活侠传》。");
                    action();
                }finally{if(owned)mutex.ReleaseMutex();}
            }
        }
    }
}
