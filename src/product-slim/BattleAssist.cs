using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection.Emit;
using System.Security.Cryptography;
using HarmonyLib;
using Mortal.Battle;
using Mortal.Combat;
using Mortal.Core;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.UI;
using Xunji.ExecutionNative;
using Xunji.Product;
using BattleCharacter=Mortal.Battle.Character;
using Flight=Mortal.Battle.Weapon;

namespace Xunji.StoryMap
{
    internal sealed partial class BattleAssist:MonoBehaviour
    {
        private const string DuelRoute="route:M2004_01@M2000_01";
        private const string BattleRoute="route:M3002_01@M3001_01";
        private const string DuelLevel="1202_01";
        private const string BattleLevel="4001";
        private static BattleAssist instance;
        private Harmony patches;
        private bool retired,suspended;
        private Func<bool> enabledForVersion;
        private string nextLevel;
        private StoryFight boundFight,defeatedFight;
        private bool IsTeam=>nextLevel==BattleLevel || boundFight?.Scene=="Battle";
        private bool IsDuel=>nextLevel==DuelLevel ||
            nextLevel=="1402_01" || nextLevel=="1402_02" || nextLevel=="1402_03" || boundFight?.Scene=="Combat";
        private int battleScene;
        // 连战只保留待核的原版后继和场景身份，不保留上场选择。每一段都要重新经过剧情。
        private string pendingStory;
        private StoryFight.Journey journey;
        private StoryFight.Passage passage;
        private int departedScene,interludeScene;
        // 阵亡时立即撤销减伤。仅保留同一个结算面板发起重开的资格。
        private int defeatedScene;
        private bool restartRequested;
        private bool assisted;
        private bool duelMoveSubmitted;

        internal static BattleAssist Install(Func<bool> enabled,Action<string> log,out bool conflict)
        {
            conflict=false;
            if(!ReferenceEquals(instance,null))return null;
            var harmony=new Harmony("local.mortal.storymap.xunji.battle.assist");
            GameObject owner=null;
            bool patching=false;
            try
            {
                if(!string.Equals(ProductBuild.Id,"27232455",StringComparison.Ordinal) &&
                   !string.Equals(ProductBuild.Id,"27412509",StringComparison.Ordinal))return null;
                RequireHash("Mortal.Combat.dll","16B3D6C6619B6FDD3A1579BFF11448B27088660D0A5D567010ACF81A9A10F495");
                RequireHash("Mortal.Battle.dll","316CD68DAE461CEF03B88A7AF7EA70A8E87E27ED04BFDE6BF819718B9F66386A");
                var sequences=new[]{typeof(int[]),typeof(bool),typeof(string)};
                var attack=AccessTools.DeclaredMethod(typeof(CombatEnemyController),"Attack",sequences);
                var ultimate=AccessTools.DeclaredMethod(typeof(CombatEnemyController),"Ultimate",sequences);
                var single=AccessTools.DeclaredMethod(typeof(CombatEnemyController),"Weapon",new[]{typeof(int),typeof(bool),typeof(string)});
                var duel=AccessTools.DeclaredMethod(typeof(CombatManager),"GetTotalDamage");
                var battle=AccessTools.DeclaredMethod(typeof(BattleCharacter),"TakeDamage");
                var knife=AccessTools.DeclaredMethod(typeof(KnifeWeapon),"Attack",new[]{AccessTools.TypeByName("UnityEngine.Collider")});
                var ball=AccessTools.DeclaredMethod(typeof(BallWeapon),"OnAttack",Type.EmptyTypes);
                var submit=AccessTools.DeclaredMethod(typeof(CombatActionButton),"OnSubmit");
                var retry=AccessTools.DeclaredMethod(typeof(GameOverPanel),"RestartButtonClick",Type.EmptyTypes);
                var resume=AccessTools.DeclaredMethod(typeof(CombatManager),"LoadNextScene",Type.EmptyTypes);
                var gameOver=AccessTools.DeclaredMethod(typeof(CombatManager),"GameOver",new[]{typeof(bool)});
                var targets=new[]{duel,attack,ultimate,single,battle,submit,retry,knife,ball,resume,gameOver};
                if(targets.Any(method=>method==null) ||
                    NativeFields.Field(typeof(CombatCharacterController),"_targetAction").FieldType!=typeof(CombatActionController))
                    throw new InvalidOperationException("原版战斗入口缺失");
                foreach(var target in targets)NativeFields.RequireFree("单场减伤",target);
                var hits=new HarmonyMethod(typeof(BattleAssist),nameof(AdjustDuelHits));
                patching=true;
                harmony.Patch(attack,prefix:hits);
                harmony.Patch(ultimate,prefix:hits);
                harmony.Patch(single,prefix:new HarmonyMethod(typeof(BattleAssist),nameof(AdjustDuelHit)));
                harmony.Patch(battle,transpiler:new HarmonyMethod(typeof(BattleAssist),nameof(AdjustBattleHealth)));
                var flight=new HarmonyMethod(typeof(BattleAssist),nameof(ObserveFlightSource));
                harmony.Patch(knife,transpiler:flight);
                harmony.Patch(ball,transpiler:flight);
                harmony.Patch(submit,prefix:new HarmonyMethod(typeof(BattleAssist),nameof(MarkFirstDuelMove)));
                harmony.Patch(retry,postfix:new HarmonyMethod(typeof(BattleAssist),nameof(AfterNativeRestart)));

                harmony.Patch(gameOver,
                    postfix:new HarmonyMethod(typeof(BattleAssist),nameof(EndDuel)));
                harmony.Patch(resume,postfix:new HarmonyMethod(typeof(BattleAssist),nameof(ResumeScriptedDuel)));
                owner=new GameObject("Xunji_BattleAssist");
                owner.hideFlags=HideFlags.HideAndDontSave;
                DontDestroyOnLoad(owner);
                var created=owner.AddComponent<BattleAssist>();
                created.enabledForVersion=enabled;
                created.patches=harmony;
                NativeExecutionConnection.BattleSettled+=created.OnBattleSettled;
                instance=created;
                return created;
            }
            catch(Exception error)
            {
                if(owner!=null)Destroy(owner);
                if(patching)harmony.UnpatchSelf();
                conflict=error is Xunji.Product.OccupiedHook;
                log("单场减伤未启用："+error.GetBaseException().Message);
                return null;
            }
        }

        // 常驻对象的销毁会推迟到帧末。先断开旧桥，再允许同帧重开，避免迟到的销毁撤掉新桥的补丁。
        private void Retire()
        {
            if(retired)return;
            Clear();
            NativeExecutionConnection.BattleSettled-=OnBattleSettled;
            if(ReferenceEquals(instance,this))
            {
                patches?.UnpatchSelf();
                instance=null;
            }
            patches=null;
            enabledForVersion=null;
            retired=true;
        }

        internal void Release()
        {
            if(retired)return;
            Retire();
            if(this!=null)Destroy(gameObject);
        }

        private void OnDestroy()=>Retire();

        private static void RequireHash(string assembly,string expected)
        {
            using(var input=File.OpenRead(Path.Combine(Application.dataPath,"Managed",assembly)))
            using(var sha=SHA256.Create())
            {
                var actual=BitConverter.ToString(sha.ComputeHash(input)).Replace("-","");
                if(actual!=expected)throw new InvalidOperationException(assembly+" 与减伤核对版本不同");
            }
        }

        internal void Arm(string route)
        {
            Clear();
            if(retired || suspended)return;
            if(route==DuelRoute)nextLevel=DuelLevel;
            else if(route==BattleRoute || route=="route:M3002_01@M3001_02" ||
                route=="route:M3002_01@M3001_03")nextLevel=BattleLevel;
            else
            {
                pendingStory=StoryFight.OpeningFor(route);
                if(route!=null && StoryFight.Journey.TryOpening(route,out _))journey=new StoryFight.Journey();
            }
        }

        internal void Clear()
        {
            ClearRoads();
            RemoveBadge();
            nextLevel=null;
            boundFight=defeatedFight=null;
            battleScene=0;
            pendingStory=null;
            journey=null;
            passage=StoryFight.Passage.Ordinary;
            departedScene=interludeScene=0;
            defeatedScene=0;
            restartRequested=false;
            assisted=false;
            duelMoveSubmitted=false;
        }

        private void OnEnable()
        {
            if(retired)return;
            suspended=false;
            SceneManager.activeSceneChanged+=SceneChanged;
        }
        private void OnDisable()
        {
            suspended=true;
            SceneManager.activeSceneChanged-=SceneChanged;
            Clear();
        }

        private void SceneChanged(Scene previous,Scene current)
        {
            if(meiPromise!=null && meiPromise.Fight!=0 && meiPromise.Fight!=current.handle)meiPromise=null;
            if(naturalRoad!=null)ClearRoads();
            if(defeatedScene!=0)
            {
                ObserveRestartScene(current.name,current.handle);
                return;
            }
            if(pendingStory!=null)
            {
                ObservePassage(current.name,current.handle);
                return;
            }
            if(battleScene!=0 || current.name=="Free" || current.name=="Title" || current.name=="GameOver")
                Clear();
            // 实际战点在场景对象就绪后读取，避免用上一个场景的 CurrentSceneKey。
        }

        private static void AfterNativeRestart(GameOverPanel __instance)
        {
            var current=instance;
            if(current==null || current.defeatedScene==0 || __instance==null)return;
            var scene=SceneManager.GetActiveScene();
            if(scene.name=="Battle" && scene.handle==__instance.gameObject.scene.handle)
                current.RequestRestart(scene.handle);
        }

        private void RequestRestart(int source)
        {
            if(source!=0 && defeatedScene==source)restartRequested=true;
        }

        private void ObserveRestartScene(string name,int handle)
        {
            // 卸载旧战役后，常驻 CoreScenes 也可能短暂成为活动场景。
            // 仅携带已点原版重开的资格，阵亡时已清掉的减伤选择不能恢复。
            if(restartRequested && defeatedScene!=0 && handle!=0 && handle!=defeatedScene &&
                (name=="Loading1" || name=="CoreScenes"))return;
            bool retry=restartRequested && defeatedScene!=0 && handle!=0 &&
                handle!=defeatedScene && name=="Battle";
            var resume=defeatedFight;
            Clear();
            // 等 Update 核对版本、场景和实际战点。只恢复选择入口，不继承上次的选择。
            if(retry)
            {
                boundFight=resume;
                nextLevel=resume?.Level??BattleLevel;
            }
        }

        private void Update()
        {
            if(nextLevel==null && defeatedScene==0 && pendingStory==null)return;
            if(!enabledForVersion()){Clear();return;}
            if(nextLevel==null && pendingStory==null)return;
            var scene=SceneManager.GetActiveScene();
            // 结算面板可能停留多帧，原场退出前不消费后继资格。
            if(pendingStory!=null && scene.handle==departedScene)return;
            if(scene.name!="Combat" && scene.name!="Battle" && !(scene.name=="Story" && pendingStory!=null))return;
            var world=PlayerStatManagerData.Instance;
            if(world==null || world.CurrentScene!=scene.name)return;
            if(pendingStory!=null)
            {
                ObserveFollowup(scene.name,scene.handle,world.CurrentSceneKey,world.CurrentStoryScript,world.CurrentNextScene);
                return;
            }
            if(boundFight!=null && battleScene==0)
            {
                BindRestart(scene.name,scene.handle,world.CurrentSceneKey,world.CurrentStoryScript,world.CurrentNextScene);
                return;
            }
            BindScene(scene.name,scene.handle,world.CurrentSceneKey);
        }

        // 重开仍须回到同一战役和同一段后话。完整核对后才给新场景一次选择机会。
        private void BindRestart(string name,int handle,string level,string script,string next)
        {
            if(battleScene!=0)return;
            if(name!="Battle" || boundFight==null || !boundFight.Matches(name,level,script,next))
            {Clear();return;}
            BindScene(name,handle,level);
        }

        private void WaitForStory(string script)
        {
            int ended=battleScene;
            var path=boundFight?.Path;
            var carry=naturalFollow && resolvingEnding && ending!=null && script=="ch4_3_6_1";
            Clear();
            naturalFollow=carry;
            if(ended==0)return;
            departedScene=ended;
            pendingStory=script;
            journey=path;
        }

        // 一帧内可连过数段原文。用原版执行时的回执判定行程，不把预填的战后脚本当作到达。
        internal void ObserveScript(SourceCursor start)
        {
            if(meiPromise!=null)
            {
                if(start==null || start.Script!="ch5_6_6_2" || start.Script!=pendingStory ||
                   start.SceneHandle==departedScene || meiPromise.Story!=0 || meiPromise.World!=PlayerStatManagerData.Instance)
                    meiPromise=null;
                else meiPromise.Story=start.SceneHandle;
            }
            if(allegiance!=null)
            {
                if(allegiance.Cursor==null && pendingStory=="ch4_3_4" && start?.Script==pendingStory &&
                   start.SceneHandle!=departedScene && allegiance.World==PlayerStatManagerData.Instance)
                    allegiance.Cursor=start;
                else ForgetAllegiance();
            }
            if(journey==null || pendingStory==null)return;
            if(start==null || start.SceneHandle==departedScene ||
               interludeScene!=0 && interludeScene!=start.SceneHandle && !journey.MayReload ||
               !journey.Advance(pendingStory,start))
            {Clear();return;}
            interludeScene=start.SceneHandle;
        }

        private void ObservePassage(string name,int handle)
        {
            if(handle!=0 && handle!=departedScene && (name=="CoreScenes" || name=="Loading1" ||
                name=="Story" && (interludeScene==0 || journey!=null && (interludeScene==handle || journey.MayReload)) ||
                (name=="Combat" || name=="Battle") && interludeScene!=0 && handle!=interludeScene))return;
            Clear();
        }

        private void ObserveFollowup(string name,int handle,string level,string script,string next)
        {
            if(pendingStory==null)return;
            if(handle==0 || handle==departedScene){Clear();return;}
            if(name=="Story")
            {
                if(journey!=null)return;
                // 调用 ChangeScene 前，原版会把 CurrentStoryScript 改成下一次回来的脚本。
                if(interludeScene==handle)return;
                if(interludeScene!=0 || script!=pendingStory){Clear();return;}
                interludeScene=handle;
                return;
            }
            if(interludeScene==0 || interludeScene==handle){Clear();return;}
            var chapter=journey==null ? StoryFight.Resolve(pendingStory,name,level,script,next,passage) :
                journey.Resolve(name,level,script,next);
            bool matches=chapter!=null || name=="Combat" && next=="Story" &&
                (pendingStory=="ch4_3_4" &&
                    (level=="1402_01" && script=="ch4_3_5_1" || level=="1402_02" && script=="ch4_3_6_1") ||
                 pendingStory=="ch4_3_6_1" && level=="1402_03" && script=="ch4_3_6_2");
            var transfer=ending;
            var pendingForRoad=pendingStory;
            var fromNative=naturalFollow;
            var firstStory=interludeScene;
            var planned=meiPromise;
            Clear();
            if(planned!=null && planned.World==PlayerStatManagerData.Instance && planned.Story==firstStory &&
               pendingForRoad=="ch5_6_6_2" && name=="Combat" && level=="1513_02" && script=="ch5_6_6_3" &&
               next=="Story" && (fromNative || matches) && NativeRouteJump.CurrentFlag("M50045")==1)
            {
                planned.Fight=handle;
                meiPromise=planned;
            }
            if(!matches)return;
            if(transfer!=null && transfer.World==PlayerStatManagerData.Instance && level==transfer.Next &&
               name=="Combat" && next=="Story" &&
               (pendingForRoad=="ch4_3_4" && level=="1402_02" && script=="ch4_3_6_1" ||
                pendingForRoad=="ch4_3_6_1" && level=="1402_03" && script=="ch4_3_6_2"))
                ending=transfer;
            // 自然进场不把后两战注册为寻迹来路。只跟随已确认的「后两战皆胜」。
            if(fromNative && ending==null)return;
            naturalFollow=fromNative;
            boundFight=chapter;
            nextLevel=level;
            BindScene(name,handle,level);
        }

        private void BindScene(string name,int handle,string level)
        {
            if(nextLevel==null || level!=nextLevel || handle==0 ||
                name!=(IsTeam?"Battle":"Combat") ||
                (battleScene!=0 && battleScene!=handle)){Clear();return;}
            battleScene=handle;
        }

        private AssistBadge badge;
        private bool useLegacyButton;
        private bool watchingBindings,bindingsDirty;
        private ButtonControl displayedKey,displayedStick;
        private string bindingText;

        // 仅在可切换时监听改键。不要因为每帧有摇杆、指针事件就遍历全套动作。
        private void BindingChanged(object source,InputActionChange change)
        {
            if(change==InputActionChange.ActionEnabled || change==InputActionChange.ActionDisabled ||
               change==InputActionChange.ActionMapEnabled || change==InputActionChange.ActionMapDisabled ||
               change==InputActionChange.BoundControlsChanged)bindingsDirty=true;
        }
        private void StopWatchingBindings()
        {
            if(!watchingBindings)return;
            InputSystem.onActionChange-=BindingChanged;
            watchingBindings=false;
            displayedKey=displayedStick=null;
            bindingText=null;
        }
        private void RefreshBinding()
        {
            if(!watchingBindings)
            {
                InputSystem.onActionChange+=BindingChanged;
                watchingBindings=bindingsDirty=true;
            }
            var kb=Keyboard.current;
            var pad=Gamepad.current;
            var key=kb!=null && kb.enabled?kb.f8Key:null;
            var stick=pad!=null && pad.enabled?pad.leftStickButton:null;
            if(!bindingsDirty && key==displayedKey && stick==displayedStick)return;
            displayedKey=key;
            displayedStick=stick;
            bindingsDirty=false;
            bindingText=AssistCaption.Binding(key!=null && !Reserved(key),stick!=null && !Reserved(stick));
        }

        private void RemoveBadge()
        {
            StopWatchingBindings();
            if(badge!=null)badge.Release();
            badge=null;
            useLegacyButton=false;
        }

        private void ClickBadge(AssistBadge source)
        {
            if(badge!=source || !Application.isFocused || PrivateRun() || !PlayerChoiceReady())return;
            ToggleChoice();
        }

        private void RefreshBadge()
        {
            if(nextLevel==null || battleScene==0 || !PlayerChoiceReady())
            {
                StopWatchingBindings();
                if(badge!=null && badge.gameObject.activeSelf)badge.gameObject.SetActive(false);
                return;
            }
            RefreshBinding();
            if(useLegacyButton)return;
            if(badge==null)
            {
                try
                {
                    Component anchor=IsDuel
                        ?(Component)NativeFields.Get<CombatActionButtonPanel>(CombatManager.Instance.UIManager,"_actionPanel")
                        :NativeFields.Get<Button>(FindObjectOfType<ReadyPanel>(),"_startButton");
                    var canvas=anchor?.GetComponentInParent<Canvas>()?.rootCanvas;
                    if(canvas==null || canvas.renderMode==RenderMode.WorldSpace ||
                       canvas.GetComponent<GraphicRaycaster>()?.isActiveAndEnabled!=true)
                    {useLegacyButton=true;return;}
                    var font=MortalStoryMap.NativeMapFont.Resolve();
                    MortalStoryMap.NativeMapFont.Require(font,"减伤·开关",30);
                    MortalStoryMap.NativeMapFont.Require(font,"F8 / L3点击切换",23);
                    badge=AssistBadge.Create(canvas,font,IsTeam,nextLevel==BattleLevel,ClickBadge);
                }
                catch(Exception e)
                {
                    useLegacyButton=true;
                    Debug.LogWarning("战前相助沿用原按钮 "+e.Message);
                    return;
                }
            }
            badge.Show(assisted,bindingText);
        }


        private void OnGUI()
        {
            if(!useLegacyButton || !PlayerChoiceReady())return;
            var label=AssistCaption.Choice(assisted);
            if(GUI.Button(new Rect(16,Screen.height*.22f,176,35),label+"  "+bindingText) &&
               Application.isFocused && !PrivateRun())ToggleChoice();
        }


        private void SetAssist(bool value)
        {
            assisted=value;
            if(badge!=null && badge.gameObject.activeSelf)badge.Show(value,bindingText);
        }

        private void OnBattleSettled(object result)
        {
            if(naturalResult.HasValue && result is GameOverType observed && observed==naturalResult.Value &&
                naturalRoad?.Level=="4001" && roadsClosed && battleScene==0 &&
                naturalScene==SceneManager.GetActiveScene().handle && naturalWorld==PlayerStatManagerData.Instance &&
                roadManager is GameLevelManager manager && manager==GameLevelManager.Instance &&
                manager.gameObject.scene.handle==naturalScene && manager.IsGameOver)
            {
                var handle=naturalScene;
                Clear();
                departedScene=handle;
                pendingStory="ch4_3_4";
                naturalFollow=true;
                return;
            }
            if(!IsTeam)return;
            if(battleScene==0){Clear();return;}
            // 4001 的双方胜负均交还 ch4_3_4，敌方获胜也能接原版单挑。
            // 主角阵亡留在结算面板，只有这一种情况能保留原版重开的资格。
            if(result is GameOverType ended && (ended==GameOverType.FriendWin || ended==GameOverType.EnemyWin))
            {
                if(boundFight==null)WaitForStory("ch4_3_4");
                else if(boundFight.Continues)
                {
                    var continuation=boundFight.Continuation;
                    WaitForStory(boundFight.Return);
                    if(pendingStory!=null)passage=continuation;
                }
                else Clear();
                return;
            }
            int scene=battleScene;
            var fight=boundFight;
            Clear();
            if(result is GameOverType outcome && outcome==GameOverType.PlayerDie)
            {
                defeatedScene=scene;
                defeatedFight=fight;
            }
        }

        private static void EndDuel(CombatManager __instance,bool __0)
        {
            if(instance==null || __instance==null)return;
            instance.ReportDuel(__instance.gameObject.scene.handle,__0);
        }

        // GameOver 返回协程时，原版未必已写入 C00000。只读本次传入的胜负，不读上一场的旗标。
        private void ReportDuel(int handle,bool won)
        {
            if(handle==0 || handle!=battleScene || !IsDuel)return;
            if(boundFight?.FollowsResult(won)==true)
            {
                var continuation=won ? boundFight.Continuation : StoryFight.Passage.Ordinary;
                WaitForStory(boundFight.Return);
                if(pendingStory!=null)passage=continuation;
            }
            else
            {
                var transfer=resolvingEnding && won && nextLevel=="1402_02"?ending:null;
                FinishDuel();
                if(transfer!=null && pendingStory=="ch4_3_6_1")
                {
                    transfer.Next="1402_03";
                    ending=transfer;
                }
            }
        }

        // 剧情可在回合中直接调用 LoadNextScene，跳过 GameOver。正常结算已清除绑定，不能二次交接。
        private static void ResumeScriptedDuel(CombatManager __instance)
        {
            var owner=instance;
            if(owner==null || !owner.IsDuel || owner.boundFight==null || __instance==null ||
                owner.battleScene==0 || __instance.gameObject.scene.handle!=owner.battleScene ||
                SceneManager.GetActiveScene().handle!=owner.battleScene)return;
            var world=PlayerStatManagerData.Instance;
            if(world==null){owner.Clear();return;}
            owner.ResumeBoundDuel(owner.battleScene,world.CurrentSceneKey,world.CurrentStoryScript,world.CurrentNextScene);
        }

        private void ResumeBoundDuel(int handle,string key,string script,string next)
        {
            if(handle==0 || handle!=battleScene || !IsDuel || boundFight==null)return;
            if(!boundFight.Matches("Combat",key,script,next)){Clear();return;}
            // 原版战中事件能越过胜负面板直接切场。只等本战登记的后话，
            // 已由 ReportDuel 处理的胜负不会再借此续战。
            if(boundFight.FollowsScript){WaitForStory(boundFight.Return);return;}
            FinishDuel();
        }

        private void FinishDuel()
        {
            if(nextLevel=="1402_02")WaitForStory("ch4_3_6_1");
            else if(boundFight?.Continues==true)WaitForStory(boundFight.Return);
            else Clear();
        }

        private static int ApplyDamage(string level,int damage)
        {
            var scaled=ReducedDamage(damage);
            return scaled;
        }

        private bool CanChoose()
        {
            if(naturalFollow || battleScene==0 || !enabledForVersion() || SceneManager.GetActiveScene().handle!=battleScene)return false;
            if(IsDuel)
            {
                var duel=CombatManager.Instance;
                if(duel==null || duel.UIManager==null || duelMoveSubmitted || duel.CurrentRounds>1 ||
                    !(duel.EnemyAction?.Character is CombatEnemyController))return false;
                var panel=NativeFields.Get<CombatActionButtonPanel>(duel.UIManager,"_actionPanel");
                return panel!=null && panel.gameObject.activeInHierarchy &&
                    NativeFields.Get<CanvasGroup>(panel,"_canvasGroup")?.interactable==true;
            }
            var ready=FindObjectOfType<ReadyPanel>();
            var start=ready==null?null:NativeFields.Get<Button>(ready,"_startButton");
            return start!=null && start.gameObject.scene.handle==battleScene &&
                start.isActiveAndEnabled && start.IsInteractable() &&
                start.GetComponentsInParent<CanvasGroup>().All(group=>!group.enabled || group.alpha>=.98f);
        }

        private static void MarkFirstDuelMove(CombatActionButton __instance)
        {
            var current=instance;
            if(current!=null && (current.IsDuel || current.naturalRoad!=null) && __instance.IsActive)
            {
                if(current.CanChoose())current.duelMoveSubmitted=true;
                if(current.meiPromise?.Fight==__instance.gameObject.scene.handle)current.meiPromise=null;
                current.commandFrame=Time.frameCount;
            }
        }

        private static bool Applies(string level)=>instance!=null && instance.assisted &&
            instance.nextLevel==level && instance.enabledForVersion() &&
            instance.battleScene==SceneManager.GetActiveScene().handle;

        private static bool AppliesToTeam()=>instance!=null && instance.IsTeam && Applies(instance.nextLevel) &&
            PlayerStatManagerData.Instance?.CurrentSceneKey==instance.nextLevel;

        // 整数向下折算，最少保留 1 点普通伤害，不改治疗或非正伤害。
        private static int ReducedDamage(int damage)=>damage<2?damage:Math.Max(1,(int)(damage*7L/10L));

        // 当前版本先算总伤并记录给原版效果，再按段取整，即使闪避也会算总伤。
        // 只接敌方交给主角的已命中伤害，保留原版效果、反击所读的总伤。
        private static bool EligibleDuelHit(CombatEnemyController source,bool hit)
        {
            if(!hit || instance==null || !instance.IsDuel || !Applies(instance.nextLevel) ||
                PlayerStatManagerData.Instance?.CurrentSceneKey!=instance.nextLevel)return false;
            var duel=CombatManager.Instance;
            if(duel==null || source==null || duel.EnemyAction?.Character!=source || duel.PlayerAction==null ||
                NativeFields.Get<CombatActionController>(source,"_targetAction")!=duel.PlayerAction)return false;
            var attacker=duel.EnemyAction;
            return attacker.CurrentActionResult?.IsHit==true && attacker.Stat?.IgnoreDamageAbsorb==false;
        }

        private static void AdjustDuelHit(CombatEnemyController __instance,ref int __0,bool __1)
        {
            if(__0>=-1 || __0==int.MinValue || !EligibleDuelHit(__instance,__1))return;
            __0=-ApplyDamage(instance.nextLevel,-__0);
        }

        private static void AdjustDuelHits(CombatEnemyController __instance,ref int[] __0,bool __1)
        {
            if(EligibleDuelHit(__instance,__1))__0=ScaleDuelHits(__0);
        }

        private static int[] ScaleDuelHits(int[] hits)
        {
            // GetDamageArray 仅生成等额分段。不接管混合、治疗、零值或其他插件生成的异形数组。
            if(hits==null || hits.Length==0 || hits[0]>=-1 || hits[0]==int.MinValue)return hits;
            for(int i=1;i<hits.Length;i++)if(hits[i]!=hits[0])return hits;
            long total=-(long)hits[0]*hits.Length;
            if(total>int.MaxValue)return hits;
            int reduced=ApplyDamage(instance?.nextLevel,(int)total);
            // 总量只折算一次，每段至少保留一点。原数组仍可供其他原版效果读取。
            var result=new int[hits.Length];
            int each=reduced/hits.Length,extra=reduced%hits.Length;
            for(int i=0;i<hits.Length;i++)result[i]=-(each+(i<extra?1:0));
            return result;
        }

        // 原版投射物的三处普通命中将 attacker 传空。只在这些确切调用旁携带发出者。
        // TakeDamage 入口立即取走，提前返回、闪避、反伤、其他嵌套调用都不会沿用。
        [ThreadStatic] private static Flight pendingFlight;

        private static IEnumerable<CodeInstruction> ObserveFlightSource(IEnumerable<CodeInstruction> instructions,
            System.Reflection.MethodBase original)
        {
            var code=instructions.ToList();
            var take=AccessTools.DeclaredMethod(typeof(BattleCharacter),"TakeDamage",
                new[]{typeof(int),typeof(bool),typeof(bool),typeof(BattleCharacter)});
            int found=0;
            for(int i=0;i<code.Count;i++)
            {
                var call=code[i];
                if(call.opcode==OpCodes.Callvirt && Equals(call.operand,take))
                {
                    if(i<2 || code[i-2].opcode!=OpCodes.Ldc_I4_1 || code[i-1].opcode!=OpCodes.Ldnull ||
                        call.labels.Count!=0 || call.blocks.Count!=0)
                        throw new InvalidOperationException("团战投射物命中参数变化");
                    found++;
                    yield return new CodeInstruction(OpCodes.Ldarg_0);
                    yield return CodeInstruction.Call(typeof(BattleAssist),nameof(ForwardFlight));
                }
                else yield return call;
            }
            if(found!=(original.DeclaringType==typeof(KnifeWeapon)?2:1))
                throw new InvalidOperationException("团战投射物命中数量变化");
        }

        private static bool ForwardFlight(BattleCharacter victim,int raw,bool critical,bool canDodge,
            BattleCharacter original,Flight flight)
        {
            if(!canDodge || !ReferenceEquals(original,null) || !AppliesToTeam())
                return victim.TakeDamage(raw,critical,canDodge,original);
            pendingFlight=flight;
            try{return victim.TakeDamage(raw,critical,canDodge,original);}
            finally{pendingFlight=null;}
        }

        private static BattleCharacter DamageSource(BattleCharacter original)
        {
            var flight=pendingFlight;
            pendingFlight=null;
            if(!ReferenceEquals(original,null) || ReferenceEquals(flight,null) || flight==null)return original;
            return flight.Character;
        }

        private static IEnumerable<CodeInstruction> AdjustBattleHealth(IEnumerable<CodeInstruction> instructions,ILGenerator generator)
        {
            var code=instructions.ToList();
            var matches=Enumerable.Range(0,code.Count-3).Where(i=>code[i].opcode==OpCodes.Ldarg_1 &&
                code[i+1].opcode==OpCodes.Ldc_I4_M1 && code[i+2].opcode==OpCodes.Mul &&
                code[i+3].opcode==OpCodes.Stloc_1).ToArray();
            if(matches.Length!=1 || code[matches[0]+3].labels.Count!=0 || code[matches[0]+3].blocks.Count!=0)
                throw new InvalidOperationException("团战普通伤害写入点与已核版本不符");
            // 调整血量和飘字共用的伤害。ReflectDamage 仍读原版参数，包括原来为空的攻击者。
            var source=generator.DeclareLocal(typeof(BattleCharacter));
            code.InsertRange(matches[0]+3,new[]{
                new CodeInstruction(OpCodes.Ldarg_0),
                new CodeInstruction(OpCodes.Ldarg_3),
                new CodeInstruction(OpCodes.Ldloc,source),
                CodeInstruction.Call(typeof(BattleAssist),nameof(AdjustBattleHealthDelta)),
            });
            code.InsertRange(0,new[]{
                new CodeInstruction(OpCodes.Ldarg_S,(byte)4),
                CodeInstruction.Call(typeof(BattleAssist),nameof(DamageSource)),
                new CodeInstruction(OpCodes.Stloc,source),
            });
            return code;
        }

        private static int AdjustBattleHealthDelta(int delta,BattleCharacter victim,bool canDodge,BattleCharacter attacker)
        {
            var level=GameLevelManager.Instance;
            if(!canDodge || delta>=0 || delta==int.MinValue || !AppliesToTeam() || level==null || level.IsGameOver ||
                attacker?.Entity==null || attacker.Entity.CurrentType!=EntityType.Enemy ||
                victim!=NativeFields.Get<BattleCharacter>(level,"_player") ||
                NativeFields.Get<bool>(victim,"_takeMaxDamage"))return delta;
            return -ApplyDamage(instance.nextLevel,-delta);
        }

        // 沿用原版首招和出征的时机。菜单暂停、加载和战后不接收快捷键。
        private int choiceFrame=-1;
        private static bool PrivateRun()=>false;
        private bool PlayerChoiceReady()
        {
            if(retired || suspended || !CanChoose())return false;
            if(IsDuel)return Time.timeScale>0;
            var team=GameLevelManager.Instance;
            return team!=null && !team.IsPause && !team.IsGameOver;
        }
        private void ToggleChoice()
        {
            if(choiceFrame==Time.frameCount)return;
            choiceFrame=Time.frameCount;
            SetAssist(!assisted);
        }
        private static bool Reserved(ButtonControl key)
        {
            // 左摇杆按键也是非战斗页的「标记」。其余启用中的绑定（含改键）优先。
            foreach(var action in InputSystem.ListEnabledActions())
            {
                if(action.id==new Guid("7211e898-6d65-4f6f-82ab-0a2bf214a052") && action.name=="Tag" &&
                   key==Gamepad.current?.leftStickButton)continue;
                foreach(var control in action.controls)if(control==key)return true;
            }
            return false;
        }
        private void LateUpdate()
        {
            RefreshBadge();
            RefreshRoads();
            if(battleScene==0 || nextLevel==null)return;
            if(!Application.isFocused)return;
            var kb=Keyboard.current?.f8Key;
            var pad=Gamepad.current?.leftStickButton;
            ButtonControl key=kb?.wasPressedThisFrame==true?kb:pad;
            if(key==null || !key.wasPressedThisFrame || (key!=kb && key!=pad) || !PlayerChoiceReady() || Reserved(key))return;
            ToggleChoice();
        }
    }
}
