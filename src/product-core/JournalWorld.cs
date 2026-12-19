using System;
using System.Collections.Generic;

namespace Xunji.Product
{
    // 只说明原版活动的条件。实际地点开放、选项、掷骰和结算仍由游戏处理。
    public enum JournalOpportunity
    {
        NotApplicable, Unknown, AlreadyPassed, TooEarly, TooLate, NeedCampus, NeedFreeMap,
        NoActions, MoreVisits, LowAffinity, NotAcquainted, MeiAway, ZhuAway, RestFirst,
        ErrandFirst, GateMet, RequiresForgeOutcome
    }

    public sealed class JournalWorld
    {
        private readonly int date,actions;
        private readonly int? affinity;
        private readonly bool campus,free;
        private readonly Dictionary<string,int> flags=new Dictionary<string,int>(StringComparer.Ordinal);
        public JournalWorld(int date,int actions,int? affinity,bool campus,bool free,
            IEnumerable<KeyValuePair<string,int>> source)
        {
            this.date=date;this.actions=actions;this.affinity=affinity;
            this.campus=campus;this.free=free;
            if(source==null)return;
            foreach(var entry in source)
            {
                if(!Relevant(entry.Key))continue;
                // 重名的不同对象不能当作确定值，其他条件仍独立可用。
                flags[entry.Key]=flags.ContainsKey(entry.Key)?-1:entry.Value;
            }
        }
        public static bool Relevant(string key)=>key is "M20017" or "E21007" or "S2915_01" or "S2900_01"
            or "E12003" or "E12004" or "G10006" or "S2920_01" or "E21005" or "M50027" or "M50028" or "M50030";

        private int Flag(string key)=>flags.TryGetValue(key,out int value)?value:-1;
        // 只补认独占的正向记录。没有立旗可能是同一片段的另一选项，不能推断未经历。
        internal bool Witnessed(string id)=>id switch
        {
            "ye-sword-parry"=>Flag("M50030")==1,
            "ye-valley"=>Flag("M50027")==1,
            "ye-valley-sword"=>Flag("M50028")==1,
            "zhu-forge-challenge"=>Flag("E21005")==1,
            "zhu-work-together"=>Flag("S2920_01")==1,
            _=>false
        };

        internal JournalOpportunity Inspect(JournalItem item)
        {
            if(date<1000 || date%10<1 || date%10>3 || date%1000/10<1 || date%1000/10>12 ||
                actions<0 || free && campus)return JournalOpportunity.Unknown;
            if(item.Location==JournalLocation.TangmenGate)return Gate();
            int visits=Flag("M20017");
            if(visits<0)return JournalOpportunity.Unknown;
            if(item.Detail.Id=="zhu-first-forge")
            {
                if(visits!=0)return JournalOpportunity.AlreadyPassed;
                if(!campus)return JournalOpportunity.NeedCampus;
                return actions==0?JournalOpportunity.NoActions:JournalOpportunity.GateMet;
            }
            int progress=Flag("E21007"),rest=Flag("S2915_01"),errand=Flag("S2900_01");
            if(progress<0 || progress>5)return JournalOpportunity.Unknown;
            if(progress>0)return JournalOpportunity.AlreadyPassed;
            if(date>2062)return JournalOpportunity.TooLate;
            if(!campus)return JournalOpportunity.NeedCampus;
            if(date<2053)return JournalOpportunity.TooEarly;
            if(actions==0)return JournalOpportunity.NoActions;
            if(visits<4)return JournalOpportunity.MoreVisits;
            if(!affinity.HasValue)return JournalOpportunity.Unknown;
            if(affinity.Value<25)return JournalOpportunity.LowAffinity;
            // Section_01_Free_03_001 从前往后命中。铸剑窗口中，第四和第六项可先于第七项触发。
            if(errand<0 || errand>1)return JournalOpportunity.Unknown;
            if(errand==0)
            {
                if(rest<0 || rest>1)return JournalOpportunity.Unknown;
                if(rest==0)return JournalOpportunity.RestFirst;
                if(actions-1>=2)return JournalOpportunity.ErrandFirst;
            }
            return item.Detail.Id=="zhu-forge-challenge"?JournalOpportunity.RequiresForgeOutcome:JournalOpportunity.GateMet;
        }

        private JournalOpportunity Gate()
        {
            int done=Flag("S2920_01");
            if(done==1)return JournalOpportunity.AlreadyPassed;
            if(done!=0)return JournalOpportunity.Unknown;
            if(date<2111)return JournalOpportunity.TooEarly;
            if(date>2121)return JournalOpportunity.TooLate;
            if(!free)return JournalOpportunity.NeedFreeMap;
            if(actions==0)return JournalOpportunity.NoActions;
            int known=Flag("G10006"),mei=Flag("E12003"),zhu=Flag("E12004");
            if(known==0)return JournalOpportunity.NotAcquainted;
            if(mei==0)return JournalOpportunity.MeiAway;
            if(zhu==0)return JournalOpportunity.ZhuAway;
            if(known!=1 || mei!=1 || zhu!=1 || !affinity.HasValue)return JournalOpportunity.Unknown;
            return affinity.Value<50?JournalOpportunity.LowAffinity:JournalOpportunity.GateMet;
        }
    }
}
