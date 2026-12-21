using System;
using System.IO;
using System.Drawing;
using System.Windows.Forms;
using System.Linq;
using System.Text;
using System.IO.Compression;
using Xunji.Setup;
using Op=Xunji.Setup.Engine.Op;

class Checks {
    static int passed;
    static string work,game;
    static void Ok(bool value,string label){if(!value)throw new Exception(label);Console.WriteLine("PASS "+label);passed++;}
    static string Digest(string root){return String.Join("\n",Directory.GetFiles(root,"*",SearchOption.AllDirectories).OrderBy(x=>x).Select(p=>p.Substring(root.Length)+Engine.Hash(File.ReadAllBytes(p))));}
    static void Block(Action act,string label){
        var start=Digest(game);bool blocked=false;
        try{act();}catch(InvalidOperationException){blocked=true;}
        Ok(blocked&&start==Digest(game),label);
    }
    static string Put(Engine e,Op op=Op.Install,string src=null,bool adopt=false){
        var p=e.Preview(op,src,adopt);
        return e.Apply(p,op,src,adopt);
    }
    static Engine NewGame(string n){
        var apps=Path.Combine(work,n,"steamapps");
        game=Path.Combine(apps,"common","测试 游戏");
        Directory.CreateDirectory(game+@"\Mortal_Data");
        File.WriteAllText(game+@"\Mortal.exe","fixture");
        File.WriteAllText(apps+@"\appmanifest_1859910.acf","\"appid\" \"1859910\"\n\"installdir\" \"测试 游戏\"\n\"buildid\" \"27412509\"\n\"StateFlags\" \"4\"\n");
        return new Engine(game);
    }
    static void Image(string name){
        using(var f=new Window(new[]{game})){
            f.ShowInTaskbar=false;f.TopLevel=false;f.Visible=true;f.PerformLayout();
            foreach(Control c in f.Controls){var handle=c.Handle;}
            var actions=f.Controls.OfType<Button>().Where(c=>c.Visible).ToArray();
            Ok(!actions.Any(x=>actions.Any(y=>x!=y&&x.Bounds.IntersectsWith(y.Bounds))),"button layout "+name);
            if(name=="rollback")Ok(actions.Any(b=>b.Text=="退回 R495"&&b.Enabled),"visible rollback action");
            using(var bmp=new Bitmap(f.Width,f.Height)){
                f.DrawToBitmap(bmp,new Rectangle(0,0,bmp.Width,bmp.Height));bmp.Save(Path.Combine(work,name+".png"));
            }
        }
    }
    static string PathOf(string r){return Path.Combine(game,r);}
    static void Tests(string[] a){
        work=Path.GetFullPath(a[0]);
        if(Directory.Exists(work))throw new Exception("work must be new");
        Directory.CreateDirectory(work);
        var here=new Version(Engine.ReleaseVersion);
        Ok(Window.Latest("{\"tag_name\":\"v0.4.0-r497\"}")==here,"former stable tag");
        Ok(Window.Latest("{\"tag_name\":\"v0.4.0\"}")==here,"stable release");
        Ok(Window.Latest("{\"tag_name\":\"v0.4.1\"}")>here,"patch update");
        Ok(Window.Latest("{\"tag_name\":\"v0.10.0\"}")>here,"numeric minor update");
        Ok(Window.Latest("{\"tag_name\":\"v1.0.0\"}")>here,"major update");
        Ok(Window.Latest("{\"tag_name\":\"v0.3.99\"}")<here,"older stable release");
        foreach(var bad in new[]{"{\"tag_name\":\"v0.4.0-r496\"}","{\"tag_name\":\"v0.5.0\",\"draft\":true}",
          "{\"tag_name\":\"v0.5.0\",\"prerelease\":true}","{\"tag_name\":\"v0.4.1-rc.1\"}","{\"tag_name\":\"v01.5.3\"}","{}"}){
            bool refused=false;
            try{Window.Latest(bad);}catch(InvalidDataException){refused=true;}
            Ok(refused,"ignore "+bad);
        }
        var e=NewGame("clean");var start=Digest(game);
        Ok(e.Inspect().Game==Engine.Build&&e.Inspect().Front=="缺少","fresh location");
        Image("first");
        var plan=e.Preview(Op.Install);Ok(plan.Changes==23&&start==Digest(game),"preview only");
        Put(e);var s=e.Inspect();Ok(s.Managed&&s.CurrentVersion&&s.On&&s.Front=="5.4.23.5","install");
        Image("installed");
        Ok(e.Preview(Op.Install).Changes==0,"same version");
        Put(e,Op.Disable);Ok(!e.Inspect().On,"disable");Put(e,Op.Enable);
        File.Delete(PathOf(Engine.Plugin));Put(e);Ok(e.Inspect().On&&e.Inspect().CurrentVersion,"repair missing dll");
        File.Delete(PathOf(Engine.Config));Put(e);Ok(e.Inspect().On,"repair missing config");
        Put(e,Op.Uninstall);Ok(start==Digest(game)&&!Directory.Exists(PathOf("BepInEx"))&&!Directory.Exists(PathOf("XunjiStoryMap.Install")),"fully removed");
        e=NewGame("settings");Put(e);
        var cfg=PathOf(Engine.Config);
        File.WriteAllText(cfg,"[Debug]\r\nEnabled = false\r\n[General]\r\n  Enabled = true  \r\n[UI]\r\nInkOverview = false\r\n",new UTF8Encoding(true));
        var orig=File.ReadAllBytes(cfg);Put(e,Op.Disable);Put(e,Op.Enable);
        Ok(orig.SequenceEqual(File.ReadAllBytes(cfg)),"BOM settings kept");
        var other=PathOf(@"BepInEx\plugins\other.dll");File.WriteAllText(other,"test");Put(e,Op.Uninstall);
        Ok(File.Exists(other)&&File.Exists(PathOf("winhttp.dll"))&&orig.SequenceEqual(File.ReadAllBytes(cfg)),"other mods kept");
        e=NewGame("disabled");Put(e);
        var cf=PathOf(Engine.Config);
        File.WriteAllText(cf,"[Debug]\nEnabled = true\n[General]\nEnabled = true\n");
        Put(e,Op.Disable);
        Ok(File.ReadAllText(cf)=="[Debug]\nEnabled = true\n[General]\nEnabled = false\n","only General switch changes");
        Directory.Move(PathOf("XunjiStoryMap.Install"),Path.Combine(work,"otherBackup"));
        Put(e,Op.Install,null,true);
        Ok(!e.Inspect().On,"adopt keeps disabled config");
        e=NewGame("migrate");
        Put(e);
        var stateDir=PathOf("XunjiStoryMap.Install");
        Directory.Move(stateDir,Path.Combine(work,"hidden"));
        Block(()=>Put(e),"never silently adopt");
        var old=File.ReadAllBytes(a[1]);var oldHash=Engine.Hash(old);
        var dll=PathOf(Engine.Plugin);
        var cur=File.ReadAllBytes(dll);
        File.WriteAllBytes(dll,old);Put(e,Op.Install,null,true);
        Ok(e.Inspect().Last=="R495"&&e.Inspect().CurrentVersion,"upgrade R495");
        Put(e,Op.Rollback);Ok(e.Inspect().Installed.StartsWith("R495")&&!e.Inspect().CurrentVersion,"rollback R495");
        Put(e);Put(e,Op.Uninstall);Ok(!File.Exists(dll)&&File.Exists(PathOf("winhttp.dll")),"complete uninstall not rollback");
        Directory.CreateDirectory(Path.GetDirectoryName(dll));File.WriteAllBytes(dll,cur);
        var b=Path.Combine(work,"旧解压目录");
        Directory.CreateDirectory(Path.Combine(b,"files",Path.GetDirectoryName(Engine.Plugin)));
        var path=Path.Combine(b,"files",Engine.Plugin);
        var snap=Encoding.UTF8.GetBytes("{\"Mortal.exe\":\"x\",\""+Engine.Plugin.Replace(@"\",@"\\")+"\":\""+oldHash+"\"}");
        File.WriteAllBytes(Path.Combine(b,"snapshot-before.json"),snap);
        File.WriteAllText(Path.Combine(b,"install-manifest.json"),"{\"gameDir\":\""+game.Replace(@"\",@"\\")+"\",\"snapshotSha256\":\""+Engine.Hash(snap)+"\",\"files\":[{\"action\":\"replaced\",\"sha256\":\""+Engine.Current+"\",\"oldSha256\":\""+oldHash+"\",\"rel\":\""+Engine.Plugin.Replace(@"\",@"\\")+"\"}]}");
        File.WriteAllText(path,"changed");
        Block(()=>Put(e,Op.Install,b),"refuse altered legacy backup");
        File.WriteAllBytes(path,old);Put(e,Op.Install,b);
        Ok(e.Inspect().CurrentVersion&&e.Inspect().Last=="R495","adopt R496 with previous");Image("rollback");
        Directory.Move(b,b+"已移动");string target=game.Replace("migrate","new-library");
        Directory.Move(Path.Combine(work,"migrate"),Path.Combine(work,"new-library"));game=target;
        e=new Engine(game);Put(e,Op.Rollback);Ok(Engine.Hash(File.ReadAllBytes(PathOf(Engine.Plugin)))==oldHash,"move library and archive before rollback");
        Put(e);var preview=e.Preview(Op.Uninstall);
        File.WriteAllText(PathOf(Engine.Plugin),"unknown");
        Block(()=>e.Apply(preview,Op.Uninstall),"changed DLL");
        File.WriteAllBytes(PathOf(Engine.Plugin),cur);
        File.WriteAllText(Path.Combine(Directory.GetParent(game).Parent.FullName,"appmanifest_1859910.acf"),"");
        Block(()=>Put(e),"wrong Steam identity");Put(e,Op.Uninstall);
        Ok(!File.Exists(PathOf(Engine.Plugin)),"uninstall after Steam update");
        e=NewGame("conflict");
        Directory.CreateDirectory(PathOf(@"BepInEx\core"));
        Block(()=>Put(e),"partial loader");
        File.WriteAllText(PathOf(@"BepInEx\core\BepInEx.Core.dll"),"6");
        Block(()=>Put(e),"loader 6");
        e=NewGame("manual6");
        ZipFile.ExtractToDirectory(a[2],game);
        start=Digest(game);Put(e);Ok(e.Inspect().Front=="5.4.23.6","reuse 5.4.23.6");Put(e,Op.Uninstall);Ok(start==Digest(game),"5.4.23.6 untouched");
        if(a.Length>=5){
            e=NewGame("legacy");Put(e);
            Directory.Move(PathOf("XunjiStoryMap.Install"),Path.Combine(work,"oldloader"));
            File.Delete(PathOf(Engine.Plugin));
            File.Delete(PathOf("winhttp.dll"));
            File.Copy(a[3],PathOf("version.dll"));
            Directory.CreateDirectory(Path.GetDirectoryName(PathOf(Engine.Old)));
            File.Copy(a[4],PathOf(Engine.Old));
            start=Digest(game);Put(e);
            Ok(!File.Exists(PathOf(Engine.Old))&&File.Exists(PathOf(Engine.Old+".xunji-disabled"))&&File.Exists(PathOf("version.dll.xunji-disabled")),"legacy proxy and 0.3.41 parked");
            Put(e,Op.Uninstall);Ok(start==Digest(game),"legacy proxy and 0.3.41 restored");
        }
        e=NewGame("second-download");Put(e);
        Directory.Move(PathOf("XunjiStoryMap.Install"),Path.Combine(work,"old backup"));
        Image("existing");
        using(var form=new Window(new[]{game})){
            form.TopLevel=false;form.Visible=true;
            var actions=form.Controls.OfType<Button>().ToList();
            Ok(actions.Any(c=>c.Text=="接入安装管理"&&c.Enabled)&&!actions.Any(c=>c.Text=="卸载"&&c.Visible),"unmanaged controls");
            var method=typeof(Window).GetMethod("Decision",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic);
            using(var dialog=(Form)method.Invoke(form,new object[]{"原来怎么安装的？","接管前先核对。","导入旧备份","只接管当前插件"})){
                Ok(dialog.CancelButton!=null&&dialog.Controls.OfType<Button>().Count(b=>b.DialogResult==DialogResult.Yes)==1,"migration actions");
            }
        }
        Put(e,Op.Install,null,true);Ok(e.Inspect().Last==""&&e.Inspect().Managed,"R496 no made-up rollback");
        Block(()=>Put(e,Op.Rollback),"no prior version");
#if FIXTURE
        e=NewGame("failure");start=Digest(game);
        Engine.Interrupt=Engine.Plugin;
        try{Put(e);}catch(IOException){}
        Engine.Interrupt=null;
        Ok(Digest(game)==start,"interrupted write restored");
        Engine.Interrupt="stop:"+Engine.Plugin;
        Put(e);
        Engine.Interrupt=null;
        e=new Engine(game);
        Ok(e.Inspect().Recover,"incomplete transaction recognized");
        Put(e,Op.Recover);
        Ok(start==Digest(game),"explicit recovery on reopen");
#endif
        Console.WriteLine("TOTAL "+passed);
    }
    [STAThread] static int Main(string[] args){
        try{Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);Tests(args);return 0;}
        catch(Exception ex){Console.Error.WriteLine(ex);return 1;}
    }
}
