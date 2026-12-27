using System;
using System.IO;
using BepInEx;
using BepInEx.Configuration;
using UnityEngine;
using Xunji.ExecutionHost;
using Xunji.ExecutionNative;
using Xunji.Product;
using Xunji.ProductHost;
namespace Xunji.ExecutionNative
{
    public sealed partial class NativeMenuExecutionAdapter
    {
        internal NativeExecutionConnection NewCharacterConnection=>connection;
    }
    public sealed partial class NativeExecutionConnection
    {
        // SLIM-01：唯一接入口。版本门已过才调用；构造函数里原有的 Build/版本/游戏程序集身份核对照旧执行。
        internal static NativeExecutionConnection AttachTested(BeaconCatalog catalog,Action<string> status,Func<bool> versionOpen)
        {
            if(versionOpen==null || !versionOpen())throw new InvalidOperationException("游戏版本未核定，不接入");
            return new NativeExecutionConnection(catalog,status);
        }
        internal void EnterNewCharacter(Xunji.Execution.EntryTarget target,Func<bool> opening,Action<Mortal.Core.GameSave,RuntimeAttachment> configure)
        {
            if(RetainOriginForValidation || port.IsNewCharacterOpening!=null || !opening())
                throw new InvalidOperationException("新人物开场已改变。");
            port.IsNewCharacterOpening=opening;port.ConfigureNewCharacter=configure;
            try{Enter(target);}
            finally{port.IsNewCharacterOpening=null;port.ConfigureNewCharacter=null;}
        }
    }
}
namespace Xunji.StoryMap
{
    // 执行桥 → 适配器 → 原菜单。和正式宿主的工厂相同，只把票换成版本门。
    internal sealed class StoryMapFactory:IHostFactory<NativeMenuExecutionAdapter>
    {
        private sealed class Bridge:IHostBridge
        {
            internal readonly NativeExecutionConnection Connection;
            private readonly BattleAssist assist;
            internal Bridge(NativeExecutionConnection connection,BattleAssist battleAssist){Connection=connection;assist=battleAssist;}
            public bool CanDetach=>Connection.CanDetach;
            public void Tick()=>Connection.Tick();
            public void Dispose()
            {
                Connection.Dispose();
                if(ReferenceEquals(assist,null))return;
                Connection.StoryHandedOff-=assist.Arm;
                Connection.StoryStarted-=assist.ObserveScript;
                Connection.BeforeAllegiance-=assist.BeforeAllegiance;
                assist.StoryConnection=null;
                Connection.ExternalLoadStarting-=assist.Clear;
                assist.Release();
            }
        }
        private sealed class Menu:IHostMenu,IHostEntryGate
        {
            private readonly ProductMenuHost host;private readonly ExecutionEntryGate gate;
            private readonly NewCharacterJourney newCharacter;
            internal Menu(ProductMenuHost owned,ExecutionEntryGate entry,NewCharacterJourney journey){host=owned;gate=entry;newCharacter=journey;}
            public void Tick(){host.Tick();newCharacter.Tick();}
            public void SetEntryOpen(bool open){gate.Open=open;if(!open)newCharacter.Cancel();}
            public void Dispose(){newCharacter.Cancel();host.Dispose();}
        }
        private readonly Action<string> log;private readonly Func<bool> versionOpen;private BeaconCatalog catalog;
        internal bool AssistConflict {get;private set;}
        internal StoryMapFactory(Action<string> logger,Func<bool> open){log=logger;versionOpen=open;}
        internal static byte[] CatalogBytes()
        {
            using(var stream=typeof(StoryMapFactory).Assembly.GetManifestResourceStream("Xunji.Catalog.json"))
            {
                if(stream==null)throw new InvalidDataException("目录资料缺失");
                using(var memory=new MemoryStream()){stream.CopyTo(memory);return memory.ToArray();}
            }
        }
        public IHostBridge Attach()
        {
            ExecutionOwnerGuard.Require();
            catalog=BeaconCatalog.Read(CatalogBytes());
            var connection=NativeExecutionConnection.AttachTested(catalog,log,versionOpen);
            // 初始化尚未返回时，宿主还拿不到桥。后续步骤失败，在这里撤回已安装的监听。
            BattleAssist assist=null;
            try
            {
                connection.ExternalLoadStarting=NativeMenuSnapshot.WorldChanging;
                assist=BattleAssist.Install(versionOpen,log,out bool conflict);
                AssistConflict=conflict;
                if(assist!=null)
                {
                    connection.StoryHandedOff=assist.Arm;
                    connection.StoryStarted=assist.ObserveScript;
                    connection.BeforeAllegiance=assist.BeforeAllegiance;
                    assist.StoryConnection=connection;
                    connection.ExternalLoadStarting+=assist.Clear;
                }
                return new Bridge(connection,assist);
            }
            catch
            {
                try{connection.Dispose();}
                catch(Exception error){log?.Invoke("接入失败后执行监听未清理："+error.Message);}
                try{assist?.Release();}
                catch(Exception error){log?.Invoke("接入失败后战斗监听未清理："+error.Message);}
                throw;
            }
        }
        public NativeMenuExecutionAdapter CreateAdapter(IHostBridge bridge)=>new NativeMenuExecutionAdapter(((Bridge)bridge).Connection,catalog);
        public IHostMenu CreateMenu(NativeMenuExecutionAdapter adapter)
        {
            var gate=new ExecutionEntryGate(adapter,versionOpen);
            var journey=new NewCharacterJourney(adapter.NewCharacterConnection,()=>gate.Open && versionOpen());
            return new Menu(new ProductMenuHost(log,gate,null,journey),gate,journey);
        }
    }
    // 版本不符时在画面上提示一次，几秒后消失。
    internal sealed class StoryMapNotice:MonoBehaviour
    {
        internal string Text;private float until=-1;private GUIStyle style;
        private void Update(){if(until<0)until=Time.realtimeSinceStartup+8;if(Time.realtimeSinceStartup>until)Destroy(gameObject);}
        private void OnGUI()
        {
            if(string.IsNullOrEmpty(Text))return;
            if(style==null)style=new GUIStyle(GUI.skin.box){fontSize=Math.Max(16,Screen.height/45),wordWrap=true,alignment=TextAnchor.MiddleCenter};
            var w=Screen.width*.5f;GUI.Box(new Rect((Screen.width-w)/2,Screen.height*.06f,w,Math.Max(62,Screen.height*.07f)),Text,style);
        }
        internal static StoryMapNotice Show(string text)
        {var holder=new GameObject("Xunji_StoryMapNotice");holder.hideFlags=HideFlags.HideAndDontSave;DontDestroyOnLoad(holder);var notice=holder.AddComponent<StoryMapNotice>();notice.Text=text;return notice;}
    }
    // SLIM-01：唯一插件。测试和玩家用同一个 DLL、同一条路径；Debug/Diagnostics 只多写诊断日志，不改行为。
    [BepInPlugin("local.mortal.storymap.xunji","寻迹江湖","0.5.0")]
    [BepInProcess("Mortal.exe")]
    public sealed class StoryMapPlugin:BaseUnityPlugin
    {
        private ConfigEntry<bool> enabledSetting,diagnostics;private ExecutionSchedule schedule;
        private void Awake()
        {
            // 管理器只部署插件。首次启动与安装包一致，已有开关仍由 BepInEx 读取。
            const bool defaultEnabled=true;
            enabledSetting=Config.Bind("General","Enabled",defaultEnabled,"启用寻迹江湖。游戏版本不符时自动停用。");
            diagnostics=Config.Bind("Debug","Diagnostics",false,"多写诊断日志（入口、接入、收尾）。只用于测试，不改变功能。");
            Xunji.ProductNative.NativeBeaconPage.InkOverviewEnabled=Config.Bind("UI","InkOverview",true,"打开册页时先显示墨卷“大事件总览”。设为 false 回到旧册页。").Value;
            var logger=Logger;Action<string> report=message=>logger.LogWarning(message);
            var diag=diagnostics;Action<string> debug=message=>{if(diag.Value)logger.LogInfo("XUNJI_DEBUG "+message);};
            string build=VersionGate.ReadInstalledBuild(Application.dataPath),version=Application.version;
            var refusal=VersionGate.Check(build,version,enabledSetting.Value);
            debug("版本 "+VersionGate.Key(build,version)+(refusal==null?" 已核定":" 未启用："+refusal));
            if(refusal!=null)
            {
                report(refusal);
                if(enabledSetting.Value)StoryMapNotice.Show(refusal);
                return;
            }
            var entry=enabledSetting;Func<bool> open=()=>entry.Value && VersionGate.Check(build,version,true)==null;
            var factory=new StoryMapFactory(report,open);
            var lifecycle=new ExecutionHostLifecycle<NativeMenuExecutionAdapter>(factory,report);
            // 仅向管理器提供固定状态，第三方标识只留在本机详细日志。
            var identity=" build="+build+" module="+typeof(StoryMapPlugin).Module.ModuleVersionId.ToString("N")+" utc=";
            StoryMapNotice notice=null;
            HostPhase last=HostPhase.Off;
            schedule=new ExecutionSchedule(open,wanted=>{lifecycle.Tick(wanted);if(lifecycle.Phase!=last){debug("阶段 "+last+" → "+lifecycle.Phase);last=lifecycle.Phase;
                if(notice!=null){notice.Text=null;UnityEngine.Object.Destroy(notice.gameObject);notice=null;}
                var status=last==HostPhase.Running?(factory.AssistConflict?"LIMITED":"READY"):
                    last==HostPhase.Refused?(lifecycle.StartupError==typeof(OccupiedHook)?"CONFLICT":"REFUSED"):
                    last==HostPhase.Draining?"DRAINING":"OFF";
                logger.LogInfo("XUNJI_HOST_"+status+identity+DateTime.UtcNow.Ticks);
                if(status=="CONFLICT")notice=StoryMapNotice.Show("模组冲突，寻迹江湖未开启。可用「检查安装」查看。");
                if(status=="LIMITED")notice=StoryMapNotice.Show("战斗模组冲突。本次停用减伤，仍可重游。");
            }},
                lifecycle.Stop,()=>ExecutionDrainOwner.Active,ExecutionDrainOwner.Adopt,report);
            ExecutionDispatcher.Create(schedule,debug);
            // 隔离安装失败时 Unity 会在帧末退出，期间也不能启动自动操作。
        }
        private void OnDisable()=>schedule?.PluginGone("停用",ExecutionDispatcher.Caller());
        private void OnDestroy()=>schedule?.PluginGone("销毁",ExecutionDispatcher.Caller());
    }
}
