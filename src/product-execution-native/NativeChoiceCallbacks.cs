using System;
using System.Collections.Generic;
using System.Linq;
using Fungus;
using Mortal.Story;
using UnityEngine.Events;
using Xunji.Product;
namespace Xunji.ExecutionNative
{
    internal sealed class NativeChoiceOwner
    {
        internal MenuDialog Menu;internal LuaEnvironment Environment;internal SourceCursor Cursor;
        internal readonly OwnedChoiceLease Lease=new OwnedChoiceLease();
        internal readonly List<UnityAction> Guards=new List<UnityAction>();
        internal readonly List<UnityEngine.UI.Button> Buttons=new List<UnityEngine.UI.Button>();
        internal readonly List<string> Keys=new List<string>();
        internal bool Complete=true;
    }
    // 只在原版Lua AddOption作用域包装实际传给Button的委托，Flowchart等其他监听不接管。
    internal sealed class NativeChoiceCallbacks
    {
        private readonly List<NativeChoiceOwner> owners=new List<NativeChoiceOwner>();
        private NativeChoiceOwner building;
        private readonly Func<SourceCursor> cursor;
        private readonly int thread=System.Threading.Thread.CurrentThread.ManagedThreadId;
        internal NativeChoiceCallbacks(Func<SourceCursor> current){cursor=current;}
        internal bool Begin(MenuDialog menu,LuaEnvironment env,NativeOwnedRoutines routines)
        {
            var current=cursor();var lua=NativeFields.Existing<LuaManager>();
            if(current==null || !NativeSourceObserver.Owns(lua) || !ReferenceEquals(env,NativeFields.Get<LuaEnvironment>(lua,"_luaEnvironment")))return false;
            try{routines.Require(current);}catch(InvalidOperationException){return false;}
            if(building!=null){building.Complete=false;return false;}
            owners.RemoveAll(o=>o.Menu==null);
            var owner=owners.LastOrDefault(o=>ReferenceEquals(o.Menu,menu) && o.Cursor.Same(current) && !o.Lease.Consumed && !o.Lease.Revoked);
            if(owner==null)
            {
                if(owners.Count>=64)return false;
                owner=new NativeChoiceOwner{Menu=menu,Environment=env,Cursor=current};owners.Add(owner);
            }
            building=owner;return true;
        }
        internal void End(bool owned,Exception error)
        {if(!owned)return;if(error!=null && building!=null)building.Complete=false;building=null;}
        internal void Wrap(MenuDialog menu,string key,ref UnityAction action)
        {
            var owner=building;if(owner==null)return;
            if(!ReferenceEquals(menu,owner.Menu) || action==null || owner.Guards.Count>=16){owner.Complete=false;return;}
            int index=NativeFields.Get<int>(menu,"nextOptionIndex");
            if(index<0 || index>=menu.CachedButtons.Length || menu.CachedButtons[index]==null || owner.Buttons.Contains(menu.CachedButtons[index]))
            {owner.Complete=false;return;}
            owner.Buttons.Add(menu.CachedButtons[index]);
            var original=action;
            var guard=owner.Lease.Wrap(()=>original(),()=>IsCurrent(owner));
            action=()=>guard();owner.Keys.Add(key);owner.Guards.Add(action);
        }
        private bool IsCurrent(NativeChoiceOwner owner)
        {
            if(System.Threading.Thread.CurrentThread.ManagedThreadId!=thread || owner.Menu==null || !owner.Menu.gameObject.activeInHierarchy || !owner.Cursor.Same(cursor()))return false;
            var lua=NativeFields.Existing<LuaManager>();
            return NativeSourceObserver.Owns(lua) && ReferenceEquals(owner.Environment,NativeFields.Get<LuaEnvironment>(lua,"_luaEnvironment"));
        }
        internal NativeChoiceOwner Require(SourceBoundarySnapshot boundary)
        {
            var owner=owners.LastOrDefault(o=>o.Cursor.Same(boundary.Cursor) && o.Menu!=null && o.Menu.GetInstanceID()==boundary.ChoiceOwnerId);
            if(owner==null || !owner.Complete || owner.Lease.Revoked || owner.Lease.Consumed || !IsCurrent(owner))
                throw new InvalidOperationException("未答选择没有完整的本场回调登记");
            // 休息菜单保留不显示的条件项。每个当前显示的按钮须有本代回调，隐藏回调同属离场时撤销的租约。
            var active=owner.Menu.CachedButtons.Where(b=>b!=null && b.gameObject.activeInHierarchy).ToArray();
            if(active.Length!=boundary.OptionCount || active.Any(b=>!owner.Buttons.Contains(b)))
                throw new InvalidOperationException("本场菜单仍有未登记的选项");
            return owner;
        }
        internal NativeChoiceOwner[] ForEnvironment(LuaEnvironment env)=>owners.Where(o=>ReferenceEquals(o.Environment,env)).ToArray();
        internal void RevokeEnvironment(LuaEnvironment env){foreach(var owner in ForEnvironment(env))owner.Lease.Revoke();}
        internal void RevokeAll(){foreach(var owner in owners)owner.Lease.Revoke();}
    }
}
