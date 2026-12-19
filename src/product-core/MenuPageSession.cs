using System;
namespace Xunji.Product
{
    // 仅描述已观察到的菜单状态；不打开菜单、不改变暂停或调用游戏业务。
    public sealed class MenuPageContext
    {
        public readonly string Scene;
        public readonly int SceneHandle,OwnerId,MenuId,InputId;
        private readonly string slot;
        private readonly object loadedWorld;
        public readonly bool Compatible,InputReady,LoadingComplete,OwnerReady,MenuStable,SubpanelOpen,TimePaused,StoryPaused,FreeBusy;
        public MenuPageContext(string scene,int sceneHandle,int ownerId,int menuId,int inputId,bool compatible,bool inputReady,
            bool loadingComplete,bool ownerReady,bool menuStable,bool subpanelOpen,bool timePaused,bool storyPaused,bool freeBusy)
            :this(scene,sceneHandle,ownerId,menuId,inputId,compatible,inputReady,loadingComplete,ownerReady,
                  menuStable,subpanelOpen,timePaused,storyPaused,freeBusy,null,null){}
        public MenuPageContext(string scene,int sceneHandle,int ownerId,int menuId,int inputId,bool compatible,bool inputReady,
            bool loadingComplete,bool ownerReady,bool menuStable,bool subpanelOpen,bool timePaused,bool storyPaused,bool freeBusy,
            string slot,object loadedWorld)
        {
            Scene=scene;SceneHandle=sceneHandle;OwnerId=ownerId;MenuId=menuId;InputId=inputId;Compatible=compatible;InputReady=inputReady;
            this.slot=slot;this.loadedWorld=loadedWorld;
            LoadingComplete=loadingComplete;OwnerReady=ownerReady;MenuStable=menuStable;SubpanelOpen=subpanelOpen;TimePaused=timePaused;StoryPaused=storyPaused;FreeBusy=freeBusy;
        }
        public bool CanBrowse=>Compatible && InputReady && LoadingComplete && OwnerReady && !SubpanelOpen && OwnerId!=0 && InputId!=0 &&
            (Scene=="Title" || MenuId!=0 && MenuStable && TimePaused && (Scene=="Story" && StoryPaused || Scene=="Free" && !FreeBusy));
        public EntryMode Mode=>Scene=="Title"?EntryMode.NewRole:EntryMode.CurrentWorld;
        // 原地重读同一槽也会换世界。正常合卷、翻页和原版解除暂停不改变这两项。
        public bool SameWorld(MenuPageContext other)=>other!=null && ReferenceEquals(loadedWorld,other.loadedWorld) &&
            string.Equals(slot,other.slot,StringComparison.Ordinal);
        public bool SameOwner(MenuPageContext other)=>SameWorld(other) && Scene==other.Scene && SceneHandle==other.SceneHandle && OwnerId==other.OwnerId && MenuId==other.MenuId && InputId==other.InputId;
    }
    public sealed class MenuPageSession
    {
        public sealed class Ticket
        {
            internal readonly MenuPageSession Owner;
            internal readonly MenuPageContext Context;
            internal Ticket(MenuPageSession owner,MenuPageContext context){Owner=owner;Context=context;}
        }
        private Ticket current;
        public bool Busy=>current!=null;
        public bool Open {get;private set;}
        public bool Closed {get;private set;}
        public Ticket Begin(MenuPageContext context)
        {if(Closed || Busy || context==null || !context.CanBrowse)return null;return current=new Ticket(this,context);}
        public bool IsCurrent(Ticket ticket)=>ticket!=null && ReferenceEquals(ticket.Owner,this) && ReferenceEquals(ticket,current) && !Closed;
        public bool Commit(Ticket ticket,MenuPageContext context)
        {if(!IsCurrent(ticket) || Open || context==null || !context.CanBrowse || !ticket.Context.SameOwner(context))return false;Open=true;return true;}
        public bool Valid(MenuPageContext context)=>Busy && context!=null && context.CanBrowse && current.Context.SameOwner(context);
        public bool End(Ticket ticket)
        {if(!IsCurrent(ticket))return false;current=null;Open=false;return true;}
        public void Dispose(){Closed=true;current=null;Open=false;}
    }
}
