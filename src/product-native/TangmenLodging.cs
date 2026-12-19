namespace Xunji.ProductNative
{
    // 只取开册时的数值。标题、新人物或快照不全时，沿用通用线索。
    public sealed class TangmenLodging
    {
        public const string Ye="Relationship_Girl2_葉雲裳";
        public const string Leave="route:M2007_03@M2007_01";
        private readonly bool turnedAway,july;
        private readonly int date,fort,heard;
        private TangmenLodging(int date,bool redirected,int fort,int heard,bool july)
        {this.date=date;turnedAway=redirected;this.fort=fort;this.heard=heard;this.july=july;}

        // 先在菜单检查饭后的钱，答了住客栈才轮到 Ch_2_4_2_011。没住成就不扣房钱。
        public static bool Redirected(int present,int affinity)=>present==1 && affinity>=30;
        public static TangmenLodging FromWorld(int day,int present,int affinity,int fort,int heard,int gone,string meeting)
        {
            if(day<1011 || day/10%100 is <1 or >12 || day%10 is <1 or >3 ||
               (present!=0 && present!=1))return null;
            bool refused=Redirected(present,affinity);
            // 好感足够只决定客栈这句。七月另看原版相会是否还在等候。
            bool july=refused && day<=2071 && gone==0 && meeting=="S0027_01";
            return new TangmenLodging(day,refused,fort,heard,july);
        }

        internal string StudyHint(bool reveal)
        {
            if(!reveal || fort<1)return null;
            return july?"外堡赎回来了。三师兄说起收徒的事，两句随你答。二年七月上旬，孙婶还要找你。":
                "外堡赎回来了。三师兄只同你谈收徒，今日这场架打不成了。";
        }

        internal string Hint(bool reveal)
        {
            if(date>2082)return null; // 由来路检查显示已过期。
            if(turnedAway)
            {
                if(!reveal)return "这一晚，客栈有钱也住不成。";
                const string stay="云裳还在唐门，交情满三十，问遍客栈也得睡破庙。";
                if(july && heard==1)return stay+"二年七月上旬，孙婶要你到外堡领人。";
                if(july && heard==0 && fort>=1 && date<2071)return stay+"想在七月遇见云裳，离家前先走「留学人数」。";
                return stay;
            }
            if(date==2082)return "客栈那场风波已过。要赶上，须读二年八月上旬或更早的档。";
            return null;
        }
    }
}
