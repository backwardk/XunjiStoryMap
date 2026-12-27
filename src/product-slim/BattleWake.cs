using System;
using System.Collections.Generic;
using System.Linq;
using Mortal.Combat;
using Mortal.Core;
using UnityEngine;
using Xunji.ExecutionNative;

namespace Xunji.StoryMap
{
    internal sealed partial class BattleAssist
    {
        // 首战先走原版结算，只有本次胜局确实进入对应后话才保留一次再战选择。
        private sealed class MeiPromise
        {
            internal PlayerStatManagerData World;
            internal BattleGoal Goal;
            internal int Story, Fight;
        }
        private MeiPromise meiPromise;

        private void FirstMeiResult(CombatManager duel,BattleGoal goal)
        {
            var world=PlayerStatManagerData.Instance;
            int handle=duel.gameObject.scene.handle;
            bool native=naturalRoad!=null;
            bool won=goal!=BattleGoal.Fall;
            if(!FirstMeiPresent(duel) || (won && goal!=BattleGoal.WakeMei && goal!=BattleGoal.Ascend))return;
            duel.EnableHotKey=false;
            duel.UIManager.HideAction();
            // GameOver 的返回值是协程。调用时原版监听已处理寻迹绑定，不能再结算一次。
            var result=duel.GameOver(won);
            if(won && result!=null && world==PlayerStatManagerData.Instance && enabledForVersion())
            {
                if(native && naturalScene==handle && naturalWorld==world && roadManager==duel)
                {
                    Clear();
                    departedScene=handle;
                    pendingStory="ch5_6_6_2";
                    naturalFollow=true;
                }
                if(pendingStory=="ch5_6_6_2" && departedScene==handle && battleScene==0)
                    meiPromise=new MeiPromise{World=world,Goal=goal};
            }
            duel.StartCoroutine(result);
        }

        private static bool FirstMeiPresent(CombatManager m)=>
            m.CurrentRounds>=1 && m.CurrentRounds<8 && EnemyIs(m,"Enemy_小梅_入魔_001") &&
            NativeRouteJump.CurrentFlag("M50045")==0 && NativeRouteJump.CurrentFlag("TC0001")==0;

        // 到再战的第一个出招窗口才消费。不能跨读档、重开、其他战斗，也不补写失败的条件。
        private bool TryMeiFollow(int turn)
        {
            var promise=meiPromise;
            if(promise==null)return false;
            meiPromise=null;
            if(!destination.Wake || turn!=1 || promise.Fight==0 || duelMoveSubmitted ||
               promise.Fight!=UnityEngine.SceneManagement.SceneManager.GetActiveScene().handle ||
               promise.World!=PlayerStatManagerData.Instance || !(roadManager is CombatManager m) ||
               m!=CombatManager.Instance || m.gameObject.scene.handle!=promise.Fight ||
               !EnemyIs(m,"Enemy_小梅_入魔_001") || NativeRouteJump.CurrentFlag("M50044")!=0 ||
               WakeEvent(m)==null || (!PrivateRun() && !Application.isFocused))return false;
            if(promise.Goal!=BattleGoal.WakeMei && promise.Goal!=BattleGoal.Ascend)return false;
            roadsClosed=true;
            if(promise.Goal==BattleGoal.WakeMei)WakeMei(m);
            else
            {
                m.EnableHotKey=false;
                m.UIManager.HideAction();
                m.StartCoroutine(m.GameOver(true));
            }
            return true;
        }

        // 蒙面人第五回合的无伤离场只有一项原版动作。另一项轻伤揭面另写旗标，不复用。
        private static CombatEventActionLoadScene MaskDeparture(CombatManager m)
        {
            if(!MaskPresent(m) || m.CombatLevel.Events==null)return null;
            CombatEventActionLoadScene found=null;
            foreach(var entry in m.CombatLevel.Events)
            {
                var rows=NativeFields.Get<List<CombatEventConditionAction>>(entry,"_conditionAction");
                if(rows==null)continue;
                foreach(var row in rows)
                {
                    var c=NativeFields.Get<List<CombatEventCondition>>(row,"_conditions");
                    if(c==null || c.Count!=1 || !(c[0] is CombatEventConditionRound round) ||
                       NativeFields.Get<int>(round,"_round")!=5 || (int)NativeFields.Get<StatCompareType>(round,"_op")!=0)continue;
                    var actions=NativeFields.Get<List<CombatEventAction>>(row,"_actions");
                    if(found!=null || actions==null || actions.Count!=1 || !(actions[0] is CombatEventActionLoadScene leave) ||
                       Convert.ToInt32(NativeFields.Get<object>(leave,"_type"))!=1)return null;
                    found=leave;
                }
            }
            return found;
        }

        // ExecuteBeforeAction 会再查回合。仅在确认后顺序执行同一条已核实的三个原版动作。
        private static System.Collections.IEnumerator FinishAmbush(CombatManager fight,CombatEventConditionAction stop)
        {
            var actions=NativeFields.Get<List<CombatEventAction>>(stop,"_actions");
            foreach(var action in actions)
            {
                if(fight==null || CombatManager.Instance!=fight)yield break;
                yield return action.Action(fight);
            }
        }

        private static BattleDestination AmbushTarget(CombatManager m,BattleDestination row)
        {
            if(!EnemyIs(m,"Enemy_小梅_001"))return null;
            int eligible=NativeRouteJump.CurrentFlag("TC0001"), finished=NativeRouteJump.CurrentFlag("TC0002"),
                attacked=NativeRouteJump.CurrentFlag("TC0003"), result=NativeRouteJump.CurrentFlag("C00000"),
                bamboo=NativeRouteJump.CurrentFlag("E12004");
            if(BattleDestination.TruceReady(m.CurrentRounds,eligible,finished,attacked,result,bamboo))
                return row.Island?null:row;
            if(bamboo!=1 || NativeRouteJump.CurrentFlag("E13004")!=1 ||
               !BattleDestination.TruceTurn(m.CurrentRounds,eligible,finished,attacked,result))return null;
            return BattleDestination.IslandTarget(NativeRomancePremise.LoverStat().Value,
                NativeRouteJump.CurrentAffinity("Relationship_Girl7_郁竹"),
                NativeRouteJump.CurrentAffinity("Relationship_Girl5_虞小梅"),NativeRouteJump.CurrentFlag("M40064"));
        }

        private static CombatEventConditionAction AmbushTruce(CombatManager m,BattleDestination target)
        {
            if(AmbushTarget(m,target)!=target || m.CombatLevel.Events==null)return null;
            CombatEventConditionAction match=null;
            foreach(var entry in m.CombatLevel.Events)
            {
                var rows=NativeFields.Get<List<CombatEventConditionAction>>(entry,"_conditionAction");
                if(rows==null)continue;
                foreach(var row in rows)
                {
                    var c=NativeFields.Get<List<CombatEventCondition>>(row,"_conditions");
                    if(c==null || c.Count!=3 || !(c[0] is CombatEventConditionRound turn) ||
                       NativeFields.Get<int>(turn,"_round")!=8 || (int)NativeFields.Get<StatCompareType>(turn,"_op")!=0)continue;
                    for(int i=1;i<=2;i++)
                    {
                        if(!(c[i] is CombatEventConditionPlayerStat need) ||
                           NativeFields.Get<int>(need,"_value")!=i-1 || (int)NativeFields.Get<StatCompareType>(need,"_op")!=0 ||
                           NativeFields.Get<FlagData>(NativeFields.Get<object>(need,"_stat"),"_flag")!=
                               MissionManagerData.Instance.GetFlag(i==1?"TC0003":"TC0001") || !need.Check(m))return null;
                    }
                    var actions=NativeFields.Get<List<CombatEventAction>>(row,"_actions");
                    if(match!=null || actions==null || actions.Count!=3 ||
                       !(actions[0] is CombatEventActionModifyFlag flag) || NativeFields.Get<int>(flag,"_state")!=1 ||
                       NativeFields.Get<FlagData>(flag,"_flag")!=MissionManagerData.Instance.GetFlag("TC0002") ||
                       !(actions[1] is CombatEventActionDialog) || !(actions[2] is CombatEventActionLoadScene leave) ||
                       Convert.ToInt32(NativeFields.Get<object>(leave,"_type"))!=1)return null;
                    match=row;
                }
            }
            return match;
        }

        // 半雨屏再战。只向原版的顺序台词提供器索取剩下的台词，再请原版事件自己核条件和切场。
        // 不触发普通胜利面板，也不直接写通关、结缘、奖励或剧情脚本。
        private static CombatEventConditionAction WakeEvent(CombatManager m)
        {
            var events=m.CombatLevel.Events;
            if(events==null || events.Count!=2 || m.PlayerAction.Stat.SequentialTalkProvider==null ||
               !m.PlayerAction.GetEffectKeyList().Contains("S152") ||
               NativeRouteJump.CurrentFlag("M50045")!=1 || NativeRouteJump.CurrentFlag("C00000")!=0)return null;
            var rows=NativeFields.Get<List<CombatEventConditionAction>>(events[1],"_conditionAction");
            if(rows.Count!=17)return null;
            var step=rows[11];
            var conditions=NativeFields.Get<List<CombatEventCondition>>(step,"_conditions");
            var actions=NativeFields.Get<List<CombatEventAction>>(step,"_actions");
            if(conditions.Count!=1 || !(conditions[0] is CombatEventConditionPlayerStat need) ||
               NativeFields.Get<int>(need,"_value")!=6 || (int)NativeFields.Get<StatCompareType>(need,"_op")!=5 ||
               NativeFields.Get<FlagData>(NativeFields.Get<object>(need,"_stat"),"_flag")!=MissionManagerData.Instance.GetFlag("M50044") ||
               actions.Count!=2 || !(actions[0] is CombatEventActionModifyFlag flag) ||
               NativeFields.Get<FlagData>(flag,"_flag")!=MissionManagerData.Instance.GetFlag("C00000") ||
               NativeFields.Get<int>(flag,"_state")!=1 || !(actions[1] is CombatEventActionLoadScene leave) ||
               Convert.ToInt32(NativeFields.Get<object>(leave,"_type"))!=1)return null;
            int count=NativeRouteJump.CurrentFlag("M50044");
            return count>=0 && count<6 && !step.Check(m)?step:null;
        }

        // 仅取 TC0002=1 的夫妻援护。TC0002=2 是另一条原版情节，绝不借用。
        private static List<CombatEventAction> GuardEntrance(CombatManager m)
        {
            if(m.CombatLevel.Events==null || m.CurrentRounds>=5 || !GuardEligible(m))return null;
            List<CombatEventAction> matched=null;
            foreach(var entry in m.CombatLevel.Events)
            {
                var rows=NativeFields.Get<List<CombatEventConditionAction>>(entry,"_conditionAction");
                if(rows==null)continue;
                foreach(var row in rows)
                {
                    var c=NativeFields.Get<List<CombatEventCondition>>(row,"_conditions");
                    if(c==null || c.Count!=2 || !(c[0] is CombatEventConditionRound round) ||
                        NativeFields.Get<int>(round,"_round")!=5 || (int)NativeFields.Get<StatCompareType>(round,"_op")!=0 ||
                        !(c[1] is CombatEventConditionPlayerStat need) || NativeFields.Get<int>(need,"_value")!=1 ||
                        (int)NativeFields.Get<StatCompareType>(need,"_op")!=0 ||
                        NativeFields.Get<FlagData>(NativeFields.Get<object>(need,"_stat"),"_flag")!=MissionManagerData.Instance.GetFlag("TC0002") ||
                        !need.Check(m))continue;
                    var actions=NativeFields.Get<List<CombatEventAction>>(row,"_actions");
                    if(matched!=null || actions==null || actions.Count!=19 ||
                        !(actions[1] is CombatEventActionRemoveAllSupport) || !(actions[7] is CombatEventActionRemoveAllSupport) ||
                        !(actions[3] is CombatEventActionModifyStat cost) || NativeFields.Get<int>(cost,"_value")!=-20 ||
                        Convert.ToInt32(NativeFields.Get<object>(cost,"_type"))!=2 ||
                   Convert.ToInt32(NativeFields.Get<object>(cost,"_valueType"))!=1 ||
                   (int)NativeFields.Get<CombatCharacterType>(cost,"_character")!=1 ||
                   !(actions[5] is CombatEventActionShowImage))return null;
                    foreach(int i in new[]{0,2,4,6,8,10,17})
                        if(!(actions[i] is CombatEventActionDialog))return null;
                    foreach(int i in new[]{9,11,12,13,14,15,16,18})
                    {
                        if(!(actions[i] is CombatEventActionStateEffect apply))return null;
                        var name=i==9?"D005":i<=12?"C231":i<=14?"C212":i<=16?"C251":"C945_1";
                        if((int)NativeFields.Get<CombatCharacterType>(apply,"_character")!=(i==18?1:2) ||
                           Convert.ToInt32(NativeFields.Get<object>(apply,"_type"))!=1 ||
                           NativeFields.Get<string>(NativeFields.Get<object>(apply,"_effect"),"_key")!=name)return null;
                    }
                    matched=actions;
                }
            }
            return matched;
        }

        // 保留全部对白、插画、援手替换、战中消耗及原版离场。目标不跨读档、重开和敌我切换。
        private System.Collections.IEnumerator ShowGuard(CombatManager m,List<CombatEventAction> entrance)
        {
            var w=PlayerStatManagerData.Instance;
            int round=m.CurrentRounds;
            var player=m.PlayerAction;
            var enemy=m.EnemyAction;
            bool OwnsTurn()=>!retired && !suspended && enabledForVersion() && roadsClosed && roadManager==m &&
                m!=null && m==CombatManager.Instance && w!=null && w==PlayerStatManagerData.Instance &&
                w.CurrentScene=="Combat" && w.CurrentSceneKey=="1815_01" && w.CurrentStoryScript=="ch8_2_6_3_3_1" &&
                w.CurrentNextScene=="Story" && m.CurrentRounds==round && m.PlayerAction==player && m.EnemyAction==enemy &&
                m.gameObject.scene.handle==UnityEngine.SceneManagement.SceneManager.GetActiveScene().handle &&
                NativeRouteJump.CurrentFlag("TC0002")==1 && NativeRouteJump.CurrentFlag("TC0003")==0 &&
                NativeRouteJump.CurrentFlag("C00000")==0;
            for(int step=0;step<entrance.Count;step++)
            {
                if(!OwnsTurn())yield break;
                yield return entrance[step].Action(m);
            }
            if(!OwnsTurn())yield break;
            var shield=player.GetEffect("C945_1");
            if(shield==null || shield.Disable || shield.DisplayCount!=10 || player.GetEffect("C945_2")!=null)
            {
                Debug.LogWarning("小竹未能接应，交还原版操作");
                yield return m.UIManager.ShowAction();
                if(OwnsTurn())m.EnableHotKey=true;
                yield break;
            }
            yield return player.InstantlyRemoveEffectByKey("C945_1",true);
        }

        // 栈道前三回合只能用本战原有的第四回合动作，不能跳过败局脚本、掷骰或后继。
        private static CombatEventActionModifyFlag CliffStep(CombatManager m)
        {
            if(!CliffPresent(m) || m.CurrentRounds>=4 || m.CombatLevel.Events==null)return null;
            CombatEventActionModifyFlag found=null;
            foreach(var entry in m.CombatLevel.Events)
            {
                var rows=NativeFields.Get<List<CombatEventConditionAction>>(entry,"_conditionAction");
                if(rows==null)continue;
                foreach(var row in rows)
                {
                    var tests=NativeFields.Get<List<CombatEventCondition>>(row,"_conditions");
                    if(tests==null || tests.Count!=1 || !(tests[0] is CombatEventConditionRound round) ||
                        NativeFields.Get<int>(round,"_round")!=4 || (int)NativeFields.Get<StatCompareType>(round,"_op")!=0)continue;
                    var actions=NativeFields.Get<List<CombatEventAction>>(row,"_actions");
                    if(found!=null || actions==null || actions.Count!=2 || !(actions[0] is CombatEventActionModifyFlag action) ||
                        NativeFields.Get<FlagData>(action,"_flag")!=MissionManagerData.Instance.GetFlag("TC0004") ||
                        NativeFields.Get<int>(action,"_state")!=2)return null;
                    found=action;
                }
            }
            return found;
        }

        private static void LeaveCliff(CombatManager m)
        {
            var stage=MissionManagerData.Instance.GetFlag("TC0004");
            int before=stage.State;
            bool started=false;
            try
            {
                if(before==1)
                {
                    var action=CliffStep(m);
                    // 本版此动作同步写入分流，首次 MoveNext 即返回 false。
                    if(action==null || action.Action(m).MoveNext())return;
                }
                if(stage.State!=2 || NativeRouteJump.CurrentFlag("C00000")!=0)return;
                m.EnableHotKey=false;
                m.UIManager.HideAction();
                started=m.StartCoroutine(m.GameOver(false))!=null;
            }
            finally
            {
                if(!started && before==1 && stage.State==2 && NativeRouteJump.CurrentFlag("C00000")==0)
                    stage.State=before;
            }
        }

        private static void WakeMei(CombatManager m)
        {
            var step=WakeEvent(m);
            if(step==null)return;
            var counter=MissionManagerData.Instance.GetFlag("M50044");
            int start=counter.State;
            var speak=m.PlayerAction.Stat.SequentialTalkProvider;
            bool handed=false;
            try
            {
                for(int n=start;n<6;n++)
                    if(string.IsNullOrEmpty(speak()) || counter.State!=n+1)
                        throw new InvalidOperationException("小梅未接上下一句");
                if(!step.Check(m))throw new InvalidOperationException("原版未认可唤醒条件");
                m.EnableHotKey=false;
                m.UIManager.HideAction();
                m.StartCoroutine(step.ExecuteBeforeAction(m));
                handed=true;
            }
            finally
            {
                if(!handed && NativeRouteJump.CurrentFlag("C00000")==0)counter.State=start;
            }
        }
    }
}
