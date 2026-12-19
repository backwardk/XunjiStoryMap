using System;
using System.Linq;
using Fungus;
using Mortal.Core;
using Mortal.Story;
using UnityEngine;
using UnityEngine.SceneManagement;
using Xunji.Product;
namespace Xunji.ExecutionNative
{
    // 只观察当前拥有者与原版已产生的文本/等待；不查询条件、不捕获世界、不推进或取消Lua。
    internal sealed class NativeSourceObserver
    {
        private readonly SourceObservationBuffer observed=new SourceObservationBuffer();
        internal SourceCursor Start=>observed.Start;
        // 校内活动菜单没有对白，选择属于这一轮原版脚本的开头。
        internal SourceCursor Current=>observed.Current??(observed.Start?.Script==StoryMenuPolicy.KongtongMenu ||
            observed.Start?.Script==StoryMenuPolicy.KongtongCaveMenu || observed.Start?.Script==StoryMenuPolicy.JianglingMenu || observed.Start?.Script==StoryMenuPolicy.FourthBrotherMenu || observed.Start?.Script==StoryMenuPolicy.RoomMenu?observed.Start:null);
        internal void Starting(LuaManager manager)
        {
            try
            {
                if(!Owns(manager))return;
                observed.Begin(manager.gameObject.scene.handle,manager.GetInstanceID(),manager.ScriptName);
            }
            catch{observed.Begin(0,0,null);}
        }
        internal void Text(LuaManager manager,string key)
        {try{if(Owns(manager))observed.Text(manager.gameObject.scene.handle,manager.GetInstanceID(),manager.ScriptName,key);}catch{observed.Begin(0,0,null);}}
        internal static bool Owns(LuaManager manager)=>manager!=null && manager.isActiveAndEnabled && manager.gameObject.scene.handle==SceneManager.GetActiveScene().handle &&
            SceneManager.GetActiveScene().name=="Story" && ReferenceEquals(manager,NativeFields.Existing<LuaManager>());
        internal SourceBoundarySnapshot Read()
        {
            try
            {
                if(NativeExecutionPort.StableFree())return new SourceBoundarySnapshot(SourceBoundaryKind.FreeStable);
                var scene=SceneManager.GetActiveScene();
                if(scene.name!="Story")return new SourceBoundarySnapshot(SourceBoundaryKind.Unknown);
                var lua=NativeFields.Existing<LuaManager>();var story=NativeFields.Existing<StoryManager>();var cursor=Current;
                if(!Owns(lua) || !story.isActiveAndEnabled || story.gameObject.scene.handle!=scene.handle || cursor==null ||
                    cursor.SceneHandle!=scene.handle || cursor.LuaOwnerId!=lua.GetInstanceID() || cursor.Script!=lua.ScriptName)
                    return new SourceBoundarySnapshot(SourceBoundaryKind.Unknown);
                if(Convert.ToInt32(NativeFields.Get<object>(NativeFields.Existing<SceneController>(),"_status"))!=4 ||
                    NativeFields.Get<bool>(story,"_skipDialog") || NativeFields.Get<bool>(story,"_autoDialog") ||
                    NativeFields.Get<bool>(story,"_statusOpen") || NativeFields.Get<bool>(story,"_logOpen") || NativeFields.Get<StoryLogPanel>(story,"_storyLogPanel").IsOpen ||
                    Resources.FindObjectsOfTypeAll<DiceMenuDialog>().Any(d=>d.gameObject.activeInHierarchy))
                    return new SourceBoundarySnapshot(SourceBoundaryKind.Busy);
                var menu=MenuDialog.ActiveMenuDialog;
                if(menu!=null && menu.gameObject.activeInHierarchy && menu.DisplayedOptionsCount>0)
                {
                    if(menu.gameObject.scene.handle!=scene.handle)return new SourceBoundarySnapshot(SourceBoundaryKind.Unknown);
                    var buttons=menu.CachedButtons.Where(b=>b!=null && b.gameObject.activeInHierarchy).ToArray();
                    if(buttons.Length!=menu.DisplayedOptionsCount)return new SourceBoundarySnapshot(SourceBoundaryKind.Unknown);
                    var signature=string.Join("|",buttons.Select(b=>{
                        var text=new TextAdapter();text.InitFromGameObject(b.gameObject,true);
                        return b.GetInstanceID()+":"+text.Text;
                    }));
                    return new SourceBoundarySnapshot(SourceBoundaryKind.ChoiceWait,cursor,menu.GetInstanceID(),buttons.Length,signature);
                }
                var dialog=SayDialog.ActiveSayDialog;
                if(dialog==null || !dialog.gameObject.activeInHierarchy || dialog.gameObject.scene.handle!=scene.handle)
                    return new SourceBoundarySnapshot(SourceBoundaryKind.Unknown);
                var writer=dialog.GetComponent<Writer>();
                if(writer==null)return new SourceBoundarySnapshot(SourceBoundaryKind.Unknown);
                return new SourceBoundarySnapshot(SourceBoundarySnapshot.WriterKind(writer.IsWriting,writer.IsWaitingForInput),cursor);
            }
            catch{return new SourceBoundarySnapshot(SourceBoundaryKind.Unknown);}
        }
    }
}
