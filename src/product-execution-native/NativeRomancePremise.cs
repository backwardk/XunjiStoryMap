using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Security.Cryptography;
using Mortal.Core;
using Mortal.Free;
using Mortal.Story;
using UnityEngine;
using UnityEngine.SceneManagement;
using Xunji.Execution;
using Xunji.Product;
namespace Xunji.ExecutionNative
{
    internal static class NativeRomancePremise
    {
        internal static GameStat Verify(BeaconCatalog catalog)
        {
            var registry=RomanceBranchRegistry.Current;registry.ValidateCatalog(catalog);
            var node=registry.Nodes.Single(n=>n.Id==RomancePremiseChange.BranchId);
            if(!node.IncludesDetail("sister-marriage","marriage-talk"))throw new InvalidOperationException("招亲感情节点绑定不同");
            VerifySourceFiles();return LoverStat();
        }
        internal static GameStat LoverStat()
        {
            var stats=NativeFields.Existing<PlayerStatManagerData>().Stats.List;
            var selected=stats.Where(s=>s.StatType==GameStatType.愛人).ToArray();
            if(selected.Length!=1 || selected[0].name!="Player_Lover" || (int)GameStatType.愛人!=25)
                throw new InvalidOperationException("心上人属性身份不同");
            var stat=selected[0];
            // Free场景没有CheckPointManager，不能在预览阶段依赖剧情场景单例。
            // 资源字节绑定已离线核定的注册/条件；进入Story后还要核实际对象结构。
            return stat;
        }
        internal static RelationshipStat YeAffinity()
        {
            var rows=NativeFields.Existing<PlayerStatManagerData>().Relationships.List
                .Where(row=>(int)row.Type==8 && row.name=="Relationship_Girl2_葉雲裳").ToArray();
            if(rows.Length!=1 || NativeFields.Get<int>(rows[0],"_max")!=100 || rows[0].Value<0 || rows[0].Value>100)
                throw new InvalidOperationException("云裳好感与本版记录不符");
            return rows[0];
        }
        internal static void VerifyXiangAffinity(int expected)
        {
            var rows=NativeFields.Existing<PlayerStatManagerData>().Relationships.List.Where(s=>(int)s.Type==12 && s.Type.ToString()=="龍湘").ToArray();
            if(rows.Length!=1 || rows[0].Value!=expected || expected<0 || expected>NativeFields.Get<int>(rows[0],"_max") || NativeFields.Get<int>(rows[0],"_max")<20)
                throw new InvalidOperationException("龙湘好感或原版范围已变化，请重新核对");
        }
        internal static void VerifySourceFiles()
        {
            foreach(var pin in SourcePins)
            {
                // 隔离副本只改 SaveSystem 的平台标记，准备时按对象与正式资源逐字节核对。
                var expected = pin.Key == "globalgamemanagers.assets" && Application.companyName == "XunjiValidation" &&
                    Application.productName == ProductBuild.ValidationProduct
                    ? IsolatedSaveAssetPin : pin.Value;
                using(var stream=File.OpenRead(Path.Combine(Application.dataPath,pin.Key)))
                using(var sha=SHA256.Create())
                    if(BitConverter.ToString(sha.ComputeHash(stream)).Replace("-","")!=expected)
                        throw new InvalidOperationException("感情前情资源与核定版本不同："+pin.Key);
            }
        }
        private const string IsolatedSaveAssetPin=ReviewedRomanceAssets.IsolatedSaveAsset;
        private static readonly KeyValuePair<string,string>[] SourcePins=ReviewedRomanceAssets.Sources;
        internal static void VerifyLiveCondition(BeaconCatalog catalog)
        {
            var stat=Verify(catalog);
            var switches=new List<SwitchResultData>();
            foreach(var group in NativeFields.Get<SwitchResultConfig[]>(NativeFields.Existing<CheckPointManager>(),"_switchList"))
            {
                if(group?.List==null)throw new InvalidOperationException("原版判定登记未就绪");
                foreach(var item in group.List)
                    if(item!=null && item.name=="Lover_Sister_001" && !switches.Contains(item))switches.Add(item);
            }
            if(switches.Count!=1)throw new InvalidOperationException("招亲心上人判定缺失或不唯一");
            var condition=switches[0];
            if(NativeFields.Get<bool>(condition,"_useCount") || NativeFields.Get<IList>(condition,"_countItems").Count!=0)
                throw new InvalidOperationException("招亲判定计数规则不同");
            var groupItem=Single(NativeFields.Get<IList>(condition,"_items"));
            var compare=Single(NativeFields.Get<IList>(groupItem,"_items"));
            if(Convert.ToInt32(NativeFields.Get<object>(compare,"_compareOp"))!=0)throw new InvalidOperationException("招亲感情比较规则不同");
            var left=Term(NativeFields.Get<object>(compare,"_value1"));
            var right=Term(NativeFields.Get<object>(compare,"_value2"));
            if(Convert.ToInt32(NativeFields.Get<object>(left,"_checkType"))!=1 || NativeFields.Get<GameStat>(left,"_stat")!=stat ||
                Convert.ToInt32(NativeFields.Get<object>(right,"_checkType"))!=0 || NativeFields.Get<int>(right,"_constant")!=0)
                throw new InvalidOperationException("招亲感情条件不再是当前心上人与零比较");
        }
        private static object Single(IList items)
        {if(items==null || items.Count!=1)throw new InvalidOperationException("招亲感情条件结构已变化");return items[0];}
        private static object Term(object group)
        {
            if(Convert.ToInt32(NativeFields.Get<object>(group,"_groupType"))!=1)throw new InvalidOperationException("感情条件数值组合不同");
            var term=Single(NativeFields.Get<IList>(group,"_value"));
            if(NativeFields.Get<bool>(term,"_negative"))throw new InvalidOperationException("感情条件符号不同");return term;
        }
        internal static void RequirePreviewSource()
        {
            var scene=SceneManager.GetActiveScene();var free=NativeFields.Existing<FreeManager>();
            if(scene.name!="Free" || free.gameObject.scene.handle!=scene.handle || !free.isActiveAndEnabled || free.IsProcessing ||
                !NativeFields.Get<bool>(free,"_menuOpen") || Convert.ToInt32(NativeFields.Get<object>(NativeFields.Existing<SceneController>(),"_status"))!=4)
                throw new MenuExecutionRejectedException("请在自由活动的菜单里核对前情。");
        }
        internal static string DisplayName(int value)
        {
            var key="PlayerInfo/Lover/"+value.ToString(System.Globalization.CultureInfo.InvariantCulture);
            var name=LocalizationManager.Instance?.LocaleResolver?.GetString(key);
            return string.IsNullOrWhiteSpace(name) || name==key?"未记名":name;
        }
    }
}
