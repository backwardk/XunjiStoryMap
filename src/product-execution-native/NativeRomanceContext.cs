using System;
using System.Collections;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.IO;
using Mortal.Core;
using Mortal.Story;
using UnityEngine;
using Xunji.Product;
namespace Xunji.ExecutionNative
{
    internal static class NativeRomanceContext
    {
        internal static void VerifyMechanicFiles(RomanceEntryContext context)
        {
            context.VerifyMechanicFiles(path=>
            {
                using(var stream=File.OpenRead(Path.Combine(Application.dataPath,path)))
                using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-","");
            });
        }
        internal static RomanceEntryContext Find(BeaconCatalog catalog,string branch)
        {
            var registry=RomanceEntryContextRegistry.Current;registry.ValidateCatalog(catalog,RomanceBranchRegistry.Current);
            return registry.Find(branch,catalog.Build)??throw new InvalidOperationException("独立感情入口尚未登记");
        }
        internal static void VerifyBeforeScript(RomanceEntryContext context,LuaManager manager)
        {
            NativeRomancePremise.VerifySourceFiles();
            VerifyMechanicFiles(context);
            var prefix=NativeFields.Get<string>(manager,"_scriptPrefix")+"/ChineseTraditional/";
            context.VerifyOriginalScripts(script=>
            {
                var asset=Resources.Load<TextAsset>(prefix+script);if(asset==null)return null;
                using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(asset.text))).Replace("-","");
            });
            if(context.BranchId=="ye-valley-journey")
            {
                FlagData Flag(string key)=>NativeFields.Existing<MissionManagerData>().FlagsCollection.SelectMany(c=>c.List)
                    .Where(f=>f!=null && f.name==key).Distinct().Single();
                IList Terms(string key,int count)=>Checks(Single(NativeFields.Get<IList>(FindSwitch(key),"_items")),count);
                var home=Terms("Ch_5_4_1_001",2);
                RequireCompare(home[0],0,3,Flag("E12000"),1);
                RequireCompare(home[1],0,3,Flag("E14000"),0);
                RequireCompare(Terms("Ch_5_4_1_003",1)[0],5,2,NativeRomancePremise.YeAffinity(),50);
                RequireCompare(Terms("M50024_01",1)[0],0,3,Flag("M50024"),1);
                return;
            }
            if(context.BranchId=="xiang-lantern-company")
            {
                var groups=NativeFields.Get<IList>(FindSwitch("Ch_4_7_2_Break_008"),"_items");
                if(groups.Count!=2)throw new InvalidOperationException("同行判定组数不同");
                var flag=NativeFields.Existing<MissionManagerData>().FlagsCollection.SelectMany(c=>c.List).Where(f=>f!=null && f.name=="M40014").Distinct().ToArray();
                var relations=NativeFields.Existing<PlayerStatManagerData>().Relationships.List.Where(r=>(int)r.Type==12 && r.Type.ToString()=="龍湘").ToArray();
                if(flag.Length!=1 || relations.Length!=1)throw new InvalidOperationException("同行旗标或龙湘好感身份不同");
                var checks=Checks(groups[0],2);RequireCompare(checks[0],0,3,flag[0],1);RequireCompare(checks[1],5,2,relations[0],20);
                RequireCompare(Checks(groups[1],1)[0],0,3,flag[0],2);return;
            }
            if(context.BranchId=="lan-snow-confession")
            {
                var lover=NativeRomancePremise.LoverStat();
                RequireCompare(Checks(Single(NativeFields.Get<IList>(FindSwitch("Lover_Girl_005"),"_items")),1)[0],0,1,lover,5);
                RequireCompare(Checks(Single(NativeFields.Get<IList>(FindSwitch("Lover_Girl_005_00"),"_items")),1)[0],1,1,lover,5);return;
            }
            if(context.OptionalPremiseFlag.Length==0)return;
            var key=context.CharacterId=="girl5"?"Ch_5_6_8_3_Break_01_002":"Ch_5_6_8_3_Break_01_001";
            var config=NativeFields.Get<ConditionResultConfig>(NativeFields.Existing<CheckPointManager>(),"_condition");
            var rows=config.List.Where(c=>c!=null && c.name==key).ToArray();
            if(rows.Length!=1)throw new InvalidOperationException("梅竹菜单条件登记不同");
            var group=Single(NativeFields.Get<IList>(rows[0],"_items"));
            int logic=Convert.ToInt32(NativeFields.Get<object>(group,"_logicOp"));
            if(logic!=0 && logic!=1)throw new InvalidOperationException("梅竹条件组合不同");
            var compare=Single(NativeFields.Get<IList>(group,"_items"));
            if(Convert.ToInt32(NativeFields.Get<object>(compare,"_compareOp"))!=0)throw new InvalidOperationException("梅竹条件比较不同");
            var left=Term(NativeFields.Get<object>(compare,"_value1"));var right=Term(NativeFields.Get<object>(compare,"_value2"));
            var flags=NativeFields.Existing<MissionManagerData>().FlagsCollection.SelectMany(c=>c.List).Where(f=>f!=null && f.name=="M50046").Distinct().ToArray();
            if(flags.Length!=1 || Convert.ToInt32(NativeFields.Get<object>(left,"_checkType"))!=3 || NativeFields.Get<FlagData>(left,"_flag")!=flags[0] ||
                Convert.ToInt32(NativeFields.Get<object>(right,"_checkType"))!=0 || NativeFields.Get<int>(right,"_constant")!=context.OptionalPremiseState)
                throw new InvalidOperationException("梅竹前情不再是核定的单旗标判定");
        }
        private static UnityEngine.Object FindSwitch(string key)
        {
            var configs=NativeFields.Get<IEnumerable>(NativeFields.Existing<CheckPointManager>(),"_switchList");
            var rows=configs.Cast<object>().SelectMany(c=>((IEnumerable)c.GetType().GetProperty("List").GetValue(c,null)).Cast<UnityEngine.Object>()).Where(r=>r!=null && r.name==key).ToArray();
            if(rows.Length!=1)throw new InvalidOperationException("前情判定登记缺失或重复");
            if(NativeFields.Get<bool>(rows[0],"_useCount"))throw new InvalidOperationException("前情判定已改为调用计数，不能沿用本合同");
            return rows[0];
        }
        private static IList Checks(object group,int count)
        {
            if(Convert.ToInt32(NativeFields.Get<object>(group,"_logicOp"))!=0)throw new InvalidOperationException("前情必须采用核定的且条件");
            var checks=NativeFields.Get<IList>(group,"_items");
            if(checks.Count!=count)throw new InvalidOperationException("前情比较项数量不同");return checks;
        }
        private static void RequireCompare(object compare,int op,int kind,UnityEngine.Object reference,int value)
        {
            if(Convert.ToInt32(NativeFields.Get<object>(compare,"_compareOp"))!=op)throw new InvalidOperationException("前情比较符号不同");
            var left=Term(NativeFields.Get<object>(compare,"_value1"));var right=Term(NativeFields.Get<object>(compare,"_value2"));
            string field=kind==1?"_stat":kind==2?"_relationship":"_flag";
            if(Convert.ToInt32(NativeFields.Get<object>(left,"_checkType"))!=kind || NativeFields.Get<UnityEngine.Object>(left,field)!=reference ||
                Convert.ToInt32(NativeFields.Get<object>(right,"_checkType"))!=0 || NativeFields.Get<int>(right,"_constant")!=value)
                throw new InvalidOperationException("前情判定与核定版本不同");
        }
        private static object Single(IList items)
        {if(items==null || items.Count!=1)throw new InvalidOperationException("前情判定结构不同");return items[0];}
        private static object Term(object group)
        {
            if(Convert.ToInt32(NativeFields.Get<object>(group,"_groupType"))!=1)throw new InvalidOperationException("前情数值组合不同");
            var item=Single(NativeFields.Get<IList>(group,"_value"));
            if(NativeFields.Get<bool>(item,"_negative"))throw new InvalidOperationException("前情判定符号不同");return item;
        }
    }
}
