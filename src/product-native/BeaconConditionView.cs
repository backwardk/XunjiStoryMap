using System;
using System.Linq;
using MortalStoryMap.NativeJournal;
using UnityEngine;
using Xunji.Product;
namespace Xunji.ProductNative
{
    public sealed partial class NativeBeaconPage
    {
        private int conditionPage;
        private long expandedCondition=-1;
        private bool historyOpen;
        private void OpenConditions()
        {
            if(returnReview || !model.OpenConditions())return;
            historyOpen=false;conditionPage=0;expandedCondition=-1;
            DrawDetails();
        }

        private void DrawConditions(RectTransform content,ref float y)
        {
            int token=detailGeneration;
            var route=model.RouteMode?model.SelectedRoute:null;
            var chapter=model.RouteMode || model.ReadingMode?null:model.Selected;
            if(route!=null || chapter!=null)
            {
                var switcher=widgets.Button(content,"ConditionSwitch",new JournalBox(content.rect.width-212,y,212,62),
                    historyOpen?"回看前情":"本场记录",()=>Guard(()=>
                    {
                        if(token!=detailGeneration || !model.ConditionsOpen)return;
                        historyOpen=!historyOpen;
                        DrawDetails();
                        var next=details.GetComponentsInChildren<UnityEngine.UI.Button>().FirstOrDefault(b=>b.name=="ConditionSwitch");
                        if(next!=null)inputSystem.SetSelectedGameObject(next.gameObject);
                    }));
                DeparturePanel.Align((RectTransform)switcher.transform);
                var heading=Text(content,"ConditionsTitle",new JournalBox(0,y,content.rect.width-240,62),
                    historyOpen?"本场记录":(route?.Title??chapter.Title)+" · 前情",34,Ink,true,TextAnchor.MiddleLeft);
                float height=Mathf.Max(62,JournalTypography.PreferredHeight(heading,content.rect.width-240)+12);
                heading.rectTransform.sizeDelta=new Vector2(heading.rectTransform.sizeDelta.x,height);
                y+=height+20;
                if(!historyOpen)
                {
                    if(route==null)DrawChapterHints(content,ref y,token);
                    else
                    {
                        widgets.Paragraph(content,ref y,"ConditionDate",BeaconDetailText.DateLine(route.DateCaption),26);
                        if(route.Via.Length>0)widgets.Paragraph(content,ref y,"ConditionVia",model.Routes.ViaCaption(route),26);
                        DrawRoutePresets(content,ref y,route,captionVisible:route.Via.Length>0);
                        if(model.AllowedEntryMode==EntryMode.NewRole && !string.IsNullOrEmpty(model.NewRoleIssue))
                            widgets.Paragraph(content,ref y,"NewRoleCondition",BeaconDetailText.Prerequisite(model.NewRoleIssue),26);
                    }
                    PageNotice("");return;
                }
            }
            else widgets.Paragraph(content,ref y,"ConditionsTitle","本场记录",34,true);
            DrawHistory(content,ref y,token);
        }

        private void DrawChapterHints(RectTransform content,ref float y,int token)
        {
            // 用原章正在展示的前情。感情分支沿用人物筛选，不带出另一条线的条件。
            bool any=false;
            foreach(var entry in model.PrimaryDetails)
            {
                var detail=entry;
                if(model.SelectedBranch!=null && !model.SelectedBranch.IncludesDetail(model.Selected.Id,detail.Id))continue;
                string note=BeaconDetailText.CurrentNote(detail,model.ShowSpoilers,Lodging,Farewell,Visit,CampusForge,Journey);
                string when=BeaconDetailText.Timing(detail.TimingNote);
                if(note.Length==0 && when.Length==0)continue;
                any=true;
                TextAction(content,"ConditionDetail",ref y,model.DetailTitle(detail)+"　→",()=>Guard(()=>
                {
                    if(token!=detailGeneration || !model.ConditionsOpen || model.RouteMode ||
                       !model.PrimaryDetails.Contains(detail))return;
                    if(!model.Expanded(detail.Id) && !model.ToggleDetail(detail.Id))return;
                    model.CloseConditions();
                    DrawDetails(focusDetailId:detail.Id);
                    var target=details.GetComponentsInChildren<JournalIndexRow>().FirstOrDefault(row=>row.Key=="detail:"+detail.Id);
                    if(target!=null)inputSystem.SetSelectedGameObject(target.gameObject);
                }));
                if(when.Length>0)widgets.Paragraph(content,ref y,"HintTime",when,24);
                if(note.Length>0)widgets.Paragraph(content,ref y,"HintNote",note,26);
                y+=10;
            }
            if(!any)
            {
                widgets.Paragraph(content,ref y,"ConditionDate",BeaconDetailText.Calendar(model.Selected.TimeLabel)+" · "+model.Selected.Place,26);
                widgets.Paragraph(content,ref y,"ConditionOrigin",model.SelectedBranchContext?.EntryTitle??model.Selected.Landing,26);
            }
        }

        private void DrawHistory(RectTransform content,ref float y,int token)
        {
            var state=observation?.Invoke()??ConditionPanelState.Disconnected;
            if(!state.Available)
            {
                widgets.Paragraph(content,ref y,"ObserverStatus","暂时无法记录。",26);
                PageNotice("");return;
            }
            if(!state.Enabled && state.Status.StartsWith("条件观察已停止",StringComparison.Ordinal))
                widgets.Paragraph(content,ref y,"ObserverStatus","记录中断，剧情照常进行。",24);
            var enable=widgets.Button(content,"ToggleObservation",new JournalBox(0,y,232,68),state.Enabled?"暂停记录":state.Records.Count>0?"继续记录":"开始记录",()=>Guard(()=>
            {if(token!=detailGeneration || !state.Available || toggleObservation==null)return;toggleObservation(!state.Enabled);DrawDetails();}));
            DeparturePanel.Align((RectTransform)enable.transform);
            enable.interactable=state.Available && toggleObservation!=null;
            if(!enable.interactable)Caption(enable).color=palette.Muted;
            if(state.Enabled || state.Records.Count>0)
            {
                var refresh=widgets.Button(content,"RefreshConditions",new JournalBox(250,y,232,68),"刷新记录",()=>Guard(()=>{if(token==detailGeneration){conditionPage=0;DrawDetails();}}));
                DeparturePanel.Align((RectTransform)refresh.transform);
            }
            y+=96;
            if(state.Records.Count==0)
                widgets.Paragraph(content,ref y,"NoObservation",state.Enabled?"尚未遇到剧情判定。":"尚无记录。",26);
            else
            {
                var pages=(state.Records.Count+11)/12;conditionPage=Math.Max(0,Math.Min(conditionPage,pages-1));
                widgets.Paragraph(content,ref y,"RecordCount","最近 "+state.Records.Count+" 条"+(pages>1?" · "+(conditionPage+1)+"/"+pages:""),24);
                foreach(var item in state.Records.Skip(conditionPage*12).Take(12))
                {
                    var record=item;
                    TextAction(content,"Observation",ref y,(expandedCondition==item.Sequence?"－ ":"＋ ")+StoryRecordText.Title(model.Catalog,item,model.ShowSpoilers),()=>Guard(()=>
                    {if(token!=detailGeneration)return;expandedCondition=expandedCondition==record.Sequence?-1:record.Sequence;DrawDetails(true);}));
                    if(expandedCondition!=item.Sequence)continue;
                    if(item.Comparisons.Count==0)widgets.Paragraph(content,ref y,"NoComparison","这回没记下数值。",24);
                    foreach(var comparison in item.Comparisons)widgets.Paragraph(content,ref y,"Comparison",StoryRecordText.Comparison(comparison,model.ShowSpoilers),24);
                    if(item.Truncated)widgets.Paragraph(content,ref y,"Truncated","只记下了前一部分。",24);
                }
                if(conditionPage>0)TextAction(content,"PreviousRecords",ref y,"上一页",()=>Page(-1));
                if(conditionPage<pages-1)TextAction(content,"NextRecords",ref y,"下一页",()=>Page(1));
                void Page(int delta)=>Guard(()=>{if(token!=detailGeneration)return;conditionPage+=delta;expandedCondition=-1;DrawDetails();});
            }
            PageNotice(state.Enabled || state.Records.Count>0?"切换场景后清空记录。":"");
        }
    }
}
