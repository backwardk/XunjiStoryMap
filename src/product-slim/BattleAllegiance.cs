using System;
using Fungus;
using Mortal.Combat;
using UnityEngine.SceneManagement;
using Mortal.Core;
using Mortal.Story;
using UnityEngine;
using Xunji.Product;
using Xunji.ExecutionNative;

namespace Xunji.StoryMap
{
    // 内战胜负决定战功。其后才问是否护师。两个维度分别交给原版处理。
    internal sealed partial class BattleAssist
    {
        internal NativeExecutionConnection StoryConnection;
        private Allegiance allegiance;

        private sealed class Allegiance
        {
            internal PlayerStatManagerData World;
            internal int Karma;
            internal bool Betray,Adjusted,Checked,Through;
            internal string Next;
            internal SourceCursor Cursor;
            internal int CheckFrame;
        }

        // 只接本次原版叛门选项带出的两场决斗。任一场发生读档、玩家先出招或场景不符即失效。
        private Allegiance ending;
        private bool resolvingEnding;

        private bool ContinueEnding()
        {
            var token=ending;
            if(token==null)return false;
            if(token.World!=PlayerStatManagerData.Instance || token.Next!=nextLevel ||
               !enabledForVersion() || suspended || retired || duelMoveSubmitted ||
               (nextLevel!="1402_02" && nextLevel!="1402_03"))
            {ending=null;return false;}
            var m=CombatManager.Instance;
            if(m==null || m.gameObject.scene.handle!=battleScene ||
               SceneManager.GetActiveScene().handle!=battleScene || m.CombatLevel==null ||
               m.UIManager==null || !m.gameObject.activeInHierarchy || !m.EnableHotKey || m.CurrentRounds<1 ||
               Time.timeScale<=0 || (!PrivateRun() && !Application.isFocused))return true;
            var world=token.World;
            var after=nextLevel=="1402_02"?"ch4_3_6_1":"ch4_3_6_2";
            if(m.CurrentRounds!=1 || m.CombatLevel.name!="CL_"+nextLevel || !m.CombatLevel.DeadEnd ||
               m.CombatLevel.ConditionResult?.Length!=0 || world.CurrentSceneKey!=nextLevel ||
               world.CurrentStoryScript!=after || world.CurrentNextScene!="Story" ||
               !(m.EnemyAction?.Character is CombatEnemyController) || !(m.PlayerAction?.Stat?.CurrentHealth>0) ||
               !(m.EnemyAction.Stat?.CurrentHealth>0))
            {ending=null;return false;}
            var panel=NativeFields.Get<CombatActionButtonPanel>(m.UIManager,"_actionPanel");
            var group=panel==null?null:NativeFields.Get<CanvasGroup>(panel,"_canvasGroup");
            if(group==null || !group.isActiveAndEnabled || !group.interactable || !group.blocksRaycasts || group.alpha<.98f)return true;
            if(commandFrame==Time.frameCount){ending=null;return false;}
            resolvingEnding=true;
            try
            {
                // 原版仍逐场执行胜利事件与后话，不写胜利标记、奖励或结局编号。
                m.EnableHotKey=false;
                m.UIManager.HideAction();
                m.StartCoroutine(m.GameOver(true));
            }
            finally
            {
                resolvingEnding=false;
                if(battleScene!=0)ending=null;
            }
            return true;
        }

        private void ForgetAllegiance()
        {
            var intent=allegiance;
            allegiance=null;
            if(intent==null || !intent.Adjusted || intent.World!=PlayerStatManagerData.Instance)return;
            var karma=intent.World.Stats.Get(GameStatType.道德);
            if(karma?.Value==39)karma.SetValue(intent.Karma);
        }

        // 只在原版将要询问此项条件时应用预览过的前情。原版自行判断道德并产生菜单。
        internal void BeforeAllegiance(SourceCursor cursor)
        {
            var intent=allegiance;
            if(intent==null)return;
            if(cursor?.Script!="ch4_3_4" || !cursor.Same(intent.Cursor) || intent.Checked ||
               pendingStory!=cursor.Script || intent.World!=PlayerStatManagerData.Instance || !enabledForVersion())
            {ForgetAllegiance();return;}
            var karma=intent.World.Stats.Get(GameStatType.道德);
            if(karma==null || karma.Value!=intent.Karma || (intent.Betray && karma.Value!=karma.FinalValue))
            {ForgetAllegiance();return;}
            intent.Checked=true;
            intent.CheckFrame=Time.frameCount;
            if(intent.Betray && karma.Value>=40)
            {
                intent.Adjusted=true;
                karma.SetValue(39);
                if(karma.Value!=39 || karma.FinalValue!=39){ForgetAllegiance();return;}
            }
        }

        private void AdvanceAllegiance()
        {
            var intent=allegiance;
            if(intent==null || !intent.Checked)return;
            try
            {
                if(StoryConnection==null || intent.World!=PlayerStatManagerData.Instance ||
                   !enabledForVersion() || Time.frameCount-intent.CheckFrame>120)
                {ForgetAllegiance();return;}
                var menu=MenuDialog.ActiveMenuDialog;
                if(menu==null || !menu.isActiveAndEnabled || menu.DisplayedOptionsCount==0)return;
                var key=intent.Betray?"O_4_3_4_002":"O_4_3_4_001";
                var karma=intent.World.Stats.Get(GameStatType.道德);
                if(karma.Value!=(intent.Adjusted?39:intent.Karma) || !StoryConnection.TryAllegiance(intent.Cursor,key,out var owner,out var button))return;
                // 执行选择时原版能同步切场。先消费本次授权，不能在重入时还原已正式选定的分支。
                allegiance=null;
                try{button.onClick.Invoke();}
                finally
                {
                    if(!owner.Lease.Consumed)
                    {
                        allegiance=intent;
                        ForgetAllegiance();
                    }
                }
                if(!owner.Lease.Consumed || owner.Lease.Executed!=1)return;
                if(intent.Through && intent.Betray && pendingStory=="ch4_3_4" &&
                   intent.World==PlayerStatManagerData.Instance)
                {
                    intent.Next="1402_02";
                    ending=intent;
                }
            }
            catch(Exception e)
            {
                ForgetAllegiance();
                Debug.LogWarning("内战去向已交还原版 "+e.GetBaseException().Message);
            }
        }
    }
}

namespace Xunji.ExecutionNative
{
    public sealed partial class NativeExecutionConnection
    {
        internal bool CanGuideCivilWar=>!disposed && active==this &&
            Phase==Xunji.Execution.ExecutionPhase.Idle && !ContinuationActive;

        internal bool TryAllegiance(SourceCursor start,string key,out NativeChoiceOwner owner,out UnityEngine.UI.Button answer)
        {
            owner=null;answer=null;
            if(disposed || start==null || start.Script!="ch4_3_4" || !start.Same(source.Start) ||
                (key!="O_4_3_4_001" && key!="O_4_3_4_002"))return false;
            var boundary=source.Read();
            if(boundary.Kind!=SourceBoundaryKind.ChoiceWait || boundary.Cursor.Generation!=start.Generation ||
               boundary.Cursor.LuaOwnerId!=start.LuaOwnerId || boundary.Cursor.SceneHandle!=start.SceneHandle ||
               boundary.Cursor.Script!=start.Script)return false;
            var current=choices.Require(boundary);
            var expected=LocalizationManager.Instance.LocaleResolver.GetStoryText(key);
            if(string.IsNullOrEmpty(expected))return false;
            foreach(var b in current.Buttons)
            {
                if(b==null || !b.isActiveAndEnabled || !b.IsInteractable())continue;
                var text=new TextAdapter();text.InitFromGameObject(b.gameObject,true);
                if(text.Text!=key && text.Text!=expected)continue;
                if(answer!=null)return false;
                answer=b;
            }
            owner=current;
            return answer!=null;
        }
    }
}
