using Xunji.Product;

namespace Xunji.ProductNative
{
    // 开册时取一次校内进度。册页不持有原版对象，也不替玩家选行动。
    public sealed class ForgeVisit
    {
        private readonly int visits;
        private readonly string hint,craft;
        private ForgeVisit(int visits,string hint,string craft){this.visits=visits;this.hint=hint;this.craft=craft;}

        public static ForgeVisit FromCampus(int date,int actions,int visits,int affinity,int progress,int rest,int errand)
            =>FromCampus(date,actions,visits,affinity,progress,rest,errand,-1,-1);
        public static ForgeVisit FromCampus(int date,int actions,int visits,int affinity,int progress,int rest,int errand,
            int invited,int focused)
        {
            if(date/1000!=2 || date%10<1 || date%10>3 || date%1000/10<1 || date%1000/10>12 ||
               actions<0 || visits<0 || progress<0 || progress>5 || rest<0 || rest>1 || errand<0 || errand>1)return null;
            string message;
            if(progress>0)message="这段机缘已过。要重看，须读铸剑前的档。";
            else if(date>2062)message="来迟了。最晚须在二年六月中旬去铁拳巷。";
            else if(visits==0)message="先去铁拳巷认个门。常来常往，凑足四回。";
            else if(visits<4)message="铁拳巷记了"+visits+"回，须满四回。遇上旁的事，那趟未必算数。";
            else if(affinity<25)message="与小竹的交情还差些火候。眼下"+affinity+"，须满二十五。";
            else if(date<2053)message="火候未到。二年五月下旬至六月中旬，再走一趟铁拳巷。";
            else if(actions==0)message=date==2062?"这旬已无余暇，须读早些的档。":"这旬已无余暇，下旬再去铁拳巷。";
            // 此处已满足第七项。第四、六项可能抢先，入巷后才查剩余行动。
            else if(errand==0 && rest==0)message="小竹今日歇炉。先去铁拳巷找她，回头再来。";
            else if(errand==0 && actions-1>=2)message="小竹另有一桩事相求。办罢，再往铁拳巷走一趟。";
            else message=null;
            return new ForgeVisit(visits,message,CraftHint(date,progress,invited,focused));
        }

        // E21006 只在原版抽到「小竹专注于锻剑」时累加，与造访和选择锻造的次数都不同。
        private static string CraftHint(int date,int progress,int invited,int focused)
        {
            if(progress>=4 || date>2081)return "这段机缘已过。要重看，读二年七月下旬换旬前的档。";
            if(progress==2 || progress==3)
                return date==2081?"大铁铺里好一阵翻箱倒柜，去瞧瞧小竹找什么。":"二年八月上旬，大铁铺见。想留个档，趁七月下旬还有余暇。";
            if(date>=2081)return "这会儿已赶不及了。须读早些的档，再去铁拳巷。";
            if(progress==0)return date<=2062?"先帮小竹铸剑，陪她出门会客。":"须读早些的档。最晚二年六月中旬，去铁拳巷帮小竹铸剑。";
            if(invited!=1 || focused<0)return null;
            if(date>2072)return "评刀的时日已过。若小竹来求助，且听她怎么说。";
            if(focused>=2)return "小竹有话要问你。趁七月中旬还没过，再去铁拳巷。";
            return "去铁拳巷选「打铁．锻造」。碰上小竹专心锻剑、顾不上你才算。"+
                (focused==0?"须遇两回。":"还差一回。");
        }

        internal string Note(BeaconDetail detail,bool reveal)
        {
            if(detail.Id=="zhu-craft" && detail.Script=="S2913_01" && craft!=null)
                return craft+(reveal?"评过刀，或临摹神雷剑后平安归来，皆可赴约。":"");
            if(detail.Id=="zhu-first-forge" && detail.Script=="section_01_free_03_01")
                return visits==0?null:"铁拳巷已去过了。要看初遇，须读头一回进巷前的档。";
            if(detail.Id=="zhu-forging" && detail.Script=="S2910_01")
                return hint??(reveal?"去铁拳巷搭把手。剑成之后，未必轮得到你品评剑名。":"时候正好，去铁拳巷给小竹搭把手。");
            if(detail.Id=="zhu-forge-challenge" && detail.Script=="S2910_02")
                return hint;
            return null;
        }
    }
}
