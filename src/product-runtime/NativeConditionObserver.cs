using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Threading;
using HarmonyLib;
using Mortal.Core;
using Mortal.Story;
using UnityEngine;
using Xunji.Product;
namespace Xunji.ProductRuntime
{
    // 独立、显式安装的只读补丁；不加入旧版PatchAll，不接管Dice或任何答案。
    internal sealed class NativeConditionObserver:IDisposable
    {
        private const string Owner="local.mortal.storymap.condition-observer";
        private static readonly string[] Operators={"=","≠","<","≤",">","≥"};
        private static readonly FieldInfo LeftOperand=AccessTools.Field(typeof(StatCompareItem),"_value1"),RightOperand=AccessTools.Field(typeof(StatCompareItem),"_value2");
        private static readonly FieldInfo CachedPlayer=AccessTools.Field(typeof(PlayerStatManagerData),"_instance"),CurrentScript=AccessTools.Field(typeof(PlayerStatManagerData),"_currentStoryScript");
        private static NativeConditionObserver current;
        private readonly Harmony harmony=new Harmony(Owner);
        internal readonly ConditionObservationBuffer Buffer=new ConditionObservationBuffer();
        private readonly int thread=Thread.CurrentThread.ManagedThreadId;
        private readonly Stack<OperandScope> operands=new Stack<OperandScope>();
        internal bool Enabled {get;private set;}
        internal string Status {get;private set;}="条件观察尚未连接";
        private NativeConditionObserver(){}
        internal static NativeConditionObserver Attach(BeaconCatalog catalog)
        {
            if(current!=null)throw new InvalidOperationException("条件观察已经连接");
            if(catalog==null || IntPtr.Size!=8 || Application.version!=catalog.Release)throw new InvalidDataException("观察资料、运行版本或x64环境不符");
            foreach(var pair in catalog.AssemblyHashes)
                if(!string.Equals(Digest(Path.Combine(Application.dataPath,"Managed",pair.Key)),pair.Value,StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("条件观察程序集身份不符："+pair.Key);
            var loaded=AppDomain.CurrentDomain.GetAssemblies();
            foreach(var pair in catalog.AssemblyMvids)
            {
                var matches=loaded.Where(a=>a.GetName().Name+".dll"==pair.Key).ToArray();
                if(matches.Length!=1 || matches[0].ManifestModule.ModuleVersionId!=Guid.Parse(pair.Value))throw new InvalidDataException("内存程序集与采集资料不同："+pair.Key);
            }
            if(LeftOperand==null || RightOperand==null || CachedPlayer==null || CurrentScript==null)throw new MissingFieldException("原版比较变量或只读位置字段不完整");
            var targets=new[]{AccessTools.Method(typeof(CheckPointManager),"Condition",new[]{typeof(string)}),AccessTools.Method(typeof(CheckPointManager),"Switch",new[]{typeof(string)}),
                AccessTools.Method(typeof(ConditionResultData),"Execute"),AccessTools.Method(typeof(StatCompareItem),"Check"),
                AccessTools.Method(typeof(GameStatUtils),"StatCompare",new[]{typeof(int),typeof(int),typeof(StatCompareType)})};
            if(targets.Any(t=>t==null))throw new MissingMethodException("当前判定入口不完整");
            var others=targets.Where(t=>!OnlySourceTrace(t)).SelectMany(t=>Harmony.GetPatchInfo(t)?.Owners??Enumerable.Empty<string>()).Where(o=>o!=Owner).Distinct().ToArray();
            if(others.Length!=0)throw new InvalidOperationException("检测到已有条件补丁，保持其接管，本辅助不重复安装："+string.Join("、",others));
            var observer=new NativeConditionObserver();
            try
            {
                for(int i=0;i<3;i++)observer.harmony.Patch(targets[i],prefix:Patch("RootPrefix"),finalizer:Patch("RootFinalizer"));
                observer.harmony.Patch(targets[3],prefix:Patch("OperandsPrefix"),finalizer:Patch("OperandsFinalizer"));
                observer.harmony.Patch(targets[4],postfix:Patch("ComparisonPostfix"));
                current=observer;observer.Enabled=true;observer.Status="只记录原版已发生的判定；没有重新求值";return observer;
            }
            catch{observer.harmony.UnpatchSelf();throw;}
        }
        private static HarmonyMethod Patch(string method)=>new HarmonyMethod(typeof(NativeConditionObserver),method){priority=Priority.Last};
        private static bool OnlySourceTrace(MethodInfo method)
        {
            if(method.DeclaringType!=typeof(CheckPointManager) || (method.Name!="Switch" && method.Name!="Condition"))return false;
            var info=Harmony.GetPatchInfo(method);if(info==null)return true;
            return info.Postfixes.Count==0 && info.Transpilers.Count==0 &&
                info.Prefixes.All(p=>p.owner=="local.mortal.storymap.execution.lifecycle" && p.PatchMethod.Name=="SourceCallStarting" && p.PatchMethod.DeclaringType.FullName=="Xunji.ExecutionNative.NativeExecutionConnection") &&
                info.Finalizers.All(p=>p.owner=="local.mortal.storymap.execution.lifecycle" && p.PatchMethod.Name==(method.Name=="Switch"?"SourceSwitchFinished":"SourceConditionFinished") && p.PatchMethod.DeclaringType.FullName=="Xunji.ExecutionNative.NativeExecutionConnection");
        }
        private static string Digest(string file)
        {using(var input=File.OpenRead(file))using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(input)).Replace("-","");}
        private bool Recording=>Enabled && Thread.CurrentThread.ManagedThreadId==thread;
        internal void SetEnabled(bool enabled)
        {Enabled=enabled;if(!enabled){Buffer.CancelPending();operands.Clear();}Status=enabled?"只记录原版已发生的判定":"条件观察已暂停；原版继续正常判定";}
        internal void SceneChanged(){Buffer.Clear();operands.Clear();}
        private void ObserverFault(Exception error)
        {Enabled=false;Buffer.CancelPending();operands.Clear();Status="条件观察已停止，不影响原版执行："+error.GetType().Name;}
        public void Dispose()
        {Enabled=false;Buffer.Clear();operands.Clear();if(ReferenceEquals(current,this))current=null;harmony.UnpatchSelf();Status="条件观察已断开";}
        private static void RootPrefix(object __instance,MethodBase __originalMethod,object[] __args,out ConditionObservationBuffer.Scope __state)
        {
            __state=null;var owner=current;if(owner==null || !owner.Recording)return;
            try
            {
                // 内层Execute属于当前判定的片段，不额外伪造一次玩家触发。
                if(__originalMethod.Name=="Execute" && owner.Buffer.Active)return;
                var key=__args.Length>0?__args[0] as string:(__instance as UnityEngine.Object)?.name;
                // ScriptName属性会经过自动查找并回写单例的Instance。这里只读已有缓存，未知就留空。
                var player=CachedPlayer.GetValue(null) as UnityEngine.Object;var script=player!=null?CurrentScript.GetValue(player) as string:"";
                __state=owner.Buffer.Begin((__originalMethod as MethodInfo)?.ReturnType==typeof(int)?"分支":"条件",key??"未命名条件",script);
            }
            catch(Exception error){owner.ObserverFault(error);}
        }
        private static Exception RootFinalizer(Exception __exception,object __result,ConditionObservationBuffer.Scope __state)
        {
            var owner=current;
            if(owner!=null && __state!=null)try{owner.Buffer.End(__state,__result is bool b?(bool?)b:null,__result is int n?(int?)n:null,__exception!=null);}catch(Exception error){owner.ObserverFault(error);}
            // 不吞掉或替换原版异常，也不改写__result。
            return __exception;
        }
        private sealed class OperandScope
        {internal NativeConditionObserver Owner;internal object RootToken;internal string Left,Right;}
        private static void OperandsPrefix(StatCompareItem __instance,out OperandScope __state)
        {
            __state=null;var owner=current;if(owner==null || !owner.Recording || !owner.Buffer.Active)return;
            try
            {
                var left=LeftOperand.GetValue(__instance) as UnityEngine.Object;
                var right=RightOperand.GetValue(__instance) as UnityEngine.Object;
                __state=new OperandScope{Owner=owner,RootToken=owner.Buffer.CurrentScopeToken,Left=left!=null?left.name:"左侧变量组未解析",Right=right!=null?right.name:"右侧变量组未解析"};owner.operands.Push(__state);
            }
            catch(Exception error){owner.ObserverFault(error);}
        }
        private static Exception OperandsFinalizer(Exception __exception,OperandScope __state)
        {
            if(__state!=null)
            {
                var owner=__state.Owner;
                if(owner.operands.Count>0 && ReferenceEquals(owner.operands.Peek(),__state))owner.operands.Pop();else owner.operands.Clear();
            }
            return __exception;
        }
        private static void ComparisonPostfix(int __0,int __1,StatCompareType __2,bool __result)
        {
            var owner=current;if(owner==null || !owner.Recording)return;
            try
            {
                var labels=owner.operands.Count>0?owner.operands.Peek():null;
                if(labels!=null && !ReferenceEquals(labels.RootToken,owner.Buffer.CurrentScopeToken))labels=null;
                var index=(int)__2;
                owner.Buffer.Compare(labels?.Left??"本次参与值",__0,index>=0 && index<Operators.Length?Operators[index]:"未知比较",labels?.Right??"本次比较值",__1,__result);
            }
            catch(Exception error){owner.ObserverFault(error);}
        }
    }
}
