using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Fungus;
using Mortal.Story;
using Xunji.Product;
namespace Xunji.ExecutionNative
{
    internal sealed class NativeRoutineOwner
    {
        internal LuaEnvironment Environment;internal SourceCursor Start;internal OwnedRoutineLease Lease;
    }
    internal sealed class NativeOwnedRoutines
    {
        private readonly List<NativeRoutineOwner> owners=new List<NativeRoutineOwner>();
        private NativeRoutineOwner current;
        internal void Starting(LuaManager manager,SourceCursor start)
        {
            current=null;
            try
            {
                // 不把新会话当旧会话；自然后继保留旧租约，撤销时按环境一起撤销。
                owners.RemoveAll(o=>o.Environment==null);
                if(start==null || !NativeSourceObserver.Owns(manager) || owners.Count>=64)return;
                current=new NativeRoutineOwner{Environment=NativeFields.Get<LuaEnvironment>(manager,"_luaEnvironment"),Start=start,Lease=new OwnedRoutineLease()};
                owners.Add(current);
            }
            catch{current=null;}
        }
        internal IEnumerator Wrap(LuaEnvironment environment,IEnumerator original)
        {
            if(current==null || !ReferenceEquals(environment,current.Environment))return original;
            return current.Lease.Wrap(original);
        }
        internal NativeRoutineOwner Require(SourceCursor cursor)
        {
            var owner=current;
            if(owner==null || owner.Environment==null || !owner.Lease.Complete || owner.Lease.Revoked || owner.Lease.Count==0 || cursor==null ||
                owner.Start.SceneHandle!=cursor.SceneHandle || owner.Start.LuaOwnerId!=cursor.LuaOwnerId || owner.Start.Generation!=cursor.Generation || owner.Start.Script!=cursor.Script)
                throw new InvalidOperationException("本场原执行未完整登记，不能撤销");
            return owner;
        }
        internal void RevokeEnvironment(NativeRoutineOwner owner)
        {
            if(owner==null)throw new ArgumentNullException(nameof(owner));
            foreach(var item in owners.Where(o=>ReferenceEquals(o.Environment,owner.Environment)))item.Lease.Revoke();
        }
        internal NativeRoutineOwner[] ForEnvironment(LuaEnvironment environment)=>owners.Where(o=>ReferenceEquals(o.Environment,environment)).ToArray();
        internal void RevokeAllOwned(){foreach(var owner in owners)owner.Lease.Revoke();}
    }
}
