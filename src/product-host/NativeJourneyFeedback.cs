using System;
using UnityEngine;
using Xunji.Product;
using Xunji.ProductNative;
namespace Xunji.ProductHost
{
    internal sealed partial class NativeMenuConnection
    {
        private NativeFlowNotice flowNotice;
        private MenuJourneyStage observedStage;
        private float noticeUntil,nextNoticeTry;
        private bool feedbackDue;
        internal string FlowNotice {get;private set;}
        private void ReleaseNotice(){Release(flowNotice);flowNotice=null;FlowNotice=null;}
        private void PollFlow(NativeMenuSnapshot snapshot)
        {
            if(flowNotice!=null && Time.unscaledTime>=noticeUntil)ReleaseNotice();
            if(execution==null || snapshot==null || session.Busy)return;
            var state=execution.Inspect(null,snapshot.Context.Scene);
            var announce=state.Stage==MenuJourneyStage.ReturnReady || state.Stage==MenuJourneyStage.Returned;
            if(!announce)observedStage=state.Stage;
            if(!feedbackDue && (!announce || observedStage==state.Stage))return;
            // 不能以场景名或回调代替真实自由行动就绪/完整恢复核对。
            var context=snapshot.Context;
            // 剧情里交接失败时原剧情仍在原处；原菜单关闭、未暂停即可提示，不借用自由行动门槛。
            var ready=feedbackDue && context.Scene=="Story"?!context.StoryPaused && !context.TimePaused && !context.MenuStable:
                (execution as IMenuFlowReadiness)?.FeedbackReady??execution.Ready;
            if(!ready || !snapshot.Context.LoadingComplete || snapshot.Context.FreeBusy || snapshot.Context.SubpanelOpen || Time.unscaledTime<nextNoticeTry)return;
            nextNoticeTry=Time.unscaledTime+2;
            try
            {
                var text=feedbackDue?message:state.Message;
                ReleaseNotice();flowNotice=new NativeFlowNotice(snapshot.Canvas,NativeTheme.FindFont(),text);
                FlowNotice=text;noticeUntil=Time.unscaledTime+8;if(feedbackDue)message=null;feedbackDue=false;observedStage=state.Stage;
            }
            catch(Exception error){log?.Invoke("流程提示暂未显示："+error.Message);}
        }
    }
}
