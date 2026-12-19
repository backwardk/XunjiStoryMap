using System.Collections.Generic;
namespace Xunji.ProductNative
{
    // Build 27232455。tools/review_duel_risks.py 核对册页来路与原版败北出口。
    // 不跨通用议事或回校后的自由活动菜单借用别段的风险。铁拳巷的提醒放在战帖一页。
    internal static class MustWinDuelHints
    {
        public const string Text="若遇恶战，落败恐有性命之忧。宜先另存一档。";
        private static readonly HashSet<string> ids=new HashSet<string>
        {
            "lan-snow-confession",
            "martial-congress",
            "route:M2003_01@M2000_01",
            // 1301_01 未配置战点死因，败北后由 ch2_5_3_3_3 结算「一刀两断」。
            "route:M2006_03@M2005_01",
            "route:M2007_02@M2006_03",
            "route:M2007_05@M2007_04",
            "route:M2008_01@M2007_02",
            "route:M2009_01@M2007_03",
            "route:M2010_03@M2010_02",
            "route:M2011_05@M2011_04",
            "route:M3001_03@M3001_01",
            "route:M3002_01@M3001_01",
            "route:M3002_01@M3001_02",
            "route:M3002_01@M3001_03",
            "route:M3003_02@M3003_01",
            "route:M3004_02@M3004_01",
            "route:M4002_02@M4002_01",
            "route:M5001_05@M5001_04",
            "route:M7002_01@M6002_02",
            "route:M7002_01@M6003_04",
            "route:S0017_01",
            "route:S0018_02",
            "route:S0018_02@S0003_00",
            "route:S2310_01",
            Product.StoryMenuPolicy.ZhuHomecomingRoute,
            "ye-valley-journey",
        };
        public static bool Applies(string selectedId,string branchId)=>
            (selectedId!=null && ids.Contains(selectedId)) || (branchId!=null && ids.Contains(branchId));
    }
}
