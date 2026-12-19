namespace Xunji.Product
{
    // 年节家会只在指定旬次出现请行选项。原版请行会把 E11000 加一，校内事件却只认一。
    public static class StudyDeparture
    {
        public const int MeetingDay=2021;
        public const string Unknown="未能核清本局的离山记录。";
        public static bool IsMeeting(string id)=>id=="kongtong-study" ||
            id=="route:M2005_01@M2003_01" || id=="route:M2005_01@M2004_01";

        public static string DateIssue(int? today)
        {
            if(!today.HasValue)return "请读二年二月上旬的存档，再向掌门请行。";
            return today==MeetingDay?null:"唯有二年二月上旬的家会，才可请行。";
        }

        public static string Issue(string id,int? today,int? away)
        {
            if(!IsMeeting(id))return null;
            if(!today.HasValue)return "未能核对家会时日。";
            if(today!=MeetingDay)return null;
            if(!away.HasValue)return Unknown;
            return away==0?null:"你已离山。要赴这场家会，请读离山前的档。";
        }
    }
}
