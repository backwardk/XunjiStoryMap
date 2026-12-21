using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Net;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using System.Text;

[assembly: System.Runtime.Versioning.TargetFramework(".NETFramework,Version=v4.8")]
[assembly: AssemblyTitle("寻迹江湖 · 安装管理")]
[assembly: AssemblyProduct("寻迹江湖")]
[assembly: AssemblyVersion(Xunji.Setup.Engine.ReleaseVersion+".0")]
[assembly: AssemblyInformationalVersion(Xunji.Setup.Engine.ReleaseVersion)]
[assembly: AssemblyFileVersion(Xunji.Setup.Engine.ReleaseVersion+".503")]
namespace Xunji.Setup
{
    public sealed class Window:Form
    {
        readonly Color ink=Landscape.Black, red=Landscape.Cinnabar;
        string path;
        readonly string[] candidates;
        Label hero,version,loader,message,folderLabel,indicator;
        Button main,toggle,back,remove,refresh,browse;
        Engine.Status status;
        // 目录待选时浏览，空操作只复查。按钮文案不参与决策。
        Engine.Op? current;
        Panel notice;
        readonly Font regular=new Font("Microsoft YaHei UI",10);
        readonly float scale;
        int D(int x){return (int)Math.Round(x*scale);}
        Rectangle Box(int x,int y,int w,int h){return new Rectangle(D(x),D(y),D(w),D(h));}
        Font Ui(float px,bool bold=false){return new Font("Microsoft YaHei UI",px*scale,bold?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel);}
#if FIXTURE
        public static float LayoutScale;
#endif
        public Window(string[] folders)
        {
            Text="寻迹江湖  ·  安装管理";
            AutoScaleMode=AutoScaleMode.None;Font=regular;
            FormBorderStyle=FormBorderStyle.FixedSingle;MaximizeBox=false;StartPosition=FormStartPosition.CenterScreen;
            DoubleBuffered=true;BackColor=Landscape.Paper;ForeColor=ink;
            using(var g=CreateGraphics()){
                var area=Screen.PrimaryScreen.WorkingArea;
                scale=Math.Min(g.DpiX/96f,Math.Min((area.Height-65)/524f,(area.Width-30)/728f));
            }
#if FIXTURE
            if(LayoutScale>0)scale=LayoutScale;
#endif
            ClientSize=new Size(D(728),D(524));
            SuspendLayout();candidates=folders;
            indicator=LabelAt("●",32,147,24,38,14);
            hero=LabelAt("",56,146,490,40,19,true);
            Link("检查更新",582,150,113,CheckUpdates);
            LabelAt("游戏目录",34,204,92,40,14).ForeColor=Landscape.Bronze;
            folderLabel=LabelAt("",141,204,425,40,14);
            folderLabel.AutoEllipsis=true;folderLabel.Click+=(o,e)=>Browse();folderLabel.Cursor=Cursors.Hand;
            browse=ButtonAt("更改目录",588,207,106,33,Browse);
            LabelAt("游戏版本",34,253,93,34,14).ForeColor=Landscape.Bronze;
            version=LabelAt("",141,253,204,34,15,true);
            LabelAt("加载器",362,253,74,34,14).ForeColor=Landscape.Bronze;
            loader=LabelAt("",441,253,254,34,15,true);
            notice=new Panel{Bounds=Box(34,305,660,84),AutoScroll=true};
            Controls.Add(notice);
            message=LabelAt("",0,0,660,84,14);
            notice.Controls.Add(message);
            message.TextChanged+=(o,e)=>LayoutNotice();
            main=ButtonAt("",473,396,221,50,PrimaryAction);
            ((PaperButton)main).Primary=true;main.Font=Ui(17,true);main.TabIndex=0;
            toggle=ButtonAt("停用模组",34,400,115,42,()=>Run(status.On?Engine.Op.Disable:Engine.Op.Enable));
            back=ButtonAt("退回上一版",161,400,131,42,()=>Run(Engine.Op.Rollback));
            remove=ButtonAt("卸载",304,400,91,42,()=>Run(Engine.Op.Uninstall));
            refresh=ButtonAt("检查安装",34,400,130,42,Recheck);
            Link("安装说明与许可",19,481,146,ShowHelp);
            Link("复制检查结果",169,481,130,CopyReport);
            var note=LabelAt("操作前请退出《活侠传》",397,481,297,31,13);
            note.TextAlign=ContentAlignment.MiddleRight;note.ForeColor=Landscape.Bronze;
            ResumeLayout(false);
            if(folders.Length==1)path=folders[0];
            Inspect(null);
        }
        protected override void OnPaintBackground(PaintEventArgs e){
            base.OnPaintBackground(e);if(scale<=0)return;
            var g=e.Graphics;var save=g.Save();g.ScaleTransform(scale,scale);
            Landscape.Paint(g);
            using(var line=new Pen(Color.FromArgb(214,203,180))){
                foreach(int y in new[]{195,299,467})g.DrawLine(line,34,y,694,y);
                g.DrawLine(line,341,260,341,281);
            }
            g.Restore(save);
        }
        void LayoutNotice(){
            notice.AutoScrollPosition=Point.Empty;
            int width=notice.Width-SystemInformation.VerticalScrollBarWidth;
            int height=message.GetPreferredSize(new Size(width,0)).Height+D(4);
            message.Bounds=new Rectangle(0,0,width,Math.Max(height,notice.Height));
        }
        void PrimaryAction(){
            if(path==null){Browse();return;}
            if(!current.HasValue){Recheck();return;}
            Run(current.Value);
        }
        void Recheck(){Inspect("已检查本地文件。是否载入，请在游戏标题处查看。");}
        Label LabelAt(string t,int x,int y,int w,int h,float size=14,bool bold=false){
            var l=new Label{Text=t,Bounds=Box(x,y,w,h),UseMnemonic=false,TextAlign=ContentAlignment.MiddleLeft,
                UseCompatibleTextRendering=true,Font=Ui(size,bold)};
            Controls.Add(l);return l;
        }
        Button ButtonAt(string t,int x,int y,int w,int h,Action action){
            var b=new PaperButton{Text=t,Bounds=Box(x,y,w,h),ForeColor=ink,BackColor=BackColor,Font=Ui(14)};
            b.Click+=(o,e)=>{try{action();}catch(Exception err){Tell(err.Message);}};Controls.Add(b);return b;
        }
        void Link(string t,int x,int y,int w,Action action){
            var b=(PaperButton)ButtonAt(t,x,y,w,31,action);
            b.Quiet=true;b.ForeColor=red;b.Font=Ui(13);
        }
        void Tell(string t){MessageBox.Show(this,t,"寻迹江湖",MessageBoxButtons.OK,MessageBoxIcon.Information);}
        void Browse(){
            if(candidates.Length==0){SelectFolder();return;}
            var menu=new ContextMenuStrip();
            foreach(string dir in candidates)menu.Items.Add(dir.Replace("&","&&"),null,(o,e)=>{path=dir;Inspect(null);});
            menu.Items.Add("选择其他目录…",null,(o,e)=>SelectFolder());
            menu.Closed+=(o,e)=>BeginInvoke((Action)(()=>menu.Dispose()));
            menu.Show(browse,0,browse.Height);
        }
        void SelectFolder(){
            using(var f=new OpenFileDialog{Title="选择游戏目录里的 Mortal.exe",Filter="活侠传 |Mortal.exe"}){
                if(f.ShowDialog(this)!=DialogResult.OK)return;
                path=Path.GetDirectoryName(f.FileName);Inspect(null);
            }
        }
        void Inspect(string info){
            folderLabel.Text=path??"尚未选择";
            main.Enabled=false;refresh.Visible=path!=null;
            back.Visible=toggle.Visible=remove.Visible=false;
            hero.Text=message.Text="";status=null;current=null;
            version.Text=loader.Text="—";
            main.Text="检查安装";indicator.ForeColor=Landscape.Bronze;
            message.ForeColor=Color.FromArgb(87,75,58);
            if(path==null){
                hero.Text=candidates.Length>1?"找到多处安装":"选择游戏目录";
                message.Text="请选择 Steam 库中《活侠传》的 Mortal.exe。";
                main.Text="选择游戏目录";main.Enabled=true;return;
            }
            try{
                var s=status=new Engine(path).Inspect();
                if(s.Recover){
                    hero.Text="上次操作未完成";message.Text=s.Advice;
                    main.Text="恢复原文件";main.Enabled=true;current=Engine.Op.Recover;return;
                }
                bool broken=s.Managed&&(!s.HasPlugin||!s.HasConfig||s.Front=="缺少");
                hero.Text=s.Failure!=""?"请先核对安装环境":broken?"需要修复":
                    s.CanImport?"已安装 "+s.Installed.Split(' ')[0]+"  ·  可接入新版管理":
                    s.Managed?(s.CurrentVersion?"已安装":"已安装 "+s.Installed.Split(' ')[0])+(s.On?"  ·  已开启":"  ·  已停用"):"可以安装";
                indicator.ForeColor=s.Failure!=""?red:broken||s.Advice!=""||s.Front=="旧入口"?Landscape.Bronze:Landscape.Green;
                version.Text="Build "+(s.Game??"未核实");
                loader.Text=s.Front=="缺少"?(s.Failure==""?"随包安装  5.4.23.5":"缺少"):s.Front==null?"待核对":s.Front=="旧入口"?"旧入口 version.dll":"BepInEx  "+s.Front;
                string explanation=s.CanImport?
                    (s.CurrentVersion?"现有插件可以继续使用。需要管理开关或回退时，再接入安装器。":"可保留原配置并更新插件。")+
                    "\n已用模组管理器安装的玩家，请继续用原工具更新。":
                    s.Front=="缺少"?"将一并安装 BepInEx 5.4.23.5，无需另行下载。":
                    s.Front=="旧入口"?"旧入口可能无法从 Steam 加载，切换前会单独确认。":
                    s.Managed?"保留个人设置。退回或卸载模组不会撤销已保存的剧情。":"已找到可用的加载器，安装时会沿用原件。";
                // 阻塞原因优先。复查成功之类的提示不能挤掉问题和处理办法。
                string note=s.Failure!=""?s.Failure:info;
                message.Text=String.Join("\n",new[]{note,s.Advice.TrimEnd(),s.Failure==""?explanation:null}
                    .Where(t=>!String.IsNullOrEmpty(t)));
                if(s.Failure!=""||s.Advice!="")message.ForeColor=red;
                main.Enabled=true;
                if(s.Failure=="" && (!s.Managed || broken || !s.CurrentVersion || s.Front=="旧入口")){
                    current=Engine.Op.Install;
                    main.Text=s.CanImport?(s.CurrentVersion?"接入安装管理":"更新并接入管理"):
                        s.Front=="旧入口"?"核对启动入口":!s.Managed?"安装寻迹江湖":broken?"修复安装":"更新插件";
                }
                refresh.Visible=!s.Managed&&current.HasValue;
                toggle.Visible=remove.Visible=s.Managed;
                toggle.Enabled=s.Managed && s.HasConfig && s.HasPlugin && (s.On || s.Failure=="");
                toggle.Text=s.On?"停用模组":"开启模组";
                back.Visible=s.Managed&&s.Last!="";
                back.Enabled=s.Managed&&s.HasPlugin&&s.Failure==""&&s.Last!=""&&s.Front!="缺少"&&s.Front!="旧入口";
                if(s.Last!="")back.Text="退回 "+s.Last;
                remove.Left=s.Last!=""?D(304):D(161);
            }catch(Exception e){
                current=null;status=null;toggle.Visible=remove.Visible=back.Visible=false;
                main.Text="检查安装";hero.Text="请核对安装目录";indicator.ForeColor=red;message.Text=e.Message;
                main.Enabled=true;refresh.Visible=false;
            }
        }
        internal Form Decision(string title,string text,string positive,string secondary=null){
            var f=new Form{Text="寻迹江湖",ClientSize=new Size(D(568),D(336)),Font=regular,ShowInTaskbar=false,
                StartPosition=FormStartPosition.CenterParent,FormBorderStyle=FormBorderStyle.FixedDialog,
                MaximizeBox=false,MinimizeBox=false,BackColor=Landscape.Paper,AutoScaleMode=AutoScaleMode.None};
            f.Controls.Add(new Panel{BackColor=red,Bounds=Box(0,0,568,4)});
            f.Controls.Add(new Label{Text=title,Bounds=Box(25,19,518,37),Font=Ui(20,true),ForeColor=ink,TextAlign=ContentAlignment.MiddleLeft});
            var area=new Panel{Bounds=Box(26,70,518,183),AutoScroll=true};
            var body=new Label{AutoSize=true,MaximumSize=new Size(D(490),0),Font=Ui(15),ForeColor=ink,
                UseMnemonic=false,Text=text.Replace("\r","").Trim()};
            area.Controls.Add(body);
            f.Controls.Add(area);
            var cancel=new PaperButton{Text="取消",Bounds=Box(25,270,92,42),Font=Ui(14),DialogResult=DialogResult.Cancel,TabIndex=0};
            f.Controls.Add(cancel);f.CancelButton=cancel;
            if(secondary!=null)f.Controls.Add(new PaperButton{Text=secondary,Bounds=Box(158,270,184,42),Font=Ui(14),DialogResult=DialogResult.No,TabIndex=1});
            f.Controls.Add(new PaperButton{Text=positive,Bounds=Box(355,270,187,42),Font=Ui(15,true),Primary=true,DialogResult=DialogResult.Yes,TabIndex=2});
            f.ActiveControl=cancel;
            return f;
        }
        void Run(Engine.Op op){
            string dir=path;var engine=new Engine(dir);
            if(status==null)return;
            string source=null;bool adopt=false;
            if(op==Engine.Op.Install && status.CanImport){
                DialogResult pick;
                using(var dialog=Decision("原来怎么安装的？",
                    "用旧版「寻迹江湖.cmd」安装的玩家，请选择原来的解压文件夹，导入能核对的上一版备份。\n\n自己手动安装或已找不到备份，可只接管当前插件。丢失的历史版本无法找回。\n\n用 GMM 等管理器安装的玩家请取消，继续使用原工具。",
                    "导入旧备份","只接管当前插件"))pick=dialog.ShowDialog(this);
                if(pick==DialogResult.Cancel)return;
                if(pick==DialogResult.Yes){
                    using(var f=new FolderBrowserDialog{Description="选择原安装包解压目录，里面应有 backups 文件夹",ShowNewFolderButton=false}){
                        if(f.ShowDialog(this)!=DialogResult.OK)return;source=f.SelectedPath;
                    }
                }else adopt=true;
            }
            var plan=engine.Preview(op,source,adopt);
            if(plan.Changes==0 && op!=Engine.Op.Recover){Inspect(plan.Result);return;}
            string action=op==Engine.Op.Uninstall?"卸载寻迹江湖":op==Engine.Op.Rollback?back.Text:
                op==Engine.Op.Enable?"开启模组":op==Engine.Op.Disable?"停用模组":
                op==Engine.Op.Recover?"恢复原文件":status.CanImport?"接入安装管理":
                status.Front=="旧入口"?"切换启动入口":status.Managed?"更新或修复安装":"安装寻迹江湖";
            using(var dialog=Decision("确认"+action,dir+"\n\n"+plan.Details,action))
                if(dialog.ShowDialog(this)!=DialogResult.Yes)return;
            try{var result=engine.Apply(plan,op,source,adopt);Inspect(result);}
            catch{Inspect(null);throw;}
        }
        void CopyReport(){
            var s=status;if(s==null||s.Recover){Tell("请先选择可检查的目录。");return;}
            Clipboard.SetText(ReportText(s));
            Tell("已复制版本和状态，不含路径、日志或存档。");
        }
        static string ReportText(Engine.Status s){
            return "寻迹江湖安装器 "+Engine.DisplayVersion+" / Build "+(s.Game??"未核实")+" / BepInEx "+(s.Front??"待核对")+" / "+s.Installed+
                (s.HasConfig?(s.On?" / 开启":" / 关闭"):" / 无配置")+"\n"+s.Advice+(s.Failure==""?"":"安装检查未通过");
        }
        bool checking;
        class Release {
            public string tag_name {get;set;}
            public bool draft {get;set;}
            public bool prerelease {get;set;}
        }
        // 仅比较 GitHub 正式版本，修订号不代表主版本、次版本或补丁号。
        public static Version Latest(string text){
            var entry=new JavaScriptSerializer().Deserialize<Release>(text);
            if(entry==null||entry.draft||entry.prerelease||entry.tag_name==null)throw new InvalidDataException();
            var tag=entry.tag_name;
            if(tag=="v0.4.0-r497")return new Version(0,4,0);
            Version version;
            if(!Regex.IsMatch(tag,@"\Av(0|[1-9]\d*)\.(0|[1-9]\d*)\.(0|[1-9]\d*)\z")||
               !Version.TryParse(tag.Substring(1),out version))throw new InvalidDataException();
            return version;
        }
        async void CheckUpdates(){
            if(checking)return;
            checking=true;
            string msg;
            try{
                Version latest=await Task.Run(()=>{
                    var req=(HttpWebRequest)WebRequest.Create("https://api.github.com/repos/backwardk/XunjiStoryMap/releases/latest");
                    req.UserAgent="XunjiStoryMap-Setup/"+Engine.ReleaseVersion;
                    req.Timeout=req.ReadWriteTimeout=8000;
                    req.AllowAutoRedirect=false;
                    ServicePointManager.SecurityProtocol=SecurityProtocolType.Tls12;
                    using(var response=req.GetResponse())using(var reader=new StreamReader(response.GetResponseStream()))
                        return Latest(reader.ReadToEnd());
                });
                var local=new Version(Engine.ReleaseVersion);
                msg=latest>local?"发现 v"+latest+"。下载前请核对游戏 Build。":latest==local?
                    "安装器 "+Engine.DisplayVersion+" 已是当前版本。":"当前公开版为 v"+latest+"，本机安装器版本更高。";
            }catch{msg="暂时无法查询 GitHub，不影响离线安装。";}
            finally{checking=false;}
            if(IsDisposed||Disposing)return;
            if(MessageBox.Show(this,msg+"\n要打开官方发布页吗？","检查更新",MessageBoxButtons.YesNo,
                MessageBoxIcon.Information,MessageBoxDefaultButton.Button2)==DialogResult.Yes){
                try{Process.Start(new ProcessStartInfo("https://github.com/backwardk/XunjiStoryMap/releases"){UseShellExecute=true});}
                catch{Tell("请访问 https://github.com/backwardk/XunjiStoryMap/releases");}
            }
        }
        void ShowHelp(){
            using(var f=new Form{Text="安装说明与许可",ClientSize=new Size(710,510),StartPosition=FormStartPosition.CenterParent}){
                var txt=new StringBuilder();
                using(var z=new ZipArchive(typeof(Engine).Assembly.GetManifestResourceStream("payload"),ZipArchiveMode.Read))
                foreach(var e in z.Entries.Where(x=>x.FullName.StartsWith("docs/"))){
                    using(var r=new StreamReader(e.Open()))txt.AppendLine(e.Name).AppendLine().AppendLine(r.ReadToEnd()).AppendLine();
                }
                f.Controls.Add(new TextBox{Dock=DockStyle.Fill,Multiline=true,ReadOnly=true,Font=regular,ScrollBars=ScrollBars.Vertical,
                    Text=txt.ToString().Replace("\r","").Replace("\n",Environment.NewLine)});
                f.ShowDialog(this);
            }
        }
        [STAThread] static void Main(){
            Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
            try{Application.Run(new Window(Engine.Locations()));}
            catch(Exception e){MessageBox.Show(e.GetBaseException().Message,"寻迹江湖");}
        }
    }
}
