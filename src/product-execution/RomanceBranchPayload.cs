using System;
using System.Collections;
using System.IO;
using System.Linq;
namespace Xunji.Execution
{
    // 有限独立分支载荷：默认不改前情；主动调整只改各分支核定字段，不补回答或信物。
    public sealed class RomanceBranchPayload
    {
        public readonly string BranchId,Script,EventId;
        public readonly int? ExpectedFlag;
        public readonly int TargetFlag;
        public readonly int? ExpectedAffinity,ExpectedLover;
        public RomanceBranchPayload(string branchId,int? expectedFlag=null)
        {
            EventId="sister-marriage";
            switch(branchId)
            {
                case "ye-valley-journey":Script="ch5_4_1";if(expectedFlag.HasValue)throw new InvalidDataException("离山前情只可调整云裳好感");break;
                case "ye-return-betrothal":Script="S0208_06_01";if(expectedFlag.HasValue)throw new InvalidDataException("云裳入口没有核定可写前情");break;
                case "mei-confession-vows":Script="ch5_6_8_1";TargetFlag=1;break;
                case "zhu-relationship-vows":Script="ch5_6_8_1";TargetFlag=2;break;
                case "xiang-lantern-company":Script="ch4_7_1";EventId="woyungang-lantern";if(expectedFlag.HasValue)throw new InvalidDataException("龙湘前情调整尚未核定");break;
                case "lan-snow-confession":Script="S2504_02";EventId="snow-journey";if(expectedFlag.HasValue)throw new InvalidDataException("雪山前情调整尚未核定");break;
                default:throw new InvalidDataException("感情独立入口尚未核定");
            }
            BranchId=branchId;ExpectedFlag=expectedFlag;
        }
        private RomanceBranchPayload(string branch,int? flag,int? affinity,int? lover):this(branch)
        {
            if(branch=="xiang-lantern-company" && flag.HasValue && affinity.HasValue && !lover.HasValue && affinity.Value>=0)
            {ExpectedFlag=flag;ExpectedAffinity=affinity;TargetFlag=1;}
            else if(branch=="ye-valley-journey" && !flag.HasValue && !lover.HasValue && affinity>=0 && affinity<=100)
                ExpectedAffinity=affinity;
            else if(branch=="lan-snow-confession" && !flag.HasValue && !affinity.HasValue && lover.HasValue)
                ExpectedLover=lover;
            else throw new InvalidDataException("感情前情字段组合不符");
        }
        public static RomanceBranchPayload ForXiang(int beforeFlag,int beforeAffinity)=>new RomanceBranchPayload("xiang-lantern-company",beforeFlag,beforeAffinity,null);
        public static RomanceBranchPayload ForYeValley(int beforeAffinity)=>new RomanceBranchPayload("ye-valley-journey",null,beforeAffinity,null);
        public static RomanceBranchPayload ForSnow(int beforeLover)=>new RomanceBranchPayload("lan-snow-confession",null,null,beforeLover);
        internal void RequireTarget(EntryTarget target)
        {
            if(target.EventId!=EventId || target.Script!=Script || target.Flags.Count!=0 || target.RomancePremise!=null)
                throw new InvalidDataException("独立感情入口与载荷不同");
        }
        public static int ReadFlag<T>(T source,string name="M50046") where T:class
        {
            var rows=Flags(source);var indices=Enumerable.Range(0,rows.Count).Where(i=>Equals(Read(rows[i],"Name"),name)).ToArray();
            if(indices.Length!=1 || !(Read(rows[indices[0]],"State") is int value))throw new InvalidDataException("前情旗标缺失或重复");
            return value;
        }
        public static string VowConflict(string branch,Func<string,int> flag)
        {
            // 谷底最后一战的后继先定下婚约，再转归山。归山交谈本身不会补写婚约。
            if(branch=="ye-return-betrothal")
            {
                int death=flag("E14000"),vow=flag("G11002");
                if(death==1)return "云裳已不在人世。";
                if(death!=0 || vow<0 || vow>1)return "云裳的前情对不上。";
                return vow==1?null:"须先在谷底与云裳结缘。";
            }
            // 崆峒探望对象由 M50046 决定，梅竹两人的婚约各自另记。
            if(branch!="mei-confession-vows" && branch!="zhu-relationship-vows")return null;
            int mei=flag("G11004"),zhu=flag("G11006");
            if(mei<0 || mei>1 || zhu<0 || zhu>1 || mei+zhu>1)
                return "两人的婚约对不上。请读定约前的存档。";
            if(mei==1 && branch=="zhu-relationship-vows")return "已与小梅定约。请读定约前的存档。";
            if(zhu==1 && branch=="mei-confession-vows")return "已与小竹定约。请读定约前的存档。";
            return null;
        }
        public T ApplyWorld<T>(T source) where T:class
        {
            if(VowConflict(BranchId,key=>ReadFlag(source,key)) is string conflict)
                throw new InvalidDataException(conflict);
            if(!ExpectedFlag.HasValue && (BranchId=="mei-confession-vows" || BranchId=="zhu-relationship-vows") &&
                ReadFlag(source)!=TargetFlag)throw new InvalidDataException("崆峒探望的人选已变。");
            if(ExpectedLover.HasValue)return RomancePremiseChange.ForSnow(ExpectedLover.Value).ApplyWorld(source);
            if(BranchId=="ye-valley-journey" && ExpectedAffinity.HasValue)
            {
                if(ReadFlag(source,"E12000")!=1 || ReadFlag(source,"E14000")!=0 ||
                    ExpectedAffinity.Value<50 && ReadFlag(source,"M50024")==1)
                    throw new InvalidDataException("这份存档不需要补云裳离山的前情");
                return ApplyAffinity(source,"girl2",ExpectedAffinity.Value,50);
            }
            var copy=ValueGraph.Copy(source);
            if(!ExpectedFlag.HasValue)return copy;
            string flag=BranchId=="xiang-lantern-company"?"M40014":"M50046";
            if(ReadFlag(source,flag)!=ExpectedFlag.Value)throw new InvalidDataException("感情前情已变化，请重新核对");
            var before=Flags(source);var after=Flags(copy);
            int index=Enumerable.Range(0,before.Count).Single(i=>Equals(Read(before[i],"Name"),flag));
            after[index].GetType().GetField("State").SetValue(after[index],TargetFlag);
            ValueGraph.RequireEqual(source,copy,"EventFlags");
            if(before.Count!=after.Count)throw new InvalidDataException("旗标表顺序/长度变化");
            for(int i=0;i<before.Count;i++)
            {
                if(i==index){ValueGraph.RequireEqual(before[i],after[i],"State");if(!Equals(Read(after[i],"State"),TargetFlag))throw new InvalidDataException("前情写入不符");}
                else ValueGraph.RequireEqual(before[i],after[i]);
            }
            return ExpectedAffinity.HasValue?ApplyAffinity(copy,"girl4",ExpectedAffinity.Value,20):copy;
        }
        public T ApplyAttachments<T>(T source) where T:class=>ExpectedLover.HasValue?
            RomancePremiseChange.ForSnow(ExpectedLover.Value).ApplyAttachments(source):ValueGraph.Copy(source);
        public static int ReadAffinity<T>(T source) where T:class=>ReadAffinity(source,"girl4");
        public static int ReadAffinity<T>(T source,string key) where T:class
        {
            var rows=Relations(source);var selected=rows.Cast<object>().Where(r=>Equals(Read(r,"Key"),key)).ToArray();
            if(selected.Length!=1 || !(Read(selected[0],"Value") is int value))throw new InvalidDataException("人物好感记录缺失或重复");
            return value;
        }
        private static T ApplyAffinity<T>(T source,string key,int expected,int minimum) where T:class
        {
            if(ReadAffinity(source,key)!=expected)throw new InvalidDataException("人物好感已改变，请重新核对");
            var copy=ValueGraph.Copy(source);var before=Relations(source);var after=Relations(copy);
            int index=Enumerable.Range(0,before.Count).Single(i=>Equals(Read(before[i],"Key"),key));
            int target=Math.Max(minimum,expected);after[index].GetType().GetField("Value").SetValue(after[index],target);
            ValueGraph.RequireEqual(source,copy,"Relationships");
            if(before.Count!=after.Count)throw new InvalidDataException("好感表顺序/长度变化");
            for(int i=0;i<before.Count;i++)
                if(i==index){ValueGraph.RequireEqual(before[i],after[i],"Value");if(!Equals(Read(after[i],"Value"),target))throw new InvalidDataException("好感写入不符");}
                else ValueGraph.RequireEqual(before[i],after[i]);
            return copy;
        }
        private static IList Relations(object source)
        {if(!(Read(source,"Relationships") is IList rows))throw new InvalidDataException("缺少完整好感表");return rows;}
        private static IList Flags(object source)
        {
            if(!(Read(source,"EventFlags") is IList rows))throw new InvalidDataException("缺少完整旗标表");return rows;
        }
        private static object Read(object source,string field)
        {
            var info=source?.GetType().GetField(field);
            if(info==null)throw new InvalidDataException("感情前情资料不完整");return info.GetValue(source);
        }
    }
}
