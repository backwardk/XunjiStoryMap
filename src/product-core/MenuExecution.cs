namespace Xunji.Product
{
    public enum MenuJourneyStage { Unspecified,Ready,Entering,InStory,ReturnReady,Returning,Returned,RecoveryRequired,Unavailable }
    public sealed class MenuRequestReceipt
    {
        public readonly bool Accepted;public readonly string Message;
        public MenuRequestReceipt(bool accepted,string message=""){Accepted=accepted;Message=message??"";}
    }
    // 展示层只接收能力回执；实际状态捕获与恢复留给独立执行模块。
    public sealed class MenuExecutionState
    {
        public readonly bool Active,CanEnter,CanReturn;
        public readonly string Message;
        public readonly MenuJourneyStage Stage;
        public readonly string EventId;
        public bool StoryDefeatRisk {get;private set;}
        // 只标记标题页缺少本局的常规提示。界面不能改写具体拒绝、过期或恢复消息。
        public bool NeedsCurrentWorld {get;internal set;}

        // 段考三个战点本身都不判死。落败后，原版才按练武场旧事分流。
        public MenuExecutionState ReviewDefeat(string id,string scene,System.Func<string,int> readFlag)
        {
            bool risk=CanEnter && !Active && scene=="Free" && id=="route:M0002@M0001" && readFlag("S8400")==1;
            if(risk==StoryDefeatRisk)return this;
            return new MenuExecutionState(Active,CanEnter,CanReturn,Message,Stage,EventId){StoryDefeatRisk=risk};
        }
        public MenuExecutionState(bool active,bool enter,bool restore,string message,MenuJourneyStage stage=MenuJourneyStage.Unspecified,string eventId=null)
        {Active=active;CanEnter=enter;CanReturn=restore;Message=message;EventId=eventId;
            Stage=stage==MenuJourneyStage.Unspecified?(active?(restore?MenuJourneyStage.ReturnReady:MenuJourneyStage.InStory):MenuJourneyStage.Ready):stage;}
    }
    public interface IMenuExecution
    {
        MenuExecutionState Inspect(string eventId,string scene);
        bool Ready {get;}
        void Execute(string eventId,bool returning);
    }
    // v0.38 产品摘掉返回原路线：死亡返回、回标题询问、出发前备份三组接口移到 artifacts/retired-route-return/product-core/。
    public static class MenuExecutionPolicy
    {
        // 独立节点只凭有限合同开放自己的起点，不让同名父目录自动取得进入能力。
        public static MenuExecutionState IndependentBranch(string id,string scene,MenuExecutionState state,RomanceEntryContext context)
        {
            if(state==null || context==null || context.EventId!=id || scene!="Free" || state.Active ||
                (state.Stage!=MenuJourneyStage.Ready && state.Stage!=MenuJourneyStage.Returned))return state;
            return new MenuExecutionState(false,true,false,"",state.Stage,state.EventId);
        }
        public static MenuExecutionState Journey(string id,string scene,MenuJourneyStage stage,string currentEvent,SourceBoundarySnapshot source=null)
        {
            // v0.38 产品不提供返回：任何阶段都不给 CanReturn。
            if(stage==MenuJourneyStage.RecoveryRequired)return new MenuExecutionState(true,false,false,
                "这趟出了些岔子，先别另走新路。可以用原版读档接着玩。",stage,currentEvent);
            if(stage==MenuJourneyStage.Entering || stage==MenuJourneyStage.Returning)return new MenuExecutionState(true,false,false,
                stage==MenuJourneyStage.Entering?"正在出发，稍等片刻。":"正在回去，等人物和家当核对完再动身。",stage,currentEvent);
            if(stage==MenuJourneyStage.Unavailable)return new MenuExecutionState(false,false,false,"当前路线已经换过，这次体验不再继续。",stage);
            bool active=stage==MenuJourneyStage.InStory || stage==MenuJourneyStage.ReturnReady;
            var state=Inspect(id,scene,active,!active,active,source);
            return new MenuExecutionState(state.Active,state.CanEnter,state.CanReturn,
                stage==MenuJourneyStage.Returned?"已回到出发前，人物和家当也核对好了。可以继续原路线，或再挑一段故事。":state.Message,
                active?MenuJourneyStage.InStory:stage,currentEvent){NeedsCurrentWorld=state.NeedsCurrentWorld && stage==MenuJourneyStage.Ready};
        }
        public static MenuExecutionState Inspect(string eventId,string scene,bool active,bool idle,bool following,SourceBoundarySnapshot source=null)
        {
            if(active)return new MenuExecutionState(true,false,false,"故事已交给原版，照原版一路玩下去就是。");
            if(!idle)return new MenuExecutionState(false,false,false,"这会儿还不能出发，稍等片刻。");
            if(scene=="Story")return new MenuExecutionState(false,false,false,(source??new SourceBoundarySnapshot(SourceBoundaryKind.Unknown)).Explanation);
            if(scene=="Title")return new MenuExecutionState(false,false,false,"沿用本局人物，须先读档进入自由行动。"){NeedsCurrentWorld=true};
            if(scene!="Free")return new MenuExecutionState(false,false,false,"回到自由行动后可进入。");
            if(RouteJumpRegistry.IsRoute(eventId))
                return RouteJumpRegistry.Current.Find(eventId,RouteJumpRegistry.Current.Build)==null?new MenuExecutionState(false,false,false,"这条来路没有登记，不能从这里动身。"):
                    new MenuExecutionState(false,true,false,"本事和家当照旧，只把这条来路上记下的决定补上，再去走这一段。");
            if(MenuEntryRegistry.Current.RoutesFor(eventId).Count>0)return new MenuExecutionState(false,false,false,"请先选一条来路。");
            if(MenuEntryRegistry.Current.Find(eventId,MenuEntryRegistry.Current.Build)==null)return new MenuExecutionState(false,false,false,"无法跳转："+(MenuEntryRegistry.Current.UnavailableReason(eventId)??"这段尚无可用入口。"));
            return new MenuExecutionState(false,true,false,"本事还是你的本事，家当也一文不少。去走这一段，看看这回会如何。");
        }
    }
}
