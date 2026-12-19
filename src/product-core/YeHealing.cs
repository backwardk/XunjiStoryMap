namespace Xunji.Product
{
    // 只有点名要看「尝试救治」才问行气资格。病危开场和告别两种走法都能到。
    public static class YeHealing
    {
        public const string Route="route:S0209_01";
        public const string Unread="未能核清云裳的前情。";
        public const string NeedsSave="须读入《九转残篇》练到十层、未与小师妹结缘的存档。";

        public static string Issue(int? vow,int? count,int? level)
        {
            if(vow==1)return "已与小师妹结缘。想看求药，可从「病危」动身。";
            if(vow!=0 || !count.HasValue || count<0 || !level.HasValue || level<0 || level>10)return Unread;
            // 原版只把持有的秘笈写进交接世界。不能沿用上一份档留在物件上的等级。
            if(count==0)return "尚未得到《九转残篇》。";
            if(level<10)return "《九转残篇》还差"+(10-level.Value)+"层。";
            return null;
        }
    }

    public sealed partial class BeaconBrowserModel
    {
        public bool SeekingYeAid
        {
            get
            {
                if(SelectedRoute?.Id!=YeHealing.Route)return false;
                var d=RouteDestination;
                return d?.Id=="ye-rescue-limit" && d.Script=="S0209_01_06" && d.LeadInRoute==YeHealing.Route;
            }
        }
    }
}
