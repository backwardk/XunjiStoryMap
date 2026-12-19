using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using Mortal.Core;
using Xunji.Execution;
namespace Xunji.ExecutionNative
{
    public sealed class ReadFlag {public string Key;public bool Value;}
    public sealed class GlobalSnapshot {public UniverseSave Universe;public List<ReadFlag> ReadFlags;}
    internal sealed class NativeWriteScope:IWriteScope
    {
        private const string Owner="local.mortal.storymap.execution.writes";
        private static NativeWriteScope active;
        // 是否仍有写入保护在生效（一去不回核对用）。
        internal static bool Active=>active!=null;
        private readonly Harmony harmony=new Harmony(Owner);
        private readonly List<MethodInfo> methods=new List<MethodInfo>();
        private readonly GlobalSnapshot original;
        private bool released;
        internal int Suppressed {get;private set;}
        public bool Protected=>!released && ReferenceEquals(active,this) && methods.Count>0 && methods.All(m=>
        {var patch=Harmony.GetPatchInfo(m);return patch!=null && patch.Prefixes.Any(p=>p.owner==Owner) && patch.Owners.All(o=>o==Owner);});
        internal NativeWriteScope()
        {
            if(active!=null)throw new InvalidOperationException("已有全局写入作用域");
            original=Capture();
            Add(typeof(SaveSystem),"AutoSaveData","AutoSaveStoryData","AutoSaveFreeData","AutoSaveBattleData","SaveGameData","SaveLegendData",
                "BackupLibraryData","SaveUniverseData","SaveCurrentSlotData","ExecuteSaveData","ExecuteSaveJsonData","DeleteSaveData","SetAchivement","DisplayAchivement","SetSlot","SetTitlePartner");
            Add(typeof(LibraryItemData),"Add","Set","Reset");
            Add(typeof(LibrarySystem),"Reset","Load");
            Add(typeof(ReadStorySystem),"AddKey","Reset","Load","ClearReadStory");
            if(methods.Any(m=>Harmony.GetPatchInfo(m)?.Owners.Any()==true))throw new InvalidOperationException("保存/全局写入已有其他补丁，拒绝叠加");
            try
            {
                active=this;
                foreach(var method in methods)harmony.Patch(method,prefix:new HarmonyMethod(typeof(NativeWriteScope),nameof(BeforeWrite)));
                if(!Protected)throw new InvalidOperationException("写入保护不完整");VerifyUnchanged();
            }
            catch{harmony.UnpatchSelf();active=null;released=true;throw;}
        }
        private void Add(Type type,params string[] names)
        {
            foreach(var name in names)
            {
                var matches=type.GetMethods(BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance|BindingFlags.DeclaredOnly).Where(m=>m.Name==name).ToArray();
                if(matches.Length==0 || matches.Any(m=>m.ReturnType!=typeof(void)))throw new MissingMethodException(type.FullName,name);
                methods.AddRange(matches);
            }
        }
        private static bool BeforeWrite()
        {
            if(active==null || active.released)return true;
            // 明确抑制临时体验写入，不伪造成功返回值；原有只读全局查询仍读取进入前值。
            active.Suppressed++;return false;
        }
        internal static GlobalSnapshot Capture()
        {
            var universe=(UniverseSave)NativeFields.Method(typeof(SaveSystem),"CreateUniverseSaveData").Invoke(NativeFields.Existing<SaveSystem>(),null);
            universe.TimeTicks=0;
            var read=NativeFields.Get<Dictionary<string,bool>>(NativeFields.Get<ReadStorySystem>(NativeFields.Existing<SaveSystem>(),"_readStorySystem"),"_dicStoryIndex");
            return new GlobalSnapshot{Universe=ValueGraph.Copy(universe),ReadFlags=read?.Select(p=>new ReadFlag{Key=p.Key,Value=p.Value}).ToList()};
        }
        public void VerifyUnchanged()
        {
            if(!Protected)throw new InvalidOperationException("写入保护被撤销或发生补丁冲突");
            ValueGraph.RequireEqual(original,Capture());
        }
        public void Release()
        {
            if(released)return;VerifyUnchanged();
            harmony.UnpatchSelf();released=true;active=null;
        }
    }
}
