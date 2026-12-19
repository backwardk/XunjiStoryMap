using System;
using HarmonyLib;
using UnityEngine;
using UnityEngine.SceneManagement;
using Xunji.Execution;
namespace Xunji.ExecutionNative
{
    // 战役主角阵亡（ShowGameOver(PlayerDie,false)）不换场景，只弹“重新开始/回主选单”；只记下这一战役场景，供返回入口判定。
    // 只读观察：不改参数与结果、不调用任何结算；战斗程序集不在时不装。
    public sealed partial class NativeExecutionConnection
    {
        private static int battleDefeatScene;
        internal static event Action<object> BattleSettled;
        private static Type BattleLevel=>AccessTools.TypeByName("Mortal.Battle.GameLevelManager");
        private void PatchBattle()
        {
            var type=BattleLevel;if(type==null)return;
            var method=AccessTools.DeclaredMethod(type,"ShowGameOver")??throw new MissingMethodException(type.FullName,"ShowGameOver");
            if(Harmony.GetPatchInfo(method)?.Owners.Count>0)throw new InvalidOperationException("战役结算已有补丁，阵亡观察不叠加");
            harmony.Patch(method,prefix:new HarmonyMethod(typeof(NativeExecutionConnection),nameof(BattleGameOverStarting)),
                postfix:new HarmonyMethod(typeof(NativeExecutionConnection),nameof(BattleGameOverShown)));
        }
        private static bool BattleOver(object level)=>level!=null && Traverse.Create(level).Property("IsGameOver").GetValue<bool>();
        private static void BattleGameOverStarting(object __instance,out bool __state){__state=true;try{__state=BattleOver(__instance);}catch{/* 读不到就按已结束处理，不记阵亡 */}}
        private static void BattleGameOverShown(object __instance,object[] __args,bool __state)
        {
            try
            {
                if(__state || active==null || active.disposed || __args.Length<2 ||
                    !(__args[1] is bool finish) || !(__instance is Component level) || !BattleOver(level))return;
                var scene=SceneManager.GetActiveScene();
                if(scene.name!="Battle" || scene.handle!=level.gameObject.scene.handle)return;
                if(!finish && active.Phase==ExecutionPhase.FollowingNative)
                    battleDefeatScene=level.gameObject.scene.handle;
                BattleSettled?.Invoke(__args[0]);
            }
            catch{/* 观察失败只少一个返回入口，不影响原版面板 */}
        }
        // 当前活动战役场景就是记下阵亡的那一场，且原版已标记结束。重新开始会换新场景，记录自然失效。
        internal static bool BattleDefeatShown()
        {
            try
            {
                var scene=SceneManager.GetActiveScene();
                if(battleDefeatScene==0 || scene.handle!=battleDefeatScene)return false;
                var type=BattleLevel;if(type==null)return false;
                return BattleOver(Traverse.Create(type).Property("Instance").GetValue());
            }
            catch{return false;}
        }
    }
}
