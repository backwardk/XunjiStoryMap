namespace Xunji.Product
{
    // 底部只显示页面有意提供的信息，或选中事件当前不可操作的原因。
    public static class PageNoticePolicy
    {
        public const string RequiresSave="此段须有存档。";
        public static string SavedStart(bool canRead)=>canRead?"读档至自由行动，再选起点。":RequiresSave;

        // 标题只能报告宿主提供的读档入口，不能推断某个槽位满足前情。
        public static string TitleHint(bool canRead,bool needsSave,bool conditionShown,string resume)
        {
            if(conditionShown)return "";
            if(!canRead)return needsSave?RequiresSave:"";
            return string.IsNullOrEmpty(resume)?"沿用本局，须先读档至自由行动。":resume;
        }

        public static string Choose(string pageNotice,MenuExecutionState state,bool selected,bool conditionsOpen)
        {
            var page=string.IsNullOrEmpty(pageNotice)?null:pageNotice;
            if(state==null)return page??"";
            if(conditionsOpen)return page??"";
            if(selected && (state.Active || !state.CanEnter))return string.IsNullOrEmpty(state.Message)?page??"":state.Message;
            return page??"";
        }
    }
}
