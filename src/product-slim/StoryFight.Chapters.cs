namespace Xunji.StoryMap
{
    internal sealed partial class StoryFight
    {
        private const string Tavern="ch2_4_5_1", AfterDragon="ch2_4_5_2_1";
        private const string Search="ch4_2_3_1", AfterDisciple="ch4_2_3_2";
        private const string Rescue="ch4_6_4_2", AfterRescue="ch4_6_4_2_1";
        private const string Palace="ch6_4_4_1", AfterClash="ch6_7_3";

        // 中篇与下山各能绕过首战。下山的单挑和呼救的战役恰好同号。
        private static StoryFight ChapterFight(string from,string scene,string level,string script)
        {
            if(scene=="Combat")
            {
                if(from==Tavern && (level=="1206_01" || level=="1206_02") && script==AfterDragon)
                    return new StoryFight(scene,level,script,Follow.VictoryOrScript);
                if((from==Tavern || from==AfterDragon) &&
                   (level=="1207_01" && script=="ch2_4_5_4_2" || level=="1208_01" && script=="ch2_8_1_1"))
                    return new StoryFight(scene,level,script);
                if(from==Search && level=="1401_01" && script==AfterDisciple)
                    return new StoryFight(scene,level,script,Follow.Either);
                if((from==Search || from==AfterDisciple) &&
                   (level=="1401_02" && script=="ch4_2_3_4" || level=="1401_03" && script=="ch4_2_3_5"))
                    return new StoryFight(scene,level,script);

                if(from==Rescue && level=="1408_01" && script==AfterRescue)
                    return new StoryFight(scene,level,script,Follow.Either);
                if((from==AfterRescue || from=="ch4_6_5_3" || from=="ch4_6_5_4" || from=="ch4_6_5_5") &&
                   level=="1409_01" && script=="ch4_6_13_1")
                    return new StoryFight(scene,level,script,Follow.Victory);
                if(from=="ch4_6_13_1" && (level=="1409_02" || level=="1409_03") && script=="ch4_6_13_2")
                    return new StoryFight(scene,level,script,Follow.Victory);
                if(from=="ch4_6_13_2" && level=="1409_04" && script=="ch4_6_13_3")
                    return new StoryFight(scene,level,script);
            }
            // 未与泥教弟子交手时，原版 A00001 为一，只会进第一种战役。
            if(scene=="Battle" && (from==Rescue || from==AfterRescue) &&
               (level=="1401_01" && script=="ch4_6_5_3" || from==AfterRescue &&
               (level=="1401_02" && script=="ch4_6_5_4" || level=="1401_03" && script=="ch4_6_5_5")))
                return new StoryFight(scene,level,script,Follow.BattleResult);

            return PalaceFight(from,scene,level,script,false);
        }

        // 锦香宫可先后跳过多场。只放行尚未经过的分支，去向由玩家选择、骰子与本局前情决定。
        private static StoryFight PalaceFight(string from,string scene,string level,string script,bool diversion)
        {
            bool beforeRui=from==Palace || from=="ch6_4_4_4_1";
            bool beforeSun=beforeRui || from=="ch6_5_2_1";
            bool beforePractice=beforeSun || from=="ch6_5_3_2";
            bool beforeClash=beforePractice || from=="ch6_6_2_1";
            bool beforeShallow=beforeClash || from==AfterClash || from=="ch6_7_3_1" || from=="ch6_7_4_1";
            bool afterShallow=from=="ch6_8_2_3_3";
            if(!beforeShallow && !afterShallow && from!="ch6_8_2_3_4")return null;
            if(scene=="Battle")
            {
                if(beforeClash && script==AfterClash &&
                   (level=="1615_01" || level=="1615_02" || level=="1615_03"))
                    return new StoryFight(scene,level,script,Follow.BattleResult,
                        level=="1615_03" ? Passage.Diversion : Passage.Ordinary);
                if(script=="ch6_8_4_1" && (level=="1616_01" || level=="1616_02" ||
                   level=="1616_03" || level=="1616_04"))
                    return new StoryFight(scene,level,script);
                return null;
            }
            if(scene!="Combat")return null;
            if(from==Palace && level=="1617_01" && script=="ch6_4_4_2_1")
                return new StoryFight(scene,level,script);
            if(from==Palace && level=="1617_02" && script=="ch6_4_4_4_1")
                return new StoryFight(scene,level,script,Follow.Either);
            if(beforeRui && (level=="1619_01" || level=="1619_02") && script=="ch6_5_2_1")
                return new StoryFight(scene,level,script,level=="1619_02" ? Follow.Either|Follow.Script : Follow.Either);
            if(beforeSun && level=="1619_03" && script=="ch6_5_3_2" ||
               beforePractice && level=="1620_01" && script=="ch6_6_2_1")
                return new StoryFight(scene,level,script,Follow.Either);

            // 只有参战且 M60038 为二才有这两场单挑。若遇南宫深，M60039 使另一场不再触发。
            if(from==AfterClash && !diversion &&
               (level=="1621_01" && script=="ch6_7_3_1" || level=="1622_01" && script=="ch6_7_4_1"))
                return new StoryFight(scene,level,script,Follow.Victory);
            // 南宫浅第八回合直接收场。普通胜利另写 TC0003，交还原版各自处理。
            if(beforeShallow && level=="1623_01" && script=="ch6_8_2_3_3")
                return new StoryFight(scene,level,script,Follow.VictoryOrScript);
            if(afterShallow && level=="1624_01" && script=="ch6_8_2_3_4")
                return new StoryFight(scene,level,script,Follow.Victory);
            return null;
        }
    }
}
