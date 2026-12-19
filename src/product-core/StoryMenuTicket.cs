using System;
namespace Xunji.Product
{
    public interface IMenuHandoffExecution
    {
        void ArmHandoff(string selected,bool returning);
        void DisarmHandoff();
        string HandoffIssue {get;}
    }
    public interface ICampusAppointment {bool DueNextTurn(string route);}
    public interface IMenuFlowReadiness {bool FeedbackReady {get;}}
    public enum FiniteStorySource { None,FirstLine,PendingChoice,KongtongActivity,FourthBrotherShop,TangmenRoom,JianglingActivity }
    public static class StoryMenuPolicy
    {
        public const string Expired="原来的话头已经变了，这次没有动身。原剧情没有被改动，照常往下走就是。";
        public const string KongtongMenu="section_01_free_start_02";
        public const string KongtongCaveMenu="section_01_free_04";
        public const string JianglingMenu="ch3_6_1_break_start_01";
        public const string JianglingAssault="route:M2008_01@M2007_02";
        public const string ScarecrowRoute="route:S0014_01";
        public const string ZhuHomecomingRoute="route:S2901_01";
        public const string ZhuChestRoute="route:S2902_01";
        public const string MeiOutingRoute="route:S2310_01";
        public const string ZhuCraftRoute="route:S2913_01";
        public const string FourthBrotherMenu="talk_brother4";
        public const string RoomMenu="room_001";
        public const string ReunionRoute="route:S0207_01";
        public const string PinballRoute="route:S0032_01";
        public static bool IsActivity(FiniteStorySource kind)=>kind==FiniteStorySource.KongtongActivity || kind==FiniteStorySource.FourthBrotherShop ||
            kind==FiniteStorySource.TangmenRoom || kind==FiniteStorySource.JianglingActivity;
        public static FiniteStorySource Eligible(string selected,SourceTraceSnapshot trace,SourceBoundarySnapshot source)
        {
            if(source?.Kind==SourceBoundaryKind.ChoiceWait && source.Cursor?.Script==KongtongMenu &&
                (selected==ScarecrowRoute || selected==ZhuHomecomingRoute || selected==ZhuChestRoute ||
                 selected==MeiOutingRoute || selected==ZhuCraftRoute || selected==KongtongFarewell.Route))
                return FiniteStorySource.KongtongActivity;
            if(selected==ZhuChestRoute && source?.Kind==SourceBoundaryKind.ChoiceWait && source.Cursor?.Script==KongtongCaveMenu)
                return FiniteStorySource.KongtongActivity;
            if(selected==JianglingAssault && source?.Kind==SourceBoundaryKind.ChoiceWait && source.Cursor?.Script==JianglingMenu)
                return FiniteStorySource.JianglingActivity;
            if(selected==ReunionRoute && source?.Kind==SourceBoundaryKind.ChoiceWait && source.Cursor?.Script==RoomMenu)
                return FiniteStorySource.TangmenRoom;
            if(selected==PinballRoute && source?.Kind==SourceBoundaryKind.ChoiceWait && source.Cursor?.Script==FourthBrotherMenu)
                return FiniteStorySource.FourthBrotherShop;
            if(selected!="nangong-birthday")return FiniteStorySource.None;
            if(FirstLineContract.Matches(trace,source))return FiniteStorySource.FirstLine;
            return PendingChoiceContract.Matches(trace,source)?FiniteStorySource.PendingChoice:FiniteStorySource.None;
        }
        public static MenuExecutionState Ready(string selected,FiniteStorySource source,bool returned=false)
            =>new MenuExecutionState(false,source!=FiniteStorySource.None,false,
                returned?"已经回到原来的话头，人物和家当也核对好了。合上册页，继续原剧情便是。":
                source==FiniteStorySource.JianglingActivity?"离开江陵街头，前往总攻击。":
                source==FiniteStorySource.TangmenRoom?"在弟子房见云裳。":
                source==FiniteStorySource.FourthBrotherShop?"去试试四师兄的弹珠台。":
                source==FiniteStorySource.KongtongActivity?CampusDestination(selected):
                source==FiniteStorySource.FirstLine?"沿用当前人物与江湖状况，进入家会。":
                source==FiniteStorySource.PendingChoice?"这道选择还没回答；动身后沿家会剧情继续。":"眼下只能翻看，不能从这里动身。",
                returned?MenuJourneyStage.Returned:MenuJourneyStage.Ready,returned?"nangong-birthday":null);
        private static string CampusDestination(string selected)
        {
            switch(selected)
            {
                case ScarecrowRoute:return "去看夺魄门的稻草人。";
                case ZhuHomecomingRoute:return "陪小竹回临安。";
                case ZhuChestRoute:return "回客房见小竹。";
                case MeiOutingRoute:return "随阿鹤侠下山。";
                case ZhuCraftRoute:return "往大铁铺找小竹。";
                case KongtongFarewell.Route:return "辞别同门，往江陵去。";
                default:throw new ArgumentOutOfRangeException(nameof(selected));
            }
        }
    }
    // 确认页与实际提交之间的来源身份票据，不保存世界，不推进或回答原版。
    public sealed class StoryMenuTicket
    {
        private readonly SourceBoundarySnapshot expected;
        public readonly FiniteStorySource Kind;
        public readonly string Selected;
        public bool Closed {get;private set;}
        public StoryMenuTicket(string selected,SourceTraceSnapshot trace,SourceBoundarySnapshot source)
        {Selected=selected;Kind=StoryMenuPolicy.Eligible(selected,trace,source);if(Kind==FiniteStorySource.None)throw new InvalidOperationException("原等待尚未核定");expected=source;}
        public bool Matches(SourceBoundarySnapshot current)
        {if(Closed)return false;if(expected.SameWaitingPoint(current))return true;Closed=true;return false;}
        public void Consume(SourceBoundarySnapshot current)
        {if(!Matches(current))throw new InvalidOperationException("原来的话头或选择已经变了，这次先不动身。");Closed=true;}
        public void Cancel(){Closed=true;}
    }
}
