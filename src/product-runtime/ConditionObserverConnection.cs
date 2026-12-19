using System;
using Xunji.Product;
using UnityEngine.SceneManagement;
namespace Xunji.ProductRuntime
{
    // 只向宿主暴露观察连接；没有自动启动入口，也没有跳转/存档/骰子接口。
    public sealed class ConditionObserverConnection:IDisposable
    {
        private NativeConditionObserver observer;
        private ConditionObserverConnection(NativeConditionObserver value){observer=value;SceneManager.sceneLoaded+=Loaded;}
        public static ConditionObserverConnection Attach(BeaconCatalog catalog)=>new ConditionObserverConnection(NativeConditionObserver.Attach(catalog));
        public ConditionPanelState Snapshot()=>observer==null?ConditionPanelState.Disconnected:new ConditionPanelState(true,observer.Enabled,observer.Status,observer.Buffer.Snapshot());
        public void SetEnabled(bool enabled){if(observer==null)throw new ObjectDisposedException(nameof(ConditionObserverConnection));observer.SetEnabled(enabled);}
        public void SceneChanged(){observer?.SceneChanged();}
        private void Loaded(Scene scene,LoadSceneMode mode)=>SceneChanged();
        public void Dispose(){SceneManager.sceneLoaded-=Loaded;observer?.Dispose();observer=null;}
    }
}
