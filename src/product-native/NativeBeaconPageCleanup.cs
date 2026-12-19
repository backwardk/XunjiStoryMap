using System;
using UnityEngine;
using Xunji.Product;
namespace Xunji.ProductNative
{
    public sealed partial class NativeBeaconPage
    {
        private readonly RetryableCleanup cleanup=new RetryableCleanup();
        private bool closedNotified;
        // 清理只认分配时拿到的对象，不依赖配置完才有的 RectTransform。
        private GameObject rootObject;
        // 根对象一分配就交给所有者，配置或初始化失败时由所有者走 Dispose；这里不做一次性清理，也不丢对象。
        private void Construct(Func<GameObject> allocateRoot,Func<GameObject,RectTransform> configureRoot,Action<NativeBeaconPage> claimed,Action initialize)
        {
            rootObject=allocateRoot();claimed(this);
            try{root=configureRoot(rootObject);initialize();}
            catch{disposed=true;throw;}
        }
        // 可重复调用。关闭回调放在清理之后且只发一次：它可能回头释放本页，此时清理已不在运行。
        public void Dispose()
        {
            if(cleanup.Running || cleanup.Complete && closedNotified)return;
            disposed=true;
            if(!cleanup.Closed)
            {
                cleanup.Add("册页模型",model.Close);
                cleanup.Add("隐藏册页",()=>{if(rootObject!=null)rootObject.SetActive(false);});
                cleanup.Add("输入租约",()=>{inputLease?.Dispose();inputLease=null;});
                cleanup.Add("销毁册页",()=>{if(rootObject!=null)UnityEngine.Object.Destroy(rootObject);});
            }
            try{cleanup.Dispose();}
            finally{if(!closedNotified){closedNotified=true;closed?.Invoke();}}
        }
    }
}
