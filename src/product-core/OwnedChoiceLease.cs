using System;
namespace Xunji.Product
{
    // 一个原选择共享一次消费；过期委托即使被外部保留并直接调用也不能到达原版业务。
    public sealed class OwnedChoiceLease
    {
        public bool Revoked {get;private set;}
        public bool Consumed {get;private set;}
        public int Rejected {get;private set;}
        public int Executed {get;private set;}
        public void Revoke(){Revoked=true;}
        public Action Wrap(Action original,Func<bool> current)
        {
            if(original==null || current==null)throw new ArgumentNullException();
            return ()=>{
                if(Revoked || Consumed || !current()){Rejected++;return;}
                Consumed=true;Executed++;original();
            };
        }
    }
}
