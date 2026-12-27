using System;
using Mortal.Combat;
using Mortal.Battle;
using Mortal.Core;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Xunji.ExecutionNative;
using Xunji.Product;

namespace Xunji.StoryMap
{
    internal sealed partial class BattleAssist
    {
        private BattleRoadPanel roads;
        private BattleDestination destination;
        // 自然遇敌与原版战斗读档只登记本场提示。不接管寻迹的来路、减伤或重开。
        private BattleDestination naturalRoad;
        private PlayerStatManagerData naturalWorld;
        private int naturalScene;
        private GameOverType? naturalResult;
        private bool naturalFollow;
        private Component roadManager;
        private bool roadsClosed;
        private int commandFrame=-1;
        private Button requested;
        private BattleGoal requestedGoal;

        private void ClearRoads()
        {
            ForgetAllegiance();
            meiPromise=null;
            ending=null;
            roads?.Release();
            destination=null;roads=null;requested=null;roadManager=null;
            roadsClosed=false;commandFrame=-1;
            naturalRoad=null;naturalWorld=null;naturalScene=0;naturalResult=null;naturalFollow=false;
        }

        // 只认原版当前场景、战点、后话三者吻合的特殊战斗。还须原版动作或暂停面板就绪。
        private bool FindNaturalRoad()
        {
            if(nextLevel!=null || boundFight!=null || pendingStory!=null || defeatedScene!=0 ||
                suspended || retired)return false;
            var scene=SceneManager.GetActiveScene();
            if(scene.handle==0 || (scene.name!="Combat" && scene.name!="Battle"))return false;
            var w=PlayerStatManagerData.Instance;
            if(w==null || w.CurrentScene!=scene.name)return false;
            var found=BattleDestination.Find(scene.name,w.CurrentSceneKey,w.CurrentStoryScript,w.CurrentNextScene);
            if(found==null || !enabledForVersion())return false;
            if(scene.name=="Battle")
            {
                if(found.Level!="4001" || StoryConnection==null || !StoryConnection.CanGuideCivilWar)return false;
            }
            else if(!(found.Ambush || found.Wake || found.Guard || found.Mask || found.Cliff || found.FirstMei))return false;
            naturalRoad=found;naturalWorld=w;naturalScene=scene.handle;
            return true;
        }

        private bool RoadReady(out Component anchor,out int turn)
        {
            turn=0;anchor=null;
            int handle=naturalRoad==null?battleScene:naturalScene;
            var level=naturalRoad?.Level??nextLevel;
            if(roadsClosed || suspended || retired || handle==0 || level==null ||
                !enabledForVersion() || commandFrame==Time.frameCount)return false;
            var scene=SceneManager.GetActiveScene();
            var world=PlayerStatManagerData.Instance;
            if(scene.handle!=handle || world==null || world.CurrentScene!=scene.name ||
                world.CurrentSceneKey!=level || world.CurrentNextScene!="Story" ||
                (boundFight!=null && !boundFight.Matches(scene.name,level,world.CurrentStoryScript,world.CurrentNextScene)))
                return false;
            var row=BattleDestination.Find(scene.name,level,world.CurrentStoryScript,world.CurrentNextScene);
            if(row==null || (naturalRoad!=null && (row!=naturalRoad || world!=naturalWorld ||
                nextLevel!=null || battleScene!=0 || boundFight!=null || pendingStory!=null || defeatedScene!=0)))return false;
            if(destination!=null && (destination.Script!=row.Script || destination.Level!=row.Level ||
                destination.Scene!=row.Scene))return false;

            Component owner;
            if(scene.name=="Combat" && (IsDuel || naturalRoad!=null))
            {
                var m=CombatManager.Instance;
                if(m==null || m.UIManager==null || !m.EnableHotKey || m.CurrentRounds<1 || Time.timeScale<=0 ||
                    m.CombatLevel==null || m.CombatLevel.name!="CL_"+level || m.CombatLevel.DeadEnd!=row.Fatal ||
                    m.CombatLevel.ConditionResult?.Length!=(row.Wake?1:0) || !(m.EnemyAction?.Character is CombatEnemyController) ||
                    m.PlayerAction?.Stat==null || m.EnemyAction.Stat==null ||
                    m.PlayerAction.Stat.CurrentHealth<=0 || m.EnemyAction.Stat.CurrentHealth<=0)return false;
                var panel=NativeFields.Get<CombatActionButtonPanel>(m.UIManager,"_actionPanel");
                var group=panel==null?null:NativeFields.Get<CanvasGroup>(panel,"_canvasGroup");
                if(group==null || !group.isActiveAndEnabled || !group.interactable ||
                   !group.blocksRaycasts || group.alpha<.98f)return false;
                if(row.Wake && (destination==null || requested!=null) && WakeEvent(m)==null)return false;
                if(row.Ambush)
                {
                    row=AmbushTarget(m,row);
                    // 打开后前情改变，旧确认键不得改投另一条后续。
                    if(row==null || destination!=null && destination!=row)
                    {
                        return false;
                    }
                }
                if(row.Mask && !MaskPresent(m))return false;
                if(row.Mask && (destination==null || requested!=null) && MaskDeparture(m)==null)return false;
                if(row.Guard && (!GuardEligible(m) || (m.CurrentRounds<5 &&
                    (destination==null || requested!=null) && GuardEntrance(m)==null)))return false;
                if(row.FirstMei && !FirstMeiPresent(m))return false;
                if(row.Cliff && (!CliffPresent(m) || (row.EarlyCliff(m.CurrentRounds) &&
                    (destination==null || requested!=null) && CliffStep(m)==null)))return false;
                anchor=panel;owner=m;turn=m.CurrentRounds;
            }
            else if(scene.name=="Battle" && (IsTeam || naturalRoad!=null))
            {
                // 只借用原版暂停菜单，不主动抓鼠标，也不会让玩家在读字时挨打。
                var m=GameLevelManager.Instance;
                if(naturalRoad!=null && (StoryConnection==null || !StoryConnection.CanGuideCivilWar))return false;
                if(m==null || !m.IsReady || !m.IsPause || m.IsGameOver || m.IsEventPlaying || Time.timeScale!=0)return false;
                var config=NativeFields.Get<Mortal.Battle.BattleLevel>(m,"_levelData");
                if(config==null || config.name!="BL_"+level || config.DisablePause || !config.VitoryDefeat)return false;
                anchor=NativeFields.Get<Mortal.Battle.PausePanel>(m,"_pausePanel");owner=m;
            }
            else return false;
            if(anchor==null || !anchor.gameObject.activeInHierarchy || owner.gameObject.scene.handle!=handle ||
                destination!=null && roadManager!=owner)return false;
            destination=row;
            roadManager=owner;
            return true;
        }

        private static bool EnemyIs(CombatManager m,string expected)
        {
            var enemy=NativeFields.Get<UnityEngine.Object>(m.CombatLevel,"_enemyStat");
            return enemy!=null && enemy.name==expected;
        }

        private static bool CliffPresent(CombatManager m)=>
            EnemyIs(m,"Enemy_鐵冠道人_001") && NativeRouteJump.CurrentFlag("C00000")==0 &&
            BattleDestination.CliffReady(m.CurrentRounds,NativeRouteJump.CurrentFlag("TC0004"),
                NativeRouteJump.CurrentFlag("TC0005"));

        private static bool MaskPresent(CombatManager m)
        {
            if(m.CurrentRounds>=5 || NativeRouteJump.CurrentFlag("G11004")!=1 ||
               NativeRouteJump.CurrentFlag("E12003")!=1 || NativeRouteJump.CurrentFlag("TC0001")!=0 ||
               NativeRouteJump.CurrentFlag("C00000")!=0 || Mathf.RoundToInt(m.EnemyAction.Stat.CurrentHealthPct)<=99)return false;
            return EnemyIs(m,"Enemy_小梅_600");
        }

        private static bool GuardEligible(CombatManager m)
        {
            if(!EnemyIs(m,"Enemy_丐幫長老_001") || NativeRouteJump.CurrentFlag("TC0002")!=1 ||
               NativeRouteJump.CurrentFlag("TC0003")!=0 || NativeRouteJump.CurrentFlag("C00000")!=0 ||
               NativeRouteJump.CurrentFlag("G11006")!=1 || NativeRouteJump.CurrentFlag("M60015")!=1 ||
               NativeRomancePremise.LoverStat().Value!=6)return false;
            if(m.CurrentRounds<5)return m.PlayerAction.GetEffect("C945_1")==null && m.PlayerAction.GetEffect("C945_2")==null;
            var support=m.PlayerAction.GetEffect("C945_1");
            return support!=null && !support.Disable && support.DisplayCount>=1 && support.DisplayCount<=10 &&
                m.PlayerAction.GetEffect("C945_2")==null;
        }

        private int RoadProgress()
        {
            if(destination.Cliff)return NativeRouteJump.CurrentFlag("TC0004");
            if(destination.Wake)return NativeRouteJump.CurrentFlag("M50044");
            if(destination.Guard)return ((CombatManager)roadManager).PlayerAction.GetEffect("C945_1")?.DisplayCount??0;
            if(destination.Level=="4001")return PlayerStatManagerData.Instance.Stats.Get(GameStatType.道德).Value;
            return 0;
        }

        private bool LiveRoad(BattleRoadPanel panel)
        {
            if(panel==null || panel!=roads || !panel.Visible)return false;
            return (PrivateRun() || Application.isFocused) && RoadReady(out _,out var turn) && panel.SameTurn(turn);
        }

        private void RequestRoad(BattleRoadPanel source,BattleGoal pick)
        {
            if(requested!=null || source!=roads || destination?.Goal(pick)==null)return;
            requestedGoal=pick;requested=source.Confirm;
        }

        // 等同帧的原版出招与返回操作先处理完。只有仍在原回合的那枚确认键能交还原版结算。
        private void RefreshRoads()
        {
            AdvanceAllegiance();
            if(roadsClosed || ProductBuild.Id!="27412509")return;
            var button=requested;
            requested=null;
            try
            {
                if(battleScene==0 && naturalRoad==null && !FindNaturalRoad())return;
                if(battleScene!=0 && ContinueEnding())return;
                if(!RoadReady(out var anchor,out var turn))
                {
                    roads?.Hide();
                    return;
                }
                if(meiPromise!=null && meiPromise.Fight!=0 && TryMeiFollow(turn))return;
                if(roads==null)
                {
                    var canvas=anchor.GetComponentInParent<Canvas>()?.rootCanvas;
                    if(canvas==null || canvas.renderMode==RenderMode.WorldSpace ||
                       canvas.GetComponent<GraphicRaycaster>()?.isActiveAndEnabled!=true)return;
                    var font=MortalStoryMap.NativeMapFont.Resolve();
                    MortalStoryMap.NativeMapFont.Require(font,"如何应战战后去向（剧透）胜败继续交手返回收起",28);
                    roads=new BattleRoadPanel(canvas,anchor.transform,font,destination,LiveRoad,RequestRoad,RoadProgress);
                }
                if(!roads.Alive){roadsClosed=true;return;}
                roads.Show(turn);
                if(button==null || button!=roads.Confirm || !button.isActiveAndEnabled ||
                    !roads.Visible || destination.HintOnly(turn) || destination.Goal(requestedGoal)==null || (!PrivateRun() && !Application.isFocused))return;
                // 接到确认后再查一次原版事件和计数，不能把修仙误结算成唤醒。
                if(destination.Wake && (WakeEvent((CombatManager)roadManager)==null ||
                    (requestedGoal==BattleGoal.Ascend && !BattleDestination.CanAscend(NativeRouteJump.CurrentFlag("M50044")))))return;
                if(destination.Ambush)
                {
                    if(requestedGoal!=BattleGoal.Truce || !(roadManager is CombatManager fight))return;
                    var stop=AmbushTruce(fight,destination);
                    if(stop==null)return;
                    roadsClosed=true;
                    roads.Hide();
                    fight.EnableHotKey=false;
                    fight.UIManager.HideAction();
                    fight.StartCoroutine(FinishAmbush(fight,stop));
                    return;
                }
                roadsClosed=true;
                roads.Hide();
                bool requestedWin=destination.Cliff ? requestedGoal==BattleGoal.CliffWin :
                    requestedGoal==destination.First || requestedGoal==BattleGoal.Ascend;
                var win=destination.Level=="4001"?roads.Repel:requestedWin;
                if(roadManager is CombatManager duel)
                {
                    if(destination.Guard)
                    {
                        // B_Defence_004 余次耗尽时使用同一个移除入口。让 S_059 处理标记和离场。
                        if(win || !GuardEligible(duel))return;
                        var entrance=duel.CurrentRounds<5?GuardEntrance(duel):null;
                        if(duel.CurrentRounds<5 && entrance==null)return;
                        duel.EnableHotKey=false;
                        duel.UIManager.HideAction();
                        if(entrance!=null)
                            duel.StartCoroutine(ShowGuard(duel,entrance));
                        else duel.StartCoroutine(duel.PlayerAction.InstantlyRemoveEffectByKey("C945_1",true));
                        return;
                    }
                    if(destination.FirstMei){FirstMeiResult(duel,requestedGoal);return;}
                    if(destination.Mask && requestedGoal==BattleGoal.MaskReveal)
                    {
                        var leave=MaskDeparture(duel);
                        if(leave==null)return;
                        duel.EnableHotKey=false;
                        duel.UIManager.HideAction();
                        duel.StartCoroutine(leave.Action(duel));
                        return;
                    }
                    if(requestedGoal==BattleGoal.WakeMei){WakeMei(duel);return;}
                    if(destination.Cliff)
                    {
                        if(!CliffPresent(duel))return;
                        if(requestedGoal==BattleGoal.CliffEscape)
                        {
                            LeaveCliff(duel);
                            return;
                        }
                        if(requestedGoal!=BattleGoal.CliffWin &&
                            (requestedGoal!=BattleGoal.CliffDefeat || !destination.EarlyCliff(turn)))return;
                    }
                    else if(requestedGoal!=BattleGoal.Ascend && requestedGoal!=BattleGoal.Fall &&
                       !(destination.Mask && requestedGoal==BattleGoal.MaskTragedy && MaskPresent(duel)))return;
                    // 与原版认输、胜负结算共用同一协程。由原版写结果、条件、后继及存档。
                    duel.EnableHotKey=false;
                    duel.UIManager.HideAction();
                    duel.StartCoroutine(duel.GameOver(win));
                }
                else if(roadManager is GameLevelManager team)
                {
                    // 敌方得胜也有后续，不能用 PlayerDie 或 GiveUpExecute 代替。
                    var world=PlayerStatManagerData.Instance;
                    var karma=world.Stats.Get(GameStatType.道德);
                    if(StoryConnection==null || karma==null || karma.Value!=roads.Karma ||
                       (!requestedWin && karma.Value!=karma.FinalValue))return;
                    var intent=new Allegiance{World=world,Karma=roads.Karma,Betray=!requestedWin,Through=!requestedWin && roads.Through};
                    var origin=naturalRoad!=null;
                    var handle=origin?naturalScene:battleScene;
                    team.PauseGame(false);
                    if(!team.IsGameOver && !team.IsPause && team==roadManager &&
                        team.gameObject.scene.handle==handle && SceneManager.GetActiveScene().handle==handle &&
                        world==PlayerStatManagerData.Instance && world.CurrentSceneKey=="4001" &&
                        world.CurrentStoryScript=="ch4_3_4" && world.CurrentNextScene=="Story")
                    {
                        var outcome=win?GameOverType.FriendWin:GameOverType.EnemyWin;
                        // 仅在这一次同步调用内接受原版结算回执。看过提示后自行打完不进入此路径。
                        if(origin)naturalResult=outcome;
                        try{team.ShowGameOver(outcome,true);}
                        finally{naturalResult=null;}
                        if(team.IsGameOver && pendingStory=="ch4_3_4" && world==PlayerStatManagerData.Instance)
                            allegiance=intent;
                    }
                }
            }
            catch(Exception e)
            {
                roadsClosed=true;
                roads?.Hide();
                Debug.LogWarning("战后去向已收起 "+e.GetBaseException().Message);
            }
        }

    }
}
