using System;
using System.Collections.Generic;
using System.Linq;
namespace Xunji.Product
{
    // 按登记顺序清理。某步失败时其余步骤照常执行，失败步骤保留到下次 Dispose；成功的步骤不再执行。
    // 只有全部完成才算完成，否则抛错。步骤自身必须可重试。重入调用直接返回，由外层继续。
    public sealed class RetryableCleanup:IDisposable
    {
        private readonly List<KeyValuePair<string,Action>> steps=new List<KeyValuePair<string,Action>>();
        public bool Closed {get;private set;}
        public bool Running {get;private set;}
        public bool Complete=>Closed && steps.Count==0;
        public string[] Remaining=>steps.Select(step=>step.Key).ToArray();
        public void Add(string name,Action release)
        {
            if(release==null)throw new ArgumentNullException(nameof(release));
            if(Closed)throw new ObjectDisposedException(nameof(RetryableCleanup));
            steps.Add(new KeyValuePair<string,Action>(name,release));
        }
        public void Dispose()
        {
            Closed=true;if(Running)return;
            Running=true;List<Exception> errors=null;
            try
            {
                for(int i=0;i<steps.Count;)
                    try{steps[i].Value();steps.RemoveAt(i);}
                    catch(Exception error){(errors??(errors=new List<Exception>())).Add(error);i++;}
            }
            finally{Running=false;}
            if(errors!=null)throw new AggregateException("清理未完成："+string.Join("、",Remaining),errors);
        }
    }
}
