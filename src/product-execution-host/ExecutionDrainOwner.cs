using System;
using UnityEngine;
namespace Xunji.ExecutionHost
{
    // 插件组件被停用/销毁而桥仍在保护事务时的收尾所有者：只继续 Tick 到桥可释放，然后销毁自己。
    internal sealed class ExecutionDrainOwner:MonoBehaviour
    {
        private static ExecutionDrainOwner current;
        private Func<bool> release;private Action<string> log;
        internal static bool Active=>current!=null;
        internal static void Adopt(Func<bool> stop,Action<string> logger)
        {
            if(current!=null)return;
            var holder=new GameObject("Xunji_ExecutionDrain");holder.hideFlags=HideFlags.HideAndDontSave;
            UnityEngine.Object.DontDestroyOnLoad(holder);
            current=holder.AddComponent<ExecutionDrainOwner>();current.release=stop;current.log=logger;
        }
        private void Update()
        {
            try{if(release()){current=null;UnityEngine.Object.Destroy(gameObject);}}
            catch(Exception error){log?.Invoke("执行收尾异常，继续持有："+error.Message);}
        }
        private void OnDestroy(){if(current==this)current=null;}
    }
}
