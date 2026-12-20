using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Fungus;
using HarmonyLib;
using Mortal.Core;
using Mortal.Story;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Xunji.Execution;
using Xunji.ExecutionNative;
using Xunji.Product;
using Xunji.ProductHost;

namespace Xunji.StoryMap
{
    internal sealed class NewCharacterJourney:INewCharacterEntry,ITitleSaveLibrary
    {
        private enum Step { Idle,OpenSlots,ChooseSlot,WaitForOpening,Difficulty,Receipt }
        private Step step;
        private readonly NativeExecutionConnection execution;
        private readonly Func<bool> enabled;
        private EntryTarget target;
        private string slot;
        private object openingWorld;
        private long titleGeneration;
        private int titleScene,openingScene,initialFate;
        private float until;
        private float menuSeenAt;
        private bool hard;
        private IReadOnlyDictionary<string,int> values;

        internal NewCharacterJourney(NativeExecutionConnection execution,Func<bool> enabled)
        {this.execution=execution;this.enabled=enabled;}

        // 每次从标题开卷只查一次文件名。跨周目记录本身不能读回人物。
        public bool IsEmpty
        {
            get
            {
                try
                {
                    if(SaveSystem.Instance==null)return false;
                    var path=(string)NativeFields.Method(typeof(SaveSystem),"GetSaveDataFile",typeof(string))
                        .Invoke(SaveSystem.Instance,new object[]{"universe"});
                    if(!Path.IsPathRooted(path) || Path.GetFileName(path)!="Save_universe.dat")return false;
                    return EmptyDirectory(Path.GetDirectoryName(path));
                }
                catch(Exception){return false;}
            }
        }
        internal static bool EmptyDirectory(string path)
        {
            // 目录缺失等于从未建档。权限错误、第三方槽位或未知文件名保留原版选择。
            try
            {
                return !Directory.EnumerateFiles(path,"Save_*.dat").Any(f=>
                    !string.Equals(Path.GetFileName(f),"Save_universe.dat",StringComparison.OrdinalIgnoreCase));
            }
            catch(DirectoryNotFoundException){return true;}
        }
        private static bool Empty(string candidate)
        {
            var method=NativeFields.Method(typeof(SaveSystem),"GetSaveDataFile",typeof(string));
            var file=(string)method.Invoke(SaveSystem.Instance,new object[]{candidate});
            try{File.GetAttributes(file);return false;}
            catch(FileNotFoundException){return true;}
            catch(DirectoryNotFoundException){return true;}
        }
        private static EntryTarget Target(string id)
        {
            if(RouteJumpRegistry.IsRoute(id))return NativeRouteJump.Target(id,ProductBuild.Id,useWorld:false);
            var entry=MenuEntryRegistry.Current.Find(id,ProductBuild.Id);
            return entry==null?null:new EntryTarget(id,entry.Script,ProductBuild.Id);
        }
        public string AvailableSlot(string id,out string reason)
        {
            reason="请回标题再启程。";
            if(step!=Step.Idle || !enabled() || execution.Phase!=ExecutionPhase.Idle ||
                SceneManager.GetActiveScene().name!="Title")return null;
            if(id==null || Target(id)==null)
            {
                reason=MenuEntryRegistry.Current.RoutesFor(id).Count>0?"请先从详情里选一条来路。":"此处尚不能作为新人物的起点。";
                return null;
            }
            var route=RouteJumpRegistry.Current.Find(id,ProductBuild.Id);
            if(!string.IsNullOrEmpty(route?.NewRoleUnavailable)){reason=route.NewRoleUnavailable;return null;}
            var title=SceneManager.GetActiveScene();
            var panel=Resources.FindObjectsOfTypeAll<LoadGamePanel>().FirstOrDefault(p=>p.gameObject.scene==title);
            // 本版存读界面均在 CreateSlot 读取此值，标题面板已无独立的槽数。
            var saves=SaveSystem.Instance;
            int count=panel==null || saves==null?0:saves.ManualSlotCount;
            if(count<=0){reason="原版存档栏还没就绪。";return null;}
            reason="存档已满。";
            return Enumerable.Range(1,count).Select(i=>i.ToString("000")).FirstOrDefault(Empty);
        }
        public void Begin(string id,string selectedSlot,bool hardMode,IReadOnlyDictionary<string,int> settings)
        {
            if(selectedSlot==null || AvailableSlot(id,out _)!=selectedSlot)throw new InvalidOperationException("空档已变，请重新核对。");
            if(settings==null || settings.Any(p=>p.Value<0 || p.Value>9999 || !CharacterDraft.Fields.Any(f=>f.Key==p.Key)))
                throw new InvalidOperationException("人物设定有误。");
            var issue=SettingsIssue(settings,out _);
            if(issue!=null)throw new InvalidOperationException(issue);
            target=Target(id);slot=selectedSlot;hard=hardMode;values=settings.ToDictionary(p=>p.Key,p=>p.Value);
            titleScene=SceneManager.GetActiveScene().handle;titleGeneration=execution.WorldGeneration;SetStep(Step.OpenSlots,12);
        }
        private void SetStep(Step next,float seconds){step=next;until=Time.realtimeSinceStartup+seconds;}
        internal void Cancel()
        {
            step=Step.Idle;target=null;values=null;slot=null;hard=false;openingWorld=null;
            titleScene=openingScene=initialFate=0;titleGeneration=0;until=0;menuSeenAt=-1;
        }
        internal void Tick()
        {
            if(step==Step.Idle)return;
            try
            {
                if(!enabled() || execution.Phase!=ExecutionPhase.Idle || Time.realtimeSinceStartup>until)
                    throw new InvalidOperationException("新人物启程未完成。");
                Advance();
            }
            catch(Exception error)
            {
                Cancel();Debug.LogWarning("XUNJI_NEW_ROLE "+error);
                StoryMapNotice.Show(error.GetBaseException().Message);
            }
        }
        private void Advance()
        {
            var scene=SceneManager.GetActiveScene();
            if(step==Step.OpenSlots || step==Step.ChooseSlot)
            {
                if(scene.name!="Title" || scene.handle!=titleScene || execution.WorldGeneration!=titleGeneration ||
                   !Empty(slot))throw new InvalidOperationException("标题或空档已变。");
                if(NativeInputLease.BlocksNative)return;
                if(step==Step.OpenSlots)
                {
                    var start=UnityEngine.Object.FindObjectsOfType<Button>().FirstOrDefault(b=>b.name=="StartGame" && b.gameObject.scene==scene && b.IsInteractable());
                    if(start==null)return;
                    SetStep(Step.ChooseSlot,12);start.onClick.Invoke();return;
                }
                var panel=UnityEngine.Object.FindObjectsOfType<LoadSlotPanel>().FirstOrDefault(p=>p.gameObject.scene==scene && NativeFields.Get<string>(p,"_slot")==slot);
                if(panel==null || !panel.SlotButton.IsInteractable())return;
                if(panel.HasSaveData || !Empty(slot))throw new InvalidOperationException("该档已有江湖经历。");
                SetStep(Step.WaitForOpening,60);
                var prior=execution.NewCharacterStart;
                panel.OnTitleClick();
                openingWorld=execution.NewCharacterStart;
                if(openingWorld==null || ReferenceEquals(prior,openingWorld) || SaveSystem.Instance.CurrentSlot!=slot)
                    throw new InvalidOperationException("新人物尚未开局。");
                return;
            }
            if(!OwnsOpening())throw new InvalidOperationException("存档已切换。");
            if(step==Step.WaitForOpening)
            {
                if(scene.name!="Story" || LuaManager.Instance?.ScriptName!="ch1_1")return;
                openingScene=scene.handle;menuSeenAt=-1;SetStep(Step.Difficulty,float.PositiveInfinity);return;
            }
            if(scene.handle!=openingScene || LuaManager.Instance?.ScriptName!="ch1_1")throw new InvalidOperationException("新人物开场已改变。");
            if(step==Step.Difficulty)
            {
                var menu=MenuDialog.ActiveMenuDialog;
                if(menu==null || !menu.isActiveAndEnabled || !menu.IsActive() || menu.DisplayedOptionsCount!=2)return;
                var options=menu.CachedButtons.Where(b=>b!=null && b.isActiveAndEnabled && b.IsInteractable()).ToArray();
                if(menuSeenAt<0)menuSeenAt=Time.realtimeSinceStartup;
                // 二周目可能先遇到原版奖励面板。只在两个难度按钮各自唯一时提交。
                var normal=Localized("O_1_1_011");var difficult=Localized("O_1_1_012");
                int selected=DifficultyIndex(options.Select(ButtonText).ToArray(),normal,difficult,hard);
                if(selected<0)
                {
                    if(Time.realtimeSinceStartup-menuSeenAt<10)return;
                    Debug.LogWarning("XUNJI_NEW_ROLE 难度面板："+string.Join(" | ",options.Select(ButtonText)));
                    throw new InvalidOperationException("未读到原版难度选项。");
                }
                initialFate=NativeWorld.Capture().Stats.Single(s=>s.Key=="fate").Value;
                SetStep(Step.Receipt,30);
                var choice=options[selected];
                choice.Select();ExecuteEvents.Execute(choice.gameObject,new BaseEventData(EventSystem.current),ExecuteEvents.submitHandler);
                return;
            }
            if(!Receipt())return;
            var world=NativeWorld.Capture();
            if(world.Stats.Single(s=>s.Key=="fate").Value!=initialFate+(hard?0:3))throw new InvalidOperationException("原版初值尚未就绪。");
            if(RouteJumpRegistry.IsRoute(target.EventId))target=NativeRouteJump.Target(target.EventId,ProductBuild.Id);
            execution.EnterNewCharacter(target,Receipt,ApplySettings);
            Debug.Log("XUNJI_NEW_ROLE 交接 "+slot+" "+target.EventId+" "+target.Script);
            Cancel();
        }
        private static string Localized(string key)=>LocalizationManager.Instance.LocaleResolver.GetStoryText(key);
        internal static int DifficultyIndex(string[] labels,string normal,string difficult,bool chooseHard)
        {
            if(labels==null || labels.Length!=2)return -1;
            normal=Clean(normal);difficult=Clean(difficult);
            bool Match(string label,string key,string caption)=>
                label.Split('+').Contains(key) || (caption.Length>0 && label==caption);
            int easy=-1,hardIndex=-1;
            for(int i=0;i<labels.Length;i++)
            {
                var label=Clean(labels[i]);
                bool a=Match(label,"O_1_1_011",normal),b=Match(label,"O_1_1_012",difficult);
                if(a==b)return -1;
                if(a)easy=i;else hardIndex=i;
            }
            return easy<0 || hardIndex<0?-1:chooseHard?hardIndex:easy;
        }
        private static string Clean(string text)=>Regex.Replace(RomanceEvidence.WithoutSizeTags(text??""),@"<[^>]*>|\s+","");
        private static string ButtonText(Button b)
        {
            var tmp=b.GetComponentsInChildren<TMP_Text>(true).FirstOrDefault(t=>!string.IsNullOrEmpty(t.text));
            return tmp!=null?tmp.text:b.GetComponentsInChildren<Text>(true).FirstOrDefault(t=>!string.IsNullOrEmpty(t.text))?.text;
        }
        private bool OwnsOpening()=>openingWorld!=null && ReferenceEquals(openingWorld,execution.NewCharacterStart) &&
            SaveSystem.Instance.CurrentSlot==slot;
        private bool Receipt()
        {
            var line=SayDialog.ActiveSayDialog;
            if(step!=Step.Receipt || line==null || !line.isActiveAndEnabled)return false;
            string expected=Clean(Localized(hard?"N_1_1_001":"N_1_1_009"));
            return expected.Length>0 && SceneManager.GetActiveScene().handle==openingScene && LuaManager.Instance?.ScriptName=="ch1_1" &&
                OwnsOpening() && MissionManagerData.Instance.GetFlag("Z00001").State==(hard?1:0) &&
                Clean(line.StoryText)==expected;
        }
        private static GameStatType StatType(string key)
        {
            var parse=AccessTools.TypeByName("OBB.Framework.Utils.EnumUtils").GetMethods().Single(m=>
                m.Name=="TryParseByStringValue" && m.IsGenericMethodDefinition && m.GetParameters().Length==2).MakeGenericMethod(typeof(GameStatType));
            var args=new object[]{key,default(GameStatType)};
            if(!(bool)parse.Invoke(null,args))throw new InvalidOperationException("找不到属性 "+key);
            return (GameStatType)args[1];
        }
        private static string RangeIssue(string key,int value,int min,int max)
        {
            return value<min || value>max?
                CharacterDraft.Fields.Single(f=>f.Key==key).Label+"可填 "+Math.Max(0,min)+" 至 "+Math.Min(9999,max)+"。":null;
        }
        public string SettingsIssue(IReadOnlyDictionary<string,int> settings,out string field)
        {
            foreach(var pair in settings)
            {
                var stat=PlayerStatManagerData.Instance.Stats.Get(StatType(pair.Key));
                var issue=RangeIssue(pair.Key,pair.Value,stat.Min,stat.Max);
                if(issue!=null){field=pair.Key;return issue;}
            }
            field=null;return null;
        }
        private void ApplySettings(GameSave world,RuntimeAttachment runtime)
        {
            if(runtime.Slot!=slot)throw new InvalidOperationException("新人物档位不符。");
            foreach(var pair in values)
            {
                var type=StatType(pair.Key);
                var stat=runtime.Stats.Single(s=>s.Type==type);
                var issue=RangeIssue(pair.Key,pair.Value,stat.Min,stat.Max);
                if(issue!=null)throw new InvalidOperationException(issue);
                stat.Value=pair.Value;
                world.Stats.Single(s=>s.Key==pair.Key).Value=pair.Value;
            }
        }
    }
}
