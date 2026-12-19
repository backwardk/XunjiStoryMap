namespace Xunji.Product
{
    // 离线实现进度不签发运行许可；UI与宿主共享明确的准入说明。
    public static class ExecutionAvailability
    {
        public static bool RuntimeAccepted=>false;
        public const string Caption="进入事件";
        public const string Explanation="此页仅供预览，暂不能进入剧情。";
    }
}
