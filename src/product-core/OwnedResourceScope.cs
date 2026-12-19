using System;
using System.Collections.Generic;
namespace Xunji.Product
{
    // 只登记自有资源的逆向释放；某项释放异常仍继续清理其他项。
    public sealed class OwnedResourceScope:IDisposable
    {
        private readonly Stack<Action> releases=new Stack<Action>();
        public bool Closed {get;private set;}
        public void Add(Action release)
        {
            if(release==null)throw new ArgumentNullException(nameof(release));
            if(Closed)throw new ObjectDisposedException(nameof(OwnedResourceScope));releases.Push(release);
        }
        public void Dispose()
        {
            if(Closed)return;Closed=true;List<Exception> errors=null;
            while(releases.Count>0)try{releases.Pop()();}catch(Exception error){(errors??(errors=new List<Exception>())).Add(error);}
            if(errors!=null)throw new AggregateException("部分自有资源释放失败",errors);
        }
    }
}
