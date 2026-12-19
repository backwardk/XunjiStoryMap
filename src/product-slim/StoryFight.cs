namespace Xunji.StoryMap
{
    // 战点名在两种原版场景之间会重名。保留完整的切场身份，不保存玩家的相助选择。
    internal sealed partial class StoryFight
    {
        internal const string Opening="ch8_1_2";
        private const string FirstReturn="ch8_2_1_1";
        private const string SecondReturn="ch8_2_6_2_5_1";
        private const string FieldReturn="ch8_2_6_3_2";
        private const string GuardReturn="ch8_2_6_3_3_1";
        private const string Healing="S0209_01";
        private const string Council="ch7_3_1";
        private const string AfterYe="ch7_3_2_2_1";
        private const string Mountain="S0017_01", AfterMountain="S0017_01_01";
        private const string Inn="S0018_02", AfterInnDuel="S0018_02_02", AfterInnBattle="S0018_03";
        private const string BeforeLastBattle="S0018_04";
        private const string Exam="ch1_2_1", Summons="ch1_1_1", Awaken="ch0_1_1";
        private const string Temple="ch2_4_6_1", AfterTemple="ch2_4_6_1_1";
        private const string AfterGhost="ch2_4_6_2_2_1", AfterSiege="ch2_4_6_2_4_1";
        private const string AfterBrother="ch2_4_6_2_4_2", AfterBoar="ch2_4_7_1_1", AfterBandit="ch2_4_7_1_2";
        private const string AfterWhale="ch2_4_7_2_1";
        private const string Linan="S2901_01", AfterYu="S2901_03_01_01_01";
        private const string AfterDice="S2901_03_01_01_02", AfterStreet="S2901_03_01_03_01";
        private const string AfterChallenge="S2901_03_01_08_01", AfterRematch="S2901_03_01_08_02";

        // 同一段后话在去程可连着出现两次。另记原版已经走到哪一段，不携带减伤。
        internal enum Passage { Ordinary, SecondLeg, InTown, Rematch, Diversion }
        internal readonly Passage Continuation;
        internal readonly Journey Path;

        internal readonly string Scene,Level,Return;
        internal bool Continues=>Return==FirstReturn || Return==SecondReturn ||
            Return==FieldReturn || Return==GuardReturn ||
            (Scene=="Battle" && (Return==AfterInnBattle || Return==AfterSiege || follow==Follow.BattleResult));

        // 行气和议事须确有原版胜负。普通切场不能代替胜负回执。
        [System.Flags]
        private enum Follow { None=0, Victory=1, Loss=2, Script=4, BattleResult=8, Either=Victory|Loss, VictoryOrScript=Victory|Script }
        private readonly Follow follow;
        internal bool FollowsResult(bool won)=>(follow & (won?Follow.Victory:Follow.Loss))!=0;
        internal bool FollowsScript=>(follow & Follow.Script)!=0;

        private StoryFight(string scene,string level,string script,Follow follow=Follow.None,
                           Passage continuation=Passage.Ordinary,Journey path=null)
        {
            Scene=scene;
            Level=level;
            Return=script;
            this.follow=follow;
            Continuation=continuation;
            Path=path;
        }

        internal static bool IsAllianceRoute(string route)=>route=="route:M7002_01@M6003_04" ||
            route=="route:M7002_01@M6002_02";

        // 同一份登记用于开册交接和原版切场核对。这里只存不变的剧情身份，
        // 不保留本场勾选、角色数值或原版输赢。多段连战另按实际回程判断。
        private static (string opening,StoryFight fight,string[] routes) Single(
            string opening,string scene,string level,string after,params string[] routes)=>
            (opening,new StoryFight(scene,level,after),routes);
        private static readonly (string opening,StoryFight fight,string[] routes)[] Singles=
        {
            Single("ch2_4_1","Combat","1205_01","ch2_4_1_1","route:M2007_01@M2005_01","route:M2007_01@M2006_01"),
            Single("ch4_1_1","Battle","3300","ch4_1_3","route:M2008_02@M2007_05","route:M2008_02@M2008_01","route:M2008_02@M2010_04"),
            Single("ch5_2_1","Combat","1501_01","ch5_2_4","route:M4002_01@M4001_01"),
            Single("ch7_1_3_1","Combat","1701_01","ch7_1_3_2","route:M6001_01@M5001_05"),
            // 拷问与上街可由战中事件直接切场，沿用原版 LoadNextScene。
            Single("ch2_6_1","Combat","1328_01","ch2_6_2_1_1","route:M2010_03@M2010_02"),
            Single("S0202_02","Combat","S0202_02_01","S0202_02_01_01","route:S0202_02"),
            Single("S0204_01","Combat","S0204_01_03","S0204_01_03_01","route:S0204_01"),
            Single("S2300_01","Combat","S2300_01","S2300_02_01","route:S2300_01"),
            Single("ch7_5_5_3","Combat","1707_01","ch7_5_5_3_4_1","route:M6004_02_01"),
            // 1702_01 也能从议事选项触发，那里回到另一段剧情，不得串用。
            Single("ch7_5_5_1","Battle","1702_01","ch7_5_5_1_3","route:M6003_03@M6003_02"),
            Single("S0210_01","Battle","S0210_01","S0210_01_01","route:S0210_01")
        };

        // from 是本次进入或上场回来时实际读到的剧情。中途的台词、选择与掷骰全由原版处理。
        private static readonly (string from,StoryFight fight)[] Steps=
        {
            (Healing,new StoryFight("Combat","S0209_01_01","S0209_01_02",Follow.Victory)),
            ("S0209_01_02",new StoryFight("Combat","S0209_01_02","S0209_01_03",Follow.Victory)),
            ("S0209_01_03",new StoryFight("Combat","S0209_01_03","S0209_01_04",Follow.Victory)),
            ("S0209_01_04",new StoryFight("Combat","S0209_01_04","S0209_01_05")),
            (Council,new StoryFight("Combat","1703_01",AfterYe,Follow.Either)),
            // 可以不和叶云舟切磋。众议相持时，原版仍可另起一战。
            (Council,new StoryFight("Combat","1704_01","ch7_4_3_5_1")),
            (AfterYe,new StoryFight("Combat","1704_01","ch7_4_3_5_1")),

            // 山道第一场可绕过，若曾交手，胜负两路都还要听原版发落。
            (Mountain,new StoryFight("Combat","S0017_01",AfterMountain,Follow.Either)),
            // 客栈同号的单挑、团战并非同场。首场走哪条路由原版人物前情决定。
            (Inn,new StoryFight("Combat","S0018_01",AfterInnDuel,Follow.Victory)),
            (Inn,new StoryFight("Battle","S0018_01",AfterInnBattle)),
            (AfterInnDuel,new StoryFight("Combat","S0018_02",BeforeLastBattle,Follow.VictoryOrScript)),
            (AfterInnBattle,new StoryFight("Combat","S0018_02",BeforeLastBattle,Follow.VictoryOrScript)),
            (BeforeLastBattle,new StoryFight("Battle","S0018_02","S0018_05")),

            // 段考的对手由原版在掷骰后决定。不能接管自由行动中的 T0001 教学。
            (Exam,new StoryFight("Combat","T0002_01","ch1_2_2")),
            (Exam,new StoryFight("Combat","T0002_02","ch1_2_2")),
            (Exam,new StoryFight("Combat","T0002_03","ch1_2_2")),
            // 召唤可直接回图。只有亲历「两年后醒来」的第一阵，才放行第二阵。
            (Summons,new StoryFight("Combat","0001_01",Awaken,Follow.Either|Follow.Script)),
            (Awaken,new StoryFight("Combat","0001_02","ch0_2")),

            // 首战虽败也有原版生还分支。是否中毒、能否脱身一概听凭剧情。
            (Temple,new StoryFight("Combat","1209_01",AfterTemple,Follow.Either)),
            (AfterTemple,new StoryFight("Combat","1210_01",AfterGhost,Follow.Victory)),
            (AfterTemple,new StoryFight("Combat","1210_02",AfterGhost,Follow.Victory)),
            (AfterTemple,new StoryFight("Combat","1212_01","ch2_4_6_2_5_1")),
            (AfterTemple,new StoryFight("Battle","1201_01",AfterSiege)),
            (AfterSiege,new StoryFight("Combat","1211_01",AfterBrother,Follow.VictoryOrScript)),
            (AfterBrother,new StoryFight("Combat","1211_02","ch2_4_6_2_4_3")),
            // 与唐大鲸交手，若已取胜便不会再起一阵。败北时仍可能有人相救。
            (AfterWhale,new StoryFight("Combat","1214_02","ch2_4_7_2_2"))
        };

        private static readonly StoryFight[] MountainBranches={
            new StoryFight("Combat","S0017_02","S0017_03"),
            new StoryFight("Combat","S0017_03","S0017_02_01"),
            new StoryFight("Combat","S0017_04","S0017_02_02")
        };

        internal static string OpeningFor(string route)
        {
            if(IsAllianceRoute(route))return Opening;
            if(route=="route:S0209_01")return Healing;
            if(route=="route:M6001_03" || route=="route:M6001_03@M6001_02")return Council;
            if(route=="route:S0017_01")return Mountain;
            if(route=="route:S0018_02" || route=="route:S0018_02@S0003_00")return Inn;
            if(route=="route:M0002@M0001")return Exam;
            if(route=="route:M0003@M0002")return Summons;
            if(route=="route:M2009_01@M2007_03")return Temple;
            if(route==Product.StoryMenuPolicy.ZhuHomecomingRoute)return Linan;
            if(route=="route:M2007_05@M2007_04")return Tavern;
            if(route=="route:M3001_03@M3001_01")return Search;
            if(route=="route:M3004_02@M3004_01")return Rescue;
            if(route=="route:M5001_05@M5001_04")return Palace;
            if(route!=null && Journey.TryOpening(route,out var opening))return opening;
            foreach(var entry in Singles)
                foreach(var id in entry.routes)
                    if(id==route)return entry.opening;
            return null;
        }

        // 原版决定分流和人物条件。只接受从上次确实返回的剧情可以到达的下一战。
        internal static StoryFight Resolve(string from,string scene,string level,string script,string next,Passage passage)
        {
            if(next!="Story")return null;
            if(passage==Passage.Diversion)
                return from==AfterClash ? PalaceFight(from,scene,level,script,true) : null;
            if(passage!=Passage.Ordinary || from==Linan || from==AfterYu || from==AfterDice ||
               from==AfterStreet || from==AfterChallenge || from==AfterRematch)
                return scene=="Combat" ? LinanFight(from,level,script,passage) : null;
            foreach(var entry in Singles)
                if(entry.opening==from && entry.fight.Matches(scene,level,script,next))return entry.fight;
            foreach(var step in Steps)
                if(step.from==from && step.fight.Matches(scene,level,script,next))return step.fight;
            if(from==Mountain || from==AfterMountain)
                foreach(var branch in MountainBranches)
                    if(branch.Matches(scene,level,script,next))return branch;
            var later=ChapterFight(from,scene,level,script);
            if(later!=null)return later;
            // 报讯途中可不遇鬼卒、山猪或山贼。一次只认眼前这一场和它自己的回程。
            bool messenger=from==AfterTemple || from==AfterGhost;
            if(scene=="Combat" && messenger &&
               (level=="1213_01" && script==AfterBoar || level=="1213_02" && script==AfterBandit))
                return new StoryFight(scene,level,script,Follow.Victory);
            if(scene=="Combat" && (messenger || from==AfterBoar || from==AfterBandit) &&
               level=="1214_01" && script==AfterWhale)
                return new StoryFight(scene,level,script,Follow.Loss|Follow.Script);
            bool first=from==Opening;
            bool beforeSecond=first || from==FirstReturn;
            bool beforeField=beforeSecond || from==SecondReturn;
            if(scene=="Combat")
            {
                if(first && level=="1801_01" && script==FirstReturn ||
                   beforeSecond && level=="1804_01" && script==SecondReturn ||
                   from==FieldReturn && level=="1815_01" && script==GuardReturn)
                    return new StoryFight(scene,level,script);
            }
            if(scene=="Battle")
            {
                if(beforeField && (level=="1801_01" || level=="1801_04") && script==FieldReturn)
                    return new StoryFight(scene,level,script);
                if((from==FieldReturn || from==GuardReturn) &&
                    (level=="1801_02" && script=="ch8_2_6_6_1" || level=="1801_03" && script=="ch8_2_6_7_1"))
                    return new StoryFight(scene,level,script);
            }
            return null;
        }

        private static readonly string[] RoadReturns={
            "travel_result_S2901_02_501_01","travel_result_S2901_02_502_01","travel_result_S2901_02_503_01"
        };

        private static StoryFight LinanFight(string from,string level,string script,Passage passage)
        {
            if(passage==Passage.Rematch)
                return from==AfterChallenge && level=="S2901_03_04" && script==AfterRematch
                    ? new StoryFight("Combat",level,script,Follow.Victory) : null;
            if(passage==Passage.Ordinary && from==Linan || passage==Passage.SecondLeg)
            {
                if(passage==Passage.SecondLeg && System.Array.IndexOf(RoadReturns,from)<0)return null;
                int index=System.Array.IndexOf(RoadReturns,script);
                if(index<0 || level!="S2901_02_0"+(index+1))return null;
                return new StoryFight("Combat",level,script,Follow.Victory,
                    from==Linan ? Passage.SecondLeg : Passage.InTown);
            }
            bool arrived=passage==Passage.InTown;
            if(arrived && System.Array.IndexOf(RoadReturns,from)<0)return null;
            // 街上有两处分流能接同一战点，各有各的回程。
            if(arrived && level=="S2901_03_02" && script==AfterYu ||
               level=="S2901_03_01" && (arrived && script==AfterStreet || from==AfterYu && script==AfterDice))
                return new StoryFight("Combat",level,script,Follow.Either);
            if((arrived || from==AfterYu || from==AfterStreet || from==AfterDice) &&
               level=="S2901_03_03" && script==AfterChallenge)
                return new StoryFight("Combat",level,script,Follow.Either,Passage.Rematch);
            // 归途也可能遇上去时的对手。只接归程脚本，城内特殊收场和死亡都不续接。
            return level=="S2901_02_03" && script=="travel_result_S2901_05_501_01"
                ? new StoryFight("Combat",level,script) : null;
        }

        internal bool Matches(string scene,string level,string script,string next)=>
            Scene==scene && Level==level && Return==script && next=="Story";
    }
}
