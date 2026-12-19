using System;
using System.Diagnostics;
using UnityEngine;
namespace Xunji.ExecutionHost
{
    // 调度决策，不碰 Unity。插件对象没了只记录；调度对象没了才按原规则收尾。
    internal sealed class ExecutionSchedule
    {
        private readonly Func<bool> wanted,stop,draining;private readonly Action<bool> tick;private readonly Action<Func<bool>,Action<string>> adopt;private readonly Action<string> log;private bool quitting;
        internal ExecutionSchedule(Func<bool> wanted,Action<bool> tick,Func<bool> stop,Func<bool> draining,Action<Func<bool>,Action<string>> adopt,Action<string> log)
        {this.wanted=wanted;this.tick=tick;this.stop=stop;this.draining=draining;this.adopt=adopt;this.log=log;}
        internal void Quitting()=>quitting=true;
        internal void Tick(){if(draining())return;tick(wanted());}
        internal void PluginGone(string what,string caller)=>log("插件对象"+what+"，调度继续；调用方："+caller);
        // 进程退出时不新建收尾对象；其余情况桥未释放就交给收尾所有者。
        internal void HostGone(string what,string caller)
        {
            log("调度对象"+what+"；调用方："+caller);
            if(quitting || draining())return;
            if(!stop())adopt(stop,log);
        }
    }
    // FORMAL-ACCEPTANCE-01：BepInEx 插件对象在启动阶段就停了，第一次 Tick 之前本场已关。调度放到自己的常驻对象上。
    internal sealed class ExecutionDispatcher:MonoBehaviour
    {
        private ExecutionSchedule schedule;
        internal static void Create(ExecutionSchedule schedule,Action<string> log)
        {
            var holder=new GameObject("Xunji_ExecutionDispatcher");holder.hideFlags=HideFlags.HideAndDontSave;
            UnityEngine.Object.DontDestroyOnLoad(holder);
            holder.AddComponent<ExecutionDispatcher>().schedule=schedule;
            log("调度对象已建立："+holder.name+"；调用方："+Caller());
        }
        internal static string Caller()
        {
            var text=new StackTrace(1,false).ToString().Replace("\r","").Replace("\n"," | ");
            return text.Length>400?text.Substring(0,400):text;
        }
        private void Update()=>schedule?.Tick();
        private void OnApplicationQuit()=>schedule?.Quitting();
        private void OnDisable()=>schedule?.HostGone("停用",Caller());
        private void OnDestroy()=>schedule?.HostGone("销毁",Caller());
    }
}
