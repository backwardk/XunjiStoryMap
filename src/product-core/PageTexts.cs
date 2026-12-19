namespace Xunji.Product
{
    // 册页上较长、需要做版面估算的固定文字（CL-001：让离线检查与界面用同一份）。
    public static class PageTexts
    {
        // 2026-10-21 按原版自动存档核对改准：自动存档只写 auto 系列，不会自动改写玩家读进来的存档位。
        public const string OneWayWarning="动身后，「继续游戏」会接着新剧情。想留住此刻的进度，请先另存一档。";
        // 两处开场在原版自动存档后立即为同一批敌队加级。不要把后续战斗或整章都标上。
        public static string EnemyLevelNotice(string script)=>
            script=="ch2_2_1" || script=="ch4_1_1"?"部分敌军会升一级，重走这段也算。":null;
    }
}
