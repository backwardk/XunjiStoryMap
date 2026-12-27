using System;
using MortalStoryMap.NativeJournal;
using UnityEngine;
using Xunji.Product;
namespace Xunji.ProductNative
{
    public sealed partial class NativeBeaconPage
    {
        private readonly Func<string,MenuExecutionState> executionState;
        private readonly Func<string,bool,MenuRequestReceipt> executeRequest;
        private readonly Func<string,string,RomancePremiseOffer> premisePreview;
        private readonly Func<RomancePremiseOffer,MenuRequestReceipt> premiseExecute;
        // v0.38 产品摘掉返回原路线：不再有返回确认页，此标记恒为 false（保留给各视图的既有判断）。
        private bool returnReview;
        // STAGE2 组合流程：确认页默认沿用本局感情，“调整前情”默认收起，玩家主动展开才看到。
        private bool premiseExpanded;
        // 进入后无法返回：点「确认进入」后弹出确认框（CL-008，替代原来的两步按钮文字），框里再点「确定进入」才动身。
        // 文字统一放在 product-core 的 PageTexts，界面与离线版面检查用同一份（CL-001）。
        public const string OneWayWarning=PageTexts.OneWayWarning;
        private void OpenCurrentAction()=>Guard(()=>
        {if(executionState?.Invoke(model.SelectedId)?.Active!=true)OpenDraft(EntryMode.CurrentWorld);});
        private void RefreshExecutionToolbar(bool browsing)
        {
            var state=executionState?.Invoke(model.SelectedId);if(state==null)return;
            var context=model.SelectedBranchContext;
            string entryCaption=context?.BranchId=="ye-valley-journey"?"从「"+context.EntryTitle+"」起":"进入事件";
            JournalTypography.Set(Caption(currentEntry),state.Active?"故事进行中":entryCaption);
            if(state.Active && browsing && model.Character?.Pending!=true)currentEntry.gameObject.SetActive(true);
            currentEntry.interactable=!state.Active && model.Character?.Pending!=true && model.SelectedId!=null && state.CanEnter;
            if(browsing)
            {
                // 详情已显示的无法跳转原因，不在页脚重复。
                var reasonInDetails=!model.ConditionsOpen && !model.RouteMode && model.Selected!=null &&
                    (model.SelectedEntryUnavailableReason!=null || model.HasEventRouteChoices);
                var message=reasonInDetails && !state.Active?"":PageNoticePolicy.Choose(pageNotice,state,model.SelectedId!=null,model.ConditionsOpen);
                // 只细说已被原版拒绝的通用前情。保留过期、异常和确认提示。
                bool outing=model.SelectedId==StoryMenuPolicy.MeiOutingRoute && Visit!=null;
                if(!state.Active && !state.CanEnter && !model.ConditionsOpen && !string.IsNullOrEmpty(message) &&
                   (outing || model.SelectedId==StoryMenuPolicy.ZhuCraftRoute && CampusForge!=null) &&
                   message==model.SelectedRoute?.NewRoleUnavailable)
                {
                    foreach(var chapter in model.Catalog.Events)
                    {
                        if(chapter.Id!="kongtong-meizhu")continue;
                        foreach(var detail in chapter.Details)
                            if(outing && detail.Id=="mei-outing" && detail.Script=="S2310_01")
                                message=Visit.Note(detail,false)??message;
                            else if(!outing && detail.Id=="zhu-craft" && detail.Script=="S2913_01")
                                message=CampusForge.Note(detail,false)??message;
                        break;
                    }
                }
                if(state.NeedsCurrentWorld && !model.ConditionsOpen && !reasonInDetails && model.SelectedId!=null)
                {
                    string resume=!CompactPath?null:FromYearRoute?"读档后，自由行动时再翻年卷。":
                        FromSearch?"读档后，自由行动时再来查找。":FromDetailShelf?"读档后，自由行动时再翻详录。":"读档后，自由行动时再翻本篇。";
                    message=PageNoticePolicy.TitleHint(CanReadAtTitle,context!=null,inlineRoleIssue!=null,resume);
                }
                else if(!state.Active && inlineRoleIssue!=null && message==inlineRoleIssue)message="";
                Notice(message);
            }
        }
        private void DrawExecutionReview(RectTransform content,ref float y,int token)
        {
            var route=model.RouteMode?model.SelectedRoute:null;var id=model.SelectedId;var title=route?.Title??model.Selected?.Title;
            if(model.StudyRequest || model.FarewellDetail!=null || model.LinanDetail!=null || model.SeekingZhuLastStand || model.SeekingYeAid)
                title=model.DetailTitle(model.RouteDestination);
            if(model.SelectedBranchContext!=null)title=model.SelectedBranchContext.EntryTitle;
            var state=executionState(id);
            var target=DeparturePanel.Target(model);
            if(target!=null)DeparturePanel.Review(widgets,content,ref y,target,title,model.SelectedBranchContext.LandingNote,InkOverviewEnabled);
            else
            {
                widgets.Paragraph(content,ref y,"ExecutionTitle",title,34,true);
                if(model.SelectedBranch!=null && model.SelectedBranch.Title!=title)
                    widgets.Paragraph(content,ref y,"BranchTarget",model.SelectedBranch.Title,26,true);
            }
            if(model.SelectedBranch!=null && (model.SelectedBranchContext==null || model.SelectedBranchContext.HasOptionalPremise))
            {
                RomancePremiseOffer preview=model.BranchPremise;
                if(premiseExpanded && preview==null && premisePreview!=null)
                {
                    try{preview=premisePreview(model.SelectedBranch.Id,id);}
                    catch(Exception error)
                    {
                        MenuExecutionFeedback.Report(text=>Debug.LogError(text),"前情预览未返回结果："+model.SelectedBranch.Id+"/"+id,error);
                        preview=RomancePremiseOffer.Unavailable(error is MenuExecutionRejectedException && !string.IsNullOrEmpty(error.Message)
                            ?error.Message:"这段前情暂时无法核对。");
                    }
                }
                details.GetComponentInChildren<DeparturePlate>()?.ShowPremise(preview,model.BranchPremise!=null);
                // 同一行只标出已采用的前情。展开预览时，仍沿用本局。
                y+=14;
                float optionWidth=Math.Min(264,(content.rect.width-24)/2);
                var preserve=widgets.Button(content,"PreserveRomance",new JournalBox(0,y,optionWidth,64),"沿用本局",()=>Guard(()=>
                {if(token==detailGeneration && model.SetBranchPremise(false)){premiseExpanded=false;DrawDetails();}}));
                preserve.GetComponent<JournalButtonFx>().SetCurrent(model.BranchPremise==null);
                if(model.BranchPremise!=null)premiseExpanded=true;
                var toggle=widgets.Button(content,"TogglePremise",new JournalBox(optionWidth+24,y,optionWidth,64),
                    model.BranchPremise!=null?"已调整前情":premiseExpanded?"收起预览":"调整前情",()=>Guard(()=>
                {if(token==detailGeneration && model.BranchPremise==null){premiseExpanded=!premiseExpanded;DrawDetails();}}));
                toggle.interactable=model.BranchPremise==null;
                toggle.GetComponent<JournalButtonFx>().SetCurrent(model.BranchPremise!=null);
                y+=92;
                if(premiseExpanded)
                {
                    if(preview?.Available==true)widgets.Paragraph(content,ref y,"RomanceChange",
                        preview.ChangesWorld?preview.ChangeText:preview.FieldLabel+" · "+preview.AfterName+"（本局）",28);
                    if(preview?.ChangesWorld==true && premiseExecute!=null && model.BranchPremise==null)
                    {
                        widgets.Button(content,"AdjustRomance",new JournalBox(0,y,optionWidth,64),"采用这段前情",()=>Guard(()=>
                        {if(token==detailGeneration && model.SetBranchPremise(true,preview))DrawDetails();}));
                        y+=76;
                    }
                    if(preview?.Available!=true || premiseExecute==null)widgets.Paragraph(content,ref y,"RomanceUnavailable",preview?.Issue??"这段往事暂不能改。",24);
                }
            }
            if(route!=null)
            {
                if(model.StudyRequest)
                    widgets.Paragraph(content,ref y,"StudyMeeting","从年节家会起。请行扣五十贡献度，身上若有一千钱，还得付马钱。",24);
                if(route.SetsDateOnEntry)widgets.Paragraph(content,ref y,"Time",BeaconDetailText.DateLine(route.DateCaption),24);
                if(route.Via.Length>0 || route.CustomPremise.Length>0)widgets.Paragraph(content,ref y,"Via",model.Routes.ViaCaption(route),24);
                DrawRoutePresets(content,ref y,route,captionVisible:true);
            }
            else
            {
                var contract=MenuEntryRegistry.Current.Find(id,model.Catalog.Build);
                if(contract!=null && model.SelectedBranchContext==null)widgets.Paragraph(content,ref y,"EntryScope",
                    id=="kongtong-study"?"年节家会。唯有本局正值二年二月上旬，才可向掌门请行。":contract.Note,24);
            }
            var roadNote=MustWinDuelHints.SpecialRoad(model.SelectedBranchContext?.BranchId,
                route?.Id,model.RouteDestination?.Id,model.SeekingZhuLastStand);
            if(roadNote!=null)widgets.Paragraph(content,ref y,"SpecialRoad",roadNote,24);
            if(MustWinDuelHints.Applies(id,model.SelectedBranchContext?.BranchId??model.SelectedBranch?.Id) || state.StoryDefeatRisk)
                widgets.Paragraph(content,ref y,"MustWinNote",MustWinDuelHints.Text,24);
            if(model.SelectedBranch!=null)
            {
                Block(content,"PremiseRule",new JournalBox(0,y+8,Math.Min(552,content.rect.width),2),
                    new Color(CardEdge.r,CardEdge.g,CardEdge.b,.38f));
                y+=34;
            }
            UnityEngine.UI.Button confirm=null;
            confirm=widgets.Button(content,"ConfirmExecution",new JournalBox(0,y,Math.Min(252,content.rect.width),64),"确认进入",()=>Guard(()=>
            {
                if(token!=detailGeneration || disposed || model.Draft==null)return;
                var latest=executionState(id);
                if(latest.Active || !latest.CanEnter){Notice(latest.Message);return;}
                if(latest.StoryDefeatRisk!=state.StoryDefeatRisk){DrawDetails();return;}
                // 弹框里点「确定进入」才动身；弹框关闭后若册页已换内容（代次变化）或状态变了，则不动身。
                string premiseLine=model.SelectedBranch!=null?model.BranchPremise?.ChangeText??"沿用本局感情":
                    string.IsNullOrEmpty(route?.CustomPremise)?null:route.CustomPremise;
                if(premiseLine==null && model.SelectedBranchContext==null)
                    premiseLine=PageTexts.EnemyLevelNotice(route?.Script??MenuEntryRegistry.Current.Find(id,model.Catalog.Build)?.Script);
                OpenEntryPopup(title,premiseLine,confirm,()=>
                {
                    if(token!=detailGeneration || disposed || model.Draft==null)return;
                    var now=executionState(id);if(now.Active || !now.CanEnter){Notice(now.Message);return;}
                    if(now.StoryDefeatRisk!=latest.StoryDefeatRisk){DrawDetails();return;}
                    try
                    {
                        var receipt=model.BranchPremise==null?executeRequest?.Invoke(id,false):premiseExecute?.Invoke(model.BranchPremise);
                        if(receipt?.Accepted==true){model.ForgetPageHistory();++detailGeneration;return;}
                        Notice(receipt?.Message??MenuExecutionFeedback.Unexpected);
                    }
                    catch(Exception error)
                    {
                        MenuExecutionFeedback.Report(text=>Debug.LogError(text),"确认进入时发生异常",error);
                        Notice(MenuExecutionFeedback.ForPlayer(error));
                    }
                },target);
            }));
            confirm.gameObject.AddComponent<JournalIndexRow>().Key="ConfirmExecution";
            if(state.CanEnter && InkOverviewEnabled && SmallSheet)JournalActionInk.Leaf(confirm,main:true);
            else if(state.CanEnter)Block(confirm.transform,"DepartureMark",new JournalBox(0,10,6,38),Cinnabar);
            y+=76;
            confirm.interactable=state.CanEnter;
            Notice(state.CanEnter?"":state.Message);
        }
    }
}
