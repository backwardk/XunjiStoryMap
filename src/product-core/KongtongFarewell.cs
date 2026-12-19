namespace Xunji.Product
{
    // 只在细目明确指向送别者时提示。整章及流程图始终走原版分流。
    public sealed class KongtongFarewell
    {
        public const string Route="route:M2007_02@M2006_03";
        public const string Teacher="jiangling-lan-farewell";
        public const string Mei="mei-kongtong-sendoff";
        public const string NeedTeacher="须先拜夏侯兰为师。";
        public const string Unread="未能看清这段师门旧事。";
        // 校内从原版活动菜单离开，只接本局正在留学的两段主线。地图上的章回重游不查这些。
        public static string CampusIssue(string main,int study,int away,int school)
        {
            if(main!="M2006_03" && main!="M2007_02")return "崆峒这段留学生涯还没到赴江陵的时候。";
            if(study!=2 || away!=1 || school<1 || school>4)return "须在崆峒门下留学。";
            return null;
        }
        private readonly bool apprentice;
        private readonly bool? bamboo;
        private readonly bool uncertain;

        private KongtongFarewell(bool apprentice,bool? bamboo,bool uncertain=false)
        {this.apprentice=apprentice;this.bamboo=bamboo;this.uncertain=uncertain;}

        public static KongtongFarewell FromWorld(int master,int? lover,int? mei,int? lan,int? zhu,int? wei,
                                                   int? school,int? karma)
        {
            // Ch_3_2_2_002_temp 按序命中。小竹与他人并列最高也算。
            if(master==1)return new KongtongFarewell(true,false);
            if(!lover.HasValue)return new KongtongFarewell(false,null);
            if(lover!=6)return new KongtongFarewell(false,false);
            if(!mei.HasValue || !lan.HasValue || !zhu.HasValue || !wei.HasValue)
                return new KongtongFarewell(false,null);
            if(zhu<mei || zhu<lan || zhu<wei)return new KongtongFarewell(false,false);
            // 前一段与郁竹的对答可先改变小竹好感。不能拿入场前的高低锁死玩家的回答。
            if(!school.HasValue || school==4 && (!karma.HasValue || karma<=60))
                return new KongtongFarewell(false,null,true);
            return new KongtongFarewell(false,true);
        }

        public string Issue(string detail)
        {
            if(detail==Teacher)return apprentice?null:NeedTeacher;
            if(detail!=Mei)return null;
            if(apprentice)return "临行前，师父还有话交代。";
            if(uncertain)return null;
            if(!bamboo.HasValue)return Unread;
            return bamboo.Value?"这一回是小竹来送你。":null;
        }
        public string Note(string detail)
        {
            if(detail==Mei && uncertain)return "怎么答小竹，也关乎谁来送行。";
            return Issue(detail);
        }
    }

    public sealed partial class BeaconBrowserModel
    {
        public string FarewellDetail
        {
            get
            {
                if(SelectedRoute?.Id!=KongtongFarewell.Route)return null;
                var detail=RouteDestination;
                if(detail?.Id==KongtongFarewell.Teacher && detail.Script=="ch3_2_2")return detail.Id;
                if(detail?.Id==KongtongFarewell.Mei && detail.Script=="ch3_2_2_1")return detail.Id;
                return null;
            }
        }
        public string FarewellIssue(KongtongFarewell world)
        {
            var id=FarewellDetail;
            return id==null?null:world==null?KongtongFarewell.Unread:world.Issue(id);
        }
    }
}
