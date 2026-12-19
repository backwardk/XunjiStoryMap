using System;
using System.Collections;
using System.Collections.Generic;
namespace Xunji.Product
{
    // 租约撤销后只阻止属于本代次的迭代器；不操作Unity全局协程，也不触发旧finally/完成回调。
    public sealed class OwnedRoutineLease
    {
        public const int Limit=1024;
        private readonly List<GuardedRoutine> routines=new List<GuardedRoutine>();
        public bool Revoked {get;private set;}
        public bool Complete {get;private set;}=true;
        public int RejectedMoves {get;private set;}
        public int AdvancedMoves {get;private set;}
        public int Count=>routines.Count;
        public IEnumerator[] Snapshot()=>routines.ToArray();
        public IEnumerator Wrap(IEnumerator original)
        {
            if(original==null)throw new ArgumentNullException(nameof(original));
            if(Revoked)return new GuardedRoutine(this,original);
            if(routines.Count>=Limit){Complete=false;return original;}
            var guarded=new GuardedRoutine(this,original);routines.Add(guarded);return guarded;
        }
        public void Revoke(){Revoked=true;}
        private sealed class GuardedRoutine:IEnumerator,IDisposable
        {
            private readonly OwnedRoutineLease lease;private readonly IEnumerator original;
            private bool ended,disposed;private object current;
            internal GuardedRoutine(OwnedRoutineLease owner,IEnumerator value){lease=owner;original=value;}
            public object Current=>current;
            public bool MoveNext()
            {
                if(lease.Revoked){lease.RejectedMoves++;current=null;return false;}
                if(ended)return false;
                lease.AdvancedMoves++;
                if(!original.MoveNext()){ended=true;current=null;return false;}
                var value=original.Current;current=value is IEnumerator child?lease.Wrap(child):value;return true;
            }
            public void Reset()=>throw new NotSupportedException("剧情执行不能复位");
            public void Dispose()
            {
                if(disposed)return;disposed=true;ended=true;current=null;
                if(!lease.Revoked)(original as IDisposable)?.Dispose();
            }
        }
    }
}
