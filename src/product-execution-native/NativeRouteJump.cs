using System;
using System.Linq;
using Xunji.Execution;
using Xunji.Product;
namespace Xunji.ExecutionNative
{
    // 主线进入方案 → 执行目标：脚本和要补的旗标都只取登记的，不接受调用方另加。
    public static class NativeRouteJump
    {
        internal static int CurrentFlag(string name)=>Mortal.Core.MissionManagerData.Instance.GetFlag(name).State;
        internal static string CurrentSideMission(string group)
        {
            return SideGroup(group)?.CurrentKey;
        }
        private static Mortal.Core.MissionData SideGroup(string group)
        {
            var missions=NativeFields.Existing<Mortal.Core.MissionManagerData>();
            return NativeFields.Get<Mortal.Core.SubMissionsData>(missions,"_subMissions").List.SingleOrDefault(m=>m!=null && m.Name==group);
        }
        internal static string ActivityIssue(string id,string build)
        {
            var route=RouteJumpRegistry.Current.Find(id,build);
            if(route==null)return "册中没有这条来路。";
            if(id==KongtongFarewell.Route)
            {
                // 动身前与撤销旧回调前均重读。校内不能借来路给自己补留学资格。
                var main=NativeFields.Get<Mortal.Core.MissionData>(NativeFields.Existing<Mortal.Core.MissionManagerData>(),"_main");
                var issue=KongtongFarewell.CampusIssue(main?.CurrentKey,CurrentFlag("M20008"),CurrentFlag("E11000"),CurrentFlag("M20011"));
                if(issue!=null)return issue;
            }
            if(id==StoryMenuPolicy.JianglingAssault)
            {
                var main=NativeFields.Get<Mortal.Core.MissionData>(NativeFields.Existing<Mortal.Core.MissionManagerData>(),"_main");
                if(main?.CurrentKey!=route.Mission || CurrentFlag("M20008")!=2)
                    return "江陵的守城差事尚未到这一步。";
            }
            var reason=route.ActivityUnavailableReason(CurrentFlag,CurrentAffinity,CurrentSideMission,DeadlineOpen,CurrentDate,OriginalStepOpen);
            return AppointmentReason(id,reason);
        }
        internal static string AppointmentReason(string id,string reason)
        {
            bool home=id==StoryMenuPolicy.ZhuHomecomingRoute;
            if(reason==null || (!home && id!=StoryMenuPolicy.ZhuChestRoute))return reason;
            var player=NativeFields.Existing<Mortal.Core.PlayerStatManagerData>();
            var missions=NativeFields.Existing<Mortal.Core.MissionManagerData>();
            if(player==null || missions==null)return reason;
            var step=CurrentSideMission(home?"S2901":"S2902");
            var name=home?"S2900_03":"S2902_01";
            var flags=missions.FlagsCollection?.Where(c=>c!=null && c.List!=null).SelectMany(c=>c.List)
                .Where(f=>f!=null && f.name==name).Distinct().Take(2).ToArray();
            var times=NativeFields.Get<Mortal.Core.GameTimeDataCollection>(player,"_timeCollection");
            var rows=times?.List?.Where(t=>t!=null && t.name==(home?"S2901_01":"S2902_01")).Take(2).ToArray();
            var time=rows?.Length==1?rows[0].GameTime:null;
            int? due=ReferenceEquals(time,null)?(int?)null:time.Year*1000+time.Month*10+(int)time.Stage;
            return KongtongVisit.Appointment(id,step,flags?.Length==1?flags[0].State:(int?)null,CurrentDate(),due,
                player.CurrentActionCount,home?null:CurrentAffinity("Relationship_Girl7_郁竹"))??reason;
        }
        // 换旬时原版先派支线。只核对上一旬的最后一次行动，不替玩家选活动。
        internal static bool DueNextTurn(string id)
        {
            if(id!=StoryMenuPolicy.MeiOutingRoute && id!=StoryMenuPolicy.ZhuCraftRoute && id!=StoryMenuPolicy.ZhuHomecomingRoute)return false;
            var player=NativeFields.Existing<Mortal.Core.PlayerStatManagerData>();
            var missions=NativeFields.Existing<Mortal.Core.MissionManagerData>();
            if(player==null || missions==null || player.CurrentActionCount!=1 ||
                NativeFields.Get<string>(player,"_currentStoryScript")!=StoryMenuPolicy.KongtongMenu ||
                NativeFields.Get<Mortal.Core.MissionData>(missions,"_main")?.CurrentKey!="M2007_02")return false;
            var step=id.Substring(6);
            if(CurrentSideMission(step.Substring(0,5))!=step || OriginalStepOpen(step)!=false)return false;
            var day=CurrentDate();
            if(id==StoryMenuPolicy.MeiOutingRoute)
                return day==2071 && CurrentFlag("M20011")==1 && CurrentFlag("G10004")==1 &&
                       CurrentFlag("M20066")==0 && CurrentAffinity("Relationship_Girl5_虞小梅")>=30;
            if(id==StoryMenuPolicy.ZhuCraftRoute)
                return day==2073 && CurrentFlag("E21007") is 2 or 3;
            if(CurrentFlag("S2900_03")!=1 || CurrentFlag("S2901_01")!=0 || !day.HasValue)return false;
            var times=NativeFields.Get<Mortal.Core.GameTimeDataCollection>(player,"_timeCollection");
            var due=times?.List?.SingleOrDefault(t=>t!=null && t.name=="S2901_01")?.GameTime;
            if(ReferenceEquals(due,null))return false;
            var next=day.Value%10!=3?day.Value+1:day.Value%1000==123?day.Value+888:day.Value+8;
            return due.Year*1000+due.Month*10+(int)due.Stage==next;
        }
        internal static bool? OriginalStepOpen(string mission)
        {
            // 这里登记的原版 Check 只读取本局条件。
            string groupName;
            switch(mission)
            {
                case "S0207_01":groupName="S0207";break;
                case "S2310_01":groupName="S2310";break;
                // 原版从 S2913 起，末尾另清 S2912。此处只问眼下能否动身。
                case "S2913_01":groupName="S2913";break;
                case "S0601_01":groupName="S0601";break;
                case "S0602_01":groupName="S0602";break;
                case "S2901_01":groupName="S2901";break;
                case "S2902_01":groupName="S2902";break;
                default:return null;
            }
            var group=SideGroup(groupName);
            var player=NativeFields.Existing<Mortal.Core.PlayerStatManagerData>();
            if(group==null || player==null)return null;
            if(group.CurrentKey!=mission)return false;
            var step=group.GetByKey(mission);
            return step!=null && step.StartScript==mission?(bool?)step.Check(player):null;
        }
        internal static string StudyIssue(string id)
        {
            if(!StudyDeparture.IsMeeting(id))return null;
            int? today=CurrentDate();
            if(today!=StudyDeparture.MeetingDay)return StudyDeparture.Issue(id,today,null);
            var missions=NativeFields.Existing<Mortal.Core.MissionManagerData>();
            var flags=missions?.FlagsCollection?.Where(c=>c!=null && c.List!=null).SelectMany(c=>c.List)
                .Where(f=>f!=null && f.name=="E11000").Distinct().Take(2).ToArray();
            return StudyDeparture.Issue(id,today,flags?.Length==1?flags[0].State:(int?)null);
        }
        internal static int? CurrentDate()
        {
            var date=NativeFields.Existing<Mortal.Core.PlayerStatManagerData>()?.GameTime;
            return ReferenceEquals(date,null)?(int?)null:date.Year*1000+date.Month*10+(int)date.Stage;
        }
        internal static bool? DeadlineOpen(string key)
        {
            var player=NativeFields.Existing<Mortal.Core.PlayerStatManagerData>();
            var times=NativeFields.Get<Mortal.Core.GameTimeDataCollection>(player,"_timeCollection");
            var end=times.Get(key)?.GameTime;
            if(ReferenceEquals(end,null) || ReferenceEquals(player.GameTime,null))return null;
            return player.GameTime<=end;
        }
        internal static int? CurrentAffinity(string asset)
        {
            var people=NativeFields.Existing<Mortal.Core.PlayerStatManagerData>().Relationships.List;
            var person=people.SingleOrDefault(row=>row!=null && row.name==asset);
            return person?.Value;
        }
        public static EntryTarget Target(string id,string build)=>Target(id,build,true);
        public static EntryTarget Target(string id,string build,bool useWorld)
        {
            var entry=RouteJumpRegistry.Current.Find(id,build)??throw new InvalidOperationException("没有登记这个主线进入方案");
            var flags=useWorld?entry.FlagsFor(CurrentFlag):entry.Flags;
            return new EntryTarget(entry.Id,entry.Script,build,flags.Select(f=>new FlagPreset(f.Name,f.State)));
        }
    }
}
