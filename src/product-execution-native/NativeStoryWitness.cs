using System;
using System.Linq;
using Fungus;
using Mortal.Core;
using Mortal.Story;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using Xunji.Product;
namespace Xunji.ExecutionNative
{
    [Serializable] public sealed class StoryActorWitness
    {public string Character,Portrait,Position,Facing,Color;public bool OnScreen,Dimmed;}
    [Serializable] public sealed class StoryOptionWitness
    {public string Key,Content;public bool Interactable;}
    [Serializable] public sealed class StoryWaitWitness
    {
        public string Script,TextKey,Speaker,Text,TextColor;public string[] Backgrounds,Narrative;public StoryActorWitness[] Actors;
        public bool SaveAllowed,Waiting,Writing,WriterPaused,StoryPaused,MenuOpen,Skip,Auto,EnableSkip,Hotkey,EnableAction;
        public bool PendingNextLine,DialogClicked,WriterInput,ReadColorSetting,SkipUnreadSetting;
        public float TimeScale;
        public StoryOptionWitness[] Options;public int SelectedOption;
        public CheckpointCountWitness[] Checkpoints;
    }
    internal static class NativeStoryWitness
    {
        internal static StoryWaitWitness Capture(SourceBoundarySnapshot boundary)
        {
            if(boundary==null || (boundary.Kind!=SourceBoundaryKind.DialogueWait && boundary.Kind!=SourceBoundaryKind.ChoiceWait) || boundary.Cursor==null)throw new InvalidOperationException("不是可核对的对白/选择等待");
            var lua=NativeFields.Existing<LuaManager>();var story=NativeFields.Existing<StoryManager>();var dialog=SayDialog.ActiveSayDialog;
            if(!NativeSourceObserver.Owns(lua) || dialog==null || dialog.gameObject.scene.handle!=boundary.Cursor.SceneHandle)
                throw new InvalidOperationException("舞台与对白不属于来源");
            var writer=dialog.GetComponent<Writer>();var input=dialog.GetComponent<DialogInput>();
            if(writer==null || input==null)throw new InvalidOperationException("原生输入/写字对象缺失");
            var stage=Stage.ActiveStages.Single(s=>s!=null && s.gameObject.scene.handle==SceneManager.GetActiveScene().handle);
            var panel=NativeFields.Get<CommonPanel>(story,"_menuPanel").GetComponent<MenuPanel>();
            // 原LuaManager字段可为空；必须观察本场实际背景，不能把两个空数组当作舞台恢复。
            var views=Resources.FindObjectsOfTypeAll<StoryViewImage>().Where(v=>v!=null && v.gameObject.scene.handle==boundary.Cursor.SceneHandle).OrderBy(v=>Path(v.transform),StringComparer.Ordinal).ToArray();
            if(!views.Any(v=>{var r=NativeFields.Get<SpriteRenderer>(v,"_spriteRenderer");return r!=null && r.sprite!=null && r.gameObject.activeInHierarchy && r.enabled && r.color.a>0;}))
                throw new InvalidOperationException("本场没有可核对的实际可见背景");
            if(stage.CharactersOnStage.Count!=4)throw new InvalidOperationException("首句舞台不是核定的四名人物");
            // CL-016：读 FungusManager 已缓存的权威回顾（StoryManager.Start 清的就是它），不按全局唯一活跃对象猜拥有者。
            var log=NativeFungusLog.Owner();
            var history=NativeFields.Get<NarrativeData>(log,"history");if(history?.entries==null)throw new InvalidOperationException("原剧情回顾记录未就绪");
            var buttons=boundary.Kind==SourceBoundaryKind.ChoiceWait?MenuDialog.ActiveMenuDialog.CachedButtons.Where(b=>b!=null && b.gameObject.activeInHierarchy).ToArray():Array.Empty<Button>();
            if(boundary.Kind==SourceBoundaryKind.ChoiceWait && buttons.Length!=2)throw new InvalidOperationException("选择舞台不是核定的两项");
            return new StoryWaitWitness{Script=boundary.Cursor.Script,TextKey=boundary.Cursor.TextKey,Speaker=dialog.NameText,Text=dialog.StoryText,
                Checkpoints=NativeCheckpointWitness.Capture(),
                Options=buttons.Select(b=>{var text=new TextAdapter();text.InitFromGameObject(b.gameObject,true);return new StoryOptionWitness{Key=text.Text,Content=string.Join("\n",b.GetComponentsInChildren<Text>(true).Select(t=>t.text)),Interactable=b.interactable};}).ToArray(),
                SelectedOption=Array.FindIndex(buttons,b=>EventSystem.current!=null && b.gameObject==EventSystem.current.currentSelectedGameObject),
                TextColor=JsonUtility.ToJson(dialog.StoryTextObject.color),
                Narrative=history.entries.Select(e=>e.name+"\n"+e.text).ToArray(),
                Backgrounds=views.Select(v=>{
                    var r=NativeFields.Get<SpriteRenderer>(v,"_spriteRenderer");return Path(v.transform)+":"+(r.sprite==null?"<null>":r.sprite.name)+":"+JsonUtility.ToJson(r.color)+":"+r.enabled+":"+r.gameObject.activeInHierarchy;
                }).ToArray(),
                Actors=stage.CharactersOnStage.Select(c=>new StoryActorWitness{Character=c.name,Portrait=c.State.portrait==null?null:c.State.portrait.name,
                    Position=c.State.position==null?null:c.State.position.name,Facing=c.State.facing.ToString(),OnScreen=c.State.onScreen,Dimmed=c.State.dimmed,
                    Color=c.State.portraitImage==null?null:JsonUtility.ToJson(c.State.portraitImage.color)}).OrderBy(c=>c.Character,StringComparer.Ordinal).ToArray(),
                SaveAllowed=NativeFields.Get<Button>(panel,"_saveButton").interactable,
                Waiting=writer.IsWaitingForInput,Writing=writer.IsWriting,WriterPaused=writer.Paused,StoryPaused=story.IsStoryPause,
                MenuOpen=NativeFields.Get<bool>(story,"_menuOpen"),Skip=NativeFields.Get<bool>(story,"_skipDialog"),Auto=NativeFields.Get<bool>(story,"_autoDialog"),
                EnableSkip=NativeFields.Get<bool>(story,"_enableSkip"),Hotkey=story.EnableDialogHotkey,EnableAction=story.EnableAction,
                PendingNextLine=NativeFields.Get<bool>(input,"nextLineInputFlag"),DialogClicked=NativeFields.Get<bool>(input,"dialogClickedFlag"),WriterInput=NativeFields.Get<bool>(writer,"inputFlag"),
                ReadColorSetting=SystemSettings.ReadStoryColor,SkipUnreadSetting=SystemSettings.SkipUnreadStory,TimeScale=Time.timeScale};
        }
        private static string Path(Transform value)
        {var result=value.name;while(value.parent!=null){value=value.parent;result=value.name+"/"+result;}return result;}
    }
}
