using System;
namespace Xunji.ExecutionHost
{
    public interface IHostBridge {bool CanDetach {get;} void Tick();void Dispose();}
    public interface IHostMenu {void Tick();void Dispose();}
    // CL-020-R1：可选能力。收尾开始即关闭新进入，取消停用时重开；不改变 IHostMenu 的形状。
    public interface IHostEntryGate {void SetEntryOpen(bool open);}
    public interface IHostFactory<TAdapter> {IHostBridge Attach();TAdapter CreateAdapter(IHostBridge bridge);IHostMenu CreateMenu(TAdapter adapter);}
    public enum HostPhase {Off,Running,Draining,Refused}
    // 执行桥与菜单的唯一所有者。桥在保护事务中不能释放：停用只转入 Draining，继续 Tick，直到桥自己报告可释放；
    // 释放只动本对象持有的资源，且各一次。不写世界、不恢复结果；事务如何结束完全由原执行桥（超时/失效/外部读档）决定。
    public sealed class ExecutionHostLifecycle<TAdapter>
    {
        private readonly IHostFactory<TAdapter> factory;private readonly Action<string> log;
        private IHostBridge bridge;private IHostMenu menu;private bool faulted,menuCleanupFailed;
        public Type StartupError {get;private set;}
        [Flags] private enum Reported {None=0,Tick=1,Detach=2,Dispose=4,Gate=8}
        private Reported reported;
        private void ReportOnce(Reported part,string message,Exception error)
        {
            if((reported & part)!=0)return;
            reported|=part;
            Log(message+error.Message);
        }
        public HostPhase Phase {get;private set;}
        public bool OwnsResources=>bridge!=null || menu!=null;
        public int BridgeReleases {get;private set;}
        public int MenuReleases {get;private set;}
        public ExecutionHostLifecycle(IHostFactory<TAdapter> source,Action<string> logger)
        {factory=source??throw new ArgumentNullException(nameof(source));log=logger;}
        public void Tick(bool wanted)
        {
            if(Phase==HostPhase.Draining)
            {
                // 未出故障、资源都还在：重新启用就是取消停用，不重建连接。
                if(wanted && !faulted && bridge!=null && menu!=null){SetEntry(true);Phase=HostPhase.Running;TickRunning();}
                else Drain();
                return;
            }
            if(!wanted)
            {
                if(Phase==HostPhase.Running){Phase=HostPhase.Draining;Drain();}
                else Phase=HostPhase.Off;
                return;
            }
            if(Phase==HostPhase.Off)Start();
            else if(Phase==HostPhase.Running)TickRunning();
        }
        // 组件停用/销毁时调用；返回 false 表示仍持有保护中的桥，必须交给收尾所有者继续 Tick。
        public bool Stop(){Tick(false);return !OwnsResources;}
        private void Start()
        {
            StartupError=null;reported=Reported.None;
            try
            {
                bridge=factory.Attach()??throw new InvalidOperationException("执行桥未建立");
                var adapter=factory.CreateAdapter(bridge);
                menu=factory.CreateMenu(adapter)??throw new InvalidOperationException("菜单未建立");
                Phase=HostPhase.Running;
            }
            catch(Exception error){StartupError=error.GetType();Fail("正式执行宿主未启用，原游戏继续；关闭再开启配置才重试："+error.Message);}
        }
        private void TickRunning()
        {
            try{bridge.Tick();menu.Tick();}
            catch(Exception error){Fail("正式执行宿主停用，原游戏继续："+error);}
        }
        private void Fail(string message){Log(message);faulted=true;Phase=HostPhase.Draining;Drain();}
        // 只有刚读到桥不可释放时才 Tick 菜单：桥在本次 Tick 里转为安全就直接收尾，菜单不再有受理机会。
        private void Drain()
        {
            SetEntry(false);
            if(bridge!=null && !Safe())
            {
                try{bridge.Tick();}catch(Exception error){ReportOnce(Reported.Tick,"收尾期间执行桥异常，继续持有：",error);}
                if(!Safe()){TickMenu();return;}
            }
            // 菜单确认释放后才放桥：残留菜单还连着适配器和桥。
            if(!ReleaseMenu())return;
            if(bridge!=null)
            {
                try{bridge.Dispose();bridge=null;BridgeReleases++;}
                catch(Exception error){ReportOnce(Reported.Dispose,"执行桥暂不能释放，继续持有：",error);return;}
            }
            Phase=faulted?HostPhase.Refused:HostPhase.Off;faulted=false;
        }
        private bool Safe()
        {
            try{return bridge.CanDetach;}
            catch(Exception error){ReportOnce(Reported.Detach,"执行桥状态不可读，按不可释放处理：",error);return false;}
        }
        private void TickMenu()
        {
            if(menu==null || menuCleanupFailed)return;
            try{menu.Tick();}catch(Exception error){Log("收尾期间菜单异常，先释放菜单："+error);ReleaseMenu();}
        }
        private void SetEntry(bool open)
        {
            try{(menu as IHostEntryGate)?.SetEntryOpen(open);}catch(Exception error){ReportOnce(Reported.Gate,"菜单入口闸门异常：",error);}
        }
        // 释放成功才算释放。失败时保留菜单、不再 Tick、不再转回运行，下次收尾重试；只记第一次，避免每帧写日志。
        private bool ReleaseMenu()
        {
            if(menu==null)return true;
            try{menu.Dispose();}
            catch(Exception error)
            {
                if(!menuCleanupFailed)Log("菜单清理异常，继续持有并重试："+error.Message);
                menuCleanupFailed=true;faulted=true;return false;
            }
            if(menuCleanupFailed)Log("菜单清理重试成功");
            menu=null;menuCleanupFailed=false;MenuReleases++;return true;
        }
        private void Log(string message){try{log?.Invoke(message);}catch{/* 日志失败不能改变所有权。 */}}
    }
}
