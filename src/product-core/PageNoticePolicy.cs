namespace Xunji.Product
{
    // 底部只显示页面有意提供的信息，或选中事件当前不可操作的原因。
    public static class PageNoticePolicy
    {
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
