using System;
using Xunji.Product;
namespace Xunji.ProductHost
{
    // 测试/正式宿主共用同一菜单生命周期；没有执行适配器时只能浏览。
    public sealed class ProductMenuHost:IDisposable
    {
        private readonly NativeMenuConnection connection;
        public ProductMenuHost(Action<string> log,IMenuExecution execution=null,string environmentLabel=null)
            :this(log,execution,environmentLabel,null){}
        public ProductMenuHost(Action<string> log,IMenuExecution execution,string environmentLabel,INewCharacterEntry newCharacter)
        {connection=new NativeMenuConnection(log,execution,environmentLabel,newCharacter);}
        public bool PageOpen=>connection.PageOpen;
        public int OpenCount=>connection.OpenCount;
        public int CloseCount=>connection.CloseCount;
        public string SelectedEvent=>connection.SelectedEvent;
        public string FlowNotice=>connection.FlowNotice;
        public void Tick()=>connection.Tick();
        public void Dispose()=>connection.Dispose();
    }
}
