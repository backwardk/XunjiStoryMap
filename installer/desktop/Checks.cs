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
            if(name=="rollback")Ok(actions.Any(b=>b.Text=="退回 v0.4.0"&&b.Enabled),"visible rollback action");
            using(var bmp=new Bitmap(f.Width,f.Height)){
                f.DrawToBitmap(bmp,new Rectangle(0,0,bmp.Width,bmp.Height));bmp.Save(Path.Combine(work,name+".png"));
            }
        }
    }
    const System.Reflection.BindingFlags PrivateInstance=System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic;
    static T Field<T>(Window f,string name){return (T)typeof(Window).GetField(name,PrivateInstance).GetValue(f);}
    static void Invoke(Window f,string name,params object[] args){typeof(Window).GetMethod(name,PrivateInstance).Invoke(f,args);}
    static void FakeModule(string folder,string name){
        // 只构造同名空程序集，验证识别与提示，不充当真实同开证据。
        Directory.CreateDirectory(folder);
        var ab=AppDomain.CurrentDomain.DefineDynamicAssembly(new System.Reflection.AssemblyName(name),
            System.Reflection.Emit.AssemblyBuilderAccess.Save,folder);
        ab.DefineDynamicModule(name,name+".dll");ab.Save(name+".dll");
    }
    static void ActionCheck(string label,Op? action,string caption){
        var original=Digest(game);
        using(var form=new Window(new[]{game})){
            form.TopLevel=false;form.Visible=true;
            var primary=Field<Button>(form,"main");
            Ok(primary.Enabled && primary.Text==caption && Field<Op?>(form,"current")==action,label+" state");
            primary.Text="另一种说法";
            if(action==null){
                var msg=Field<Label>(form,"message");
                Invoke(form,"Recheck");var want=msg.Text;primary.Text="只检查文件";
                Invoke(form,"PrimaryAction");
                Ok(want==msg.Text && primary.Text=="检查安装",label+" reworded recheck");
            }else Ok(Field<Op?>(form,"current")==action,label+" reworded action");
        }
        Ok(original==Digest(game),label+" read-only");
    }
    static void ConflictPage(string name){
        using(var f=new Window(new[]{game})){
            f.TopLevel=false;f.Visible=true;Invoke(f,"Recheck");f.PerformLayout();
            var m=Field<Label>(f,"message");var panel=Field<Panel>(f,"notice");
            var text=m.Text;
            Ok(text.StartsWith("检测到 BepInEx 6") && text.Contains("Enabled") &&
                text.Contains("若用 3.9.1") && text.Contains("若用 LOMSave2") &&
                text.IndexOf("自由存档")==text.LastIndexOf("自由存档") && !text.Contains("已检查本地"),name+" stacked warnings");
            Ok(m.Top==0 && m.Bottom<=panel.ClientSize.Height && !panel.HorizontalScroll.Visible &&
                m.Height>=m.GetPreferredSize(new Size(m.Width,0)).Height && panel.Bottom<Field<Button>(f,"main").Top,name+" no clipped warnings");
            var method=typeof(Window).GetMethod("ReportText",System.Reflection.BindingFlags.Static|System.Reflection.BindingFlags.NonPublic);
            string report=(string)method.Invoke(null,new object[]{Field<Engine.Status>(f,"status")});
            Ok(report.Contains("安装检查未通过")&&!report.Contains(game)&&!report.Contains("测试 游戏")&&!report.Contains(@":\"),name+" path-free report");
            using(var bmp=new Bitmap(f.Width,f.Height)){
                f.DrawToBitmap(bmp,new Rectangle(0,0,bmp.Width,bmp.Height));bmp.Save(Path.Combine(work,name+".png"));
            }
        }
    }
    // 用已发布的安装器实际生成管理记录，再以本版读取。只对临时游戏目录执行。
    static string OldRecord(string b,string installed,string oldHash){
        Directory.CreateDirectory(Path.Combine(b,"files",Path.GetDirectoryName(Engine.Plugin)));
        var path=Path.Combine(b,"files",Engine.Plugin);
        var snap=Encoding.UTF8.GetBytes("{\"Mortal.exe\":\"x\",\""+Engine.Plugin.Replace(@"\",@"\\")+"\":\""+oldHash+"\"}");
        File.WriteAllBytes(Path.Combine(b,"snapshot-before.json"),snap);
        File.WriteAllText(Path.Combine(b,"install-manifest.json"),"{\"gameDir\":\""+game.Replace(@"\",@"\\")+"\",\"snapshotSha256\":\""+Engine.Hash(snap)+"\",\"files\":[{\"action\":\"replaced\",\"sha256\":\""+installed+"\",\"oldSha256\":\""+oldHash+"\",\"rel\":\""+Engine.Plugin.Replace(@"\",@"\\")+"\"}]}");
        return path;
    }
    static void ImportedState(string input,string label,string expected,string previous,string earlier){
        var version=label=="v0.4.1"?label:"v0.4.0";
        var file=Path.GetFullPath(input);
        Ok(Engine.Hash(File.ReadAllBytes(file))==expected,"known setup "+label);
        var old=System.Reflection.Assembly.LoadFrom(file).GetType("Xunji.Setup.Engine",true);
        var e=NewGame("adopt-"+label);
        var plugin=PathOf(Engine.Plugin);
        Directory.CreateDirectory(Path.GetDirectoryName(plugin));
        File.Copy(previous,plugin);
        var folder=Path.Combine(work,"prev-"+label);
        var record=OldRecord(folder,Engine.Hash(File.ReadAllBytes(plugin)),Engine.Hash(File.ReadAllBytes(earlier)));
        File.Copy(earlier,record);
        var engine=Activator.CreateInstance(old,game);
        var op=old.GetNestedType("Op");
        foreach(string action in new[]{"Install","Disable"}){
            var value=Enum.Parse(op,action);
            var preview=old.GetMethod("Preview").Invoke(engine,new object[]{value,folder,false});
            old.GetMethod("Apply").Invoke(engine,new object[]{preview,value,folder,false});
        }
        string before=Digest(game);var s=e.Inspect();
        Ok(s.Managed&&!s.CurrentVersion&&!s.On&&s.Last=="R495"&&s.Installed.StartsWith(version) &&
            e.Preview(Op.Install).Changes==2&&Digest(game)==before,label+" read old settings and backup");
        ActionCheck(label+" upgrade",Op.Install,"更新插件");
        if(label=="v0.4.0")Image("upgrade");
        Put(e);
        Ok(e.Inspect().CurrentVersion&&!e.Inspect().On&&e.Inspect().Last==version&&
            e.Preview(Op.Install).Changes==0,label+" upgrade keeps switch and backup");
        Put(e,Op.Rollback);
        Ok(!e.Inspect().On&&Digest(game)==before,label+" exact rollback including older history");
        Put(e,Op.Rollback);
        Ok(!e.Inspect().On&&File.ReadAllBytes(plugin).SequenceEqual(File.ReadAllBytes(previous)),label+" rollback R495");
        Put(e,Op.Rollback);
        Ok(!e.Inspect().On&&e.Inspect().Last==""&&File.ReadAllBytes(plugin).SequenceEqual(File.ReadAllBytes(earlier)),label+" rollback R491");
        Put(e,Op.Uninstall);
        Ok(!File.Exists(plugin)&&File.Exists(PathOf(Engine.Config)),label+" remove keeps changed config");
    }
    static void ExtraCases(){
        var e=NewGame("both");
        Put(e);var config=PathOf(Engine.Config);var cfg=File.ReadAllBytes(config);
        File.AppendAllText(config,"\n[Preserved]\nKeepMe=1\n");
        var ap=e.Preview(Op.Uninstall);
        File.AppendAllText(config,"\n[Other]\nOther=1\n");
        Block(()=>e.Apply(ap,Op.Uninstall),"stale preserved config rejected");
        Ok(ap.Details==e.Preview(Op.Uninstall).Details,"even unchanged preview wording requires fresh approval");
        File.WriteAllBytes(config,cfg);
        Put(e,Op.Disable);
        string mods=PathOf(@"BepInEx\plugins");
        FakeModule(mods,"LOMSave2");FakeModule(mods,"LOMAssistant");
        File.Copy(Path.Combine(mods,"LOMSave2.dll"),Path.Combine(mods,"copy.dll"));
        var s=e.Inspect();
        Ok(s.Advice.Contains("咖啡伴侣")&&s.Failure==""&&s.Advice.Contains("自由存档"),"assembly names only advise");
        File.WriteAllText(PathOf(@"BepInEx\core\BepInEx.Core.dll"),"test");
        Block(()=>Put(e,Op.Enable),"no enabling in incompatible environment");
        File.WriteAllText(config,"[General]\nEnabled = ?\n");
        ActionCheck("wrong loader and config",null,"检查安装");
        ConflictPage("conflict");
#if FIXTURE
        try{
            foreach(int percent in new[]{125,150}){
                Window.LayoutScale=percent/100f;ConflictPage("conflict-"+percent);
                Image("disabled-"+percent);
            }
        }finally{Window.LayoutScale=0;}
#endif
        using(var f=new Window(new[]{game})){
            f.TopLevel=false;f.Visible=true;
            var start=Digest(game);
            var longPath=game+new string('长',145);
            var dialog=typeof(Window).GetMethod("Decision",PrivateInstance);
            using(var d=(Form)dialog.Invoke(f,new object[]{"确认安装",longPath+"\n"+String.Join("\n",Enumerable.Repeat("保留配置。",9)),"安装",null})){
                d.TopLevel=false;d.Visible=true;d.PerformLayout();
                var sc=d.Controls.OfType<Panel>().Single(n=>n.AutoScroll);
                var text=sc.Controls.OfType<Label>().Single();
                Ok(text.Text.StartsWith(longPath)&&!text.AutoEllipsis&&text.AutoSize&&
                    sc.VerticalScroll.Visible&&text.Width<=sc.ClientSize.Width&&d.CancelButton==d.ActiveControl,"full path and safe cancel focus");
                d.CancelButton.PerformClick();
                Ok(d.DialogResult==DialogResult.Cancel&&Digest(game)==start,"cancel leaves files intact");
            }
            string dir=game;
            var clean=NewGame("other-library");
            using(var multi=new Window(new[]{game,dir})){
                Ok(Field<string>(multi,"path")==null && Field<Button>(multi,"main").Text=="选择游戏目录","multiple libraries require choice");
            }
            var path=typeof(Window).GetField("path",PrivateInstance);
            path.SetValue(f,game);Invoke(f,"Inspect",new object[]{null});
            Ok(Field<Op?>(f,"current")==Op.Install&&Field<Label>(f,"message").Text.IndexOf("自由存档")<0 &&
                !Field<Button>(f,"remove").Visible,"switch clears old warning and management");
            path.SetValue(f,dir);Invoke(f,"Inspect",new object[]{null});
            Ok(Field<Op?>(f,"current")==null&&Field<Label>(f,"message").Text.StartsWith("检测到 BepInEx 6")&&
                !Field<Button>(f,"toggle").Enabled&&start==Digest(dir),"switch back blocks install");
            Ok(!clean.Inspect().Managed&&!File.Exists(PathOf(Engine.Plugin)),"other directory untouched");
        }
        e=NewGame("invalid-dir");
        File.Delete(PathOf("Mortal.exe"));
        ActionCheck("invalid directory",null,"检查安装");
        e=NewGame("no-loader");
        FakeModule(PathOf(@"BepInEx\plugins"),"ForeignExample");
        ActionCheck("other plugin without loader",null,"检查安装");
        Block(()=>Put(e),"no loader replacement with other plugin");
    }
    static string PathOf(string r){return Path.Combine(game,r);}
    static void Tests(string[] a){
        if(a.Length==5 && a[0]=="--upgrade041"){
            work=Path.GetFullPath(a[1]);
            if(Directory.Exists(work))throw new Exception("work must be new");
            var fresh=NewGame("fresh");
            var pristine=Digest(game);
            Put(fresh);
            Ok(fresh.Inspect().CurrentVersion&&fresh.Inspect().On&&fresh.Preview(Op.Install).Changes==0,"fresh install and repeat");
            Put(fresh,Op.Uninstall);
            Ok(pristine==Digest(game),"fresh uninstall");
            ImportedState(a[2],"v0.4.1","44B09B8DEBE9FEBF0D9C1342B1BFEED53D4B5E9D8A5533C3F14619011F8DD7F2",a[3],a[4]);
            return;
        }
        if(a.Length!=9)throw new ArgumentException("需要临时目录、R495、前置、旧入口、旧插件、R497 和 v0.4.0 安装器、R496 和 R491 玩家 DLL。");
        work=Path.GetFullPath(a[0]);
        if(Directory.Exists(work))throw new Exception("work must be new");
        Directory.CreateDirectory(work);
        var here=new Version(Engine.ReleaseVersion);
        Ok(Window.Latest("{\"tag_name\":\"v0.4.0-r497\"}")==new Version(0,4,0),"former stable tag");
        Ok(Window.Latest("{\"tag_name\":\"v0.4.0\"}")<here,"older published release");
        Ok(Window.Latest("{\"tag_name\":\"v"+here+"\"}")==here,"stable release");
        Ok(Window.Latest("{\"tag_name\":\"v"+new Version(here.Major,here.Minor,here.Build+1)+"\"}")>here,"patch update");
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
        ActionCheck("fresh install",Op.Install,"安装寻迹江湖");
        var plan=e.Preview(Op.Install);Ok(plan.Changes==23&&start==Digest(game),"preview only");
        Put(e);var s=e.Inspect();Ok(s.Managed&&s.CurrentVersion&&s.On&&s.Front=="5.4.23.5","install");
        Image("installed");
        ActionCheck("installed",null,"检查安装");
        Ok(e.Preview(Op.Install).Changes==0,"same version");
        Put(e,Op.Disable);Ok(!e.Inspect().On,"disable");Put(e,Op.Enable);
        File.Delete(PathOf(Engine.Plugin));ActionCheck("missing DLL",Op.Install,"修复安装");Put(e);Ok(e.Inspect().On&&e.Inspect().CurrentVersion,"repair missing dll");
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
        Directory.CreateDirectory(Path.GetDirectoryName(dll));File.Copy(a[7],dll);
        Ok(Engine.Hash(File.ReadAllBytes(dll))==Engine.PreviousRelease,"verified R496 plugin");
        var b=Path.Combine(work,"旧解压目录");
        var path=OldRecord(b,Engine.PreviousRelease,oldHash);
        File.WriteAllText(path,"changed");
        Block(()=>Put(e,Op.Install,b),"refuse altered legacy backup");
        File.WriteAllBytes(path,old);Put(e,Op.Install,b);
        Ok(e.Inspect().CurrentVersion&&e.Inspect().Last=="v0.4.0","adopt R496 with previous");Image("rollback");
        Directory.Move(b,b+"已移动");string target=game.Replace("migrate","new-library");
        Directory.Move(Path.Combine(work,"migrate"),Path.Combine(work,"new-library"));game=target;
        e=new Engine(game);Put(e,Op.Rollback);
        Ok(Engine.Hash(File.ReadAllBytes(PathOf(Engine.Plugin)))==Engine.PreviousRelease&&e.Inspect().Last=="R495","restore R496 first");
        Put(e,Op.Rollback);Ok(Engine.Hash(File.ReadAllBytes(PathOf(Engine.Plugin)))==oldHash,"move library and archive before rollback");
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
            ActionCheck("old proxy",Op.Install,"核对启动入口");
            start=Digest(game);Put(e);
            Ok(!File.Exists(PathOf(Engine.Old))&&File.Exists(PathOf(Engine.Old+".xunji-disabled"))&&File.Exists(PathOf("version.dll.xunji-disabled")),"legacy proxy and 0.3.41 parked");
            Put(e,Op.Uninstall);Ok(start==Digest(game),"legacy proxy and 0.3.41 restored");
        }
        e=NewGame("second-download");Put(e);
        Directory.Move(PathOf("XunjiStoryMap.Install"),Path.Combine(work,"old backup"));
        Image("existing");
        ActionCheck("unmanaged",Op.Install,"接入安装管理");
        using(var form=new Window(new[]{game})){
            form.TopLevel=false;form.Visible=true;
            var actions=form.Controls.OfType<Button>().ToList();
            Ok(actions.Any(c=>c.Text=="接入安装管理"&&c.Enabled)&&!actions.Any(c=>c.Text=="卸载"&&c.Visible),"unmanaged controls");
            var method=typeof(Window).GetMethod("Decision",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic);
            using(var dialog=(Form)method.Invoke(form,new object[]{"原来怎么安装的？","接管前先核对。","导入旧备份","只接管当前插件"})){
                Ok(dialog.CancelButton!=null&&dialog.Controls.OfType<Button>().Count(b=>b.DialogResult==DialogResult.Yes)==1,"migration actions");
            }
        }
        Put(e,Op.Install,null,true);Ok(e.Inspect().Last==""&&e.Inspect().Managed,"same plugin no made-up rollback");
        Block(()=>Put(e,Op.Rollback),"no prior version");
        ExtraCases();
        {
            ImportedState(a[5],"R497","86833104C48263E880854DFFC6B788A76594CF26FB8CB078882644FB530A9C83",a[1],a[8]);
            ImportedState(a[6],"v0.4.0","3ACD64689A93EC378CB9B47445CBB29DC03CB6AFEE1B4E3AF654B126CED2268C",a[1],a[8]);
        }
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
        ActionCheck("interrupted",Op.Recover,"恢复原文件");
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
