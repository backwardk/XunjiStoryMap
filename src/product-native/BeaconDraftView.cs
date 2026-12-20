using System;
using System.Collections.Generic;
using System.Linq;
using MortalStoryMap.NativeJournal;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Xunji.Product;
namespace Xunji.ProductNative
{
    public sealed partial class NativeBeaconPage
    {
        private bool reviewing;
        private readonly HashSet<string> groups=new HashSet<string>();
        private readonly Dictionary<string,InputField> fields=new Dictionary<string,InputField>();
        private void OpenDraft(EntryMode mode)=>Guard(()=>
        {if(model.Preview(mode)){reviewing=false;premiseExpanded=false;groups.Clear();DrawIndex(keepScroll:true);DrawDetails();}});
        private void DrawDraft(RectTransform content,ref float y)
        {
            fields.Clear();var draft=model.Draft;var token=detailGeneration;
            if(draft.Mode==EntryMode.CurrentWorld && executionState!=null){DrawExecutionReview(content,ref y,token);return;}
            string heading=reviewing?"核对人物设定":draft.Mode==EntryMode.NewRole?"人物设定":"进入预览";
            var target=model.RouteMode?model.SelectedRoute.Title:model.Selected.Title;
            widgets.Paragraph(content,ref y,"PreviewTitle",RoleSheet?target:target+" · "+heading,34,true);
            if(reviewing){DrawDraftReview(content,ref y,draft,token);return;}
            if(!draft.ModeLocked)
            {
                TextAction(content,"UseCurrent",ref y,(draft.Mode==EntryMode.CurrentWorld?"已选 · ":"")+"沿用当前人物与江湖状况",()=>ChangeMode(EntryMode.CurrentWorld));
                TextAction(content,"UseNew",ref y,(draft.Mode==EntryMode.NewRole?"已选 · ":"")+"新建人物并设定",()=>ChangeMode(EntryMode.NewRole));
            }
            void ChangeMode(EntryMode mode)=>Guard(()=>{if(token!=detailGeneration || model.Draft!=draft)return;draft.SetMode(mode);DrawDetails();});
            if(draft.Mode==EntryMode.NewRole)
            {
                var difficulty=widgets.Button(content,"Difficulty",new JournalBox(0,y,270,68),"难度："+(draft.HardMode?"困难":"普通"),()=>Guard(()=>
                {if(token!=detailGeneration || model.Draft!=draft)return;draft.SetHardMode(!draft.HardMode);DrawDetails(true);}));
                DeparturePanel.Align((RectTransform)difficulty.transform);
                var hint=(Text)widgets.Label(content,"Bounds",new JournalBox(302,y,content.rect.width-302,68),"留空沿用初值。",RoleSheet?28:25);
                hint.alignment=TextAnchor.MiddleLeft;
                y+=94;
                if(newCharacter!=null && model.SelectedBranchContext==null &&
                    newCharacter.AvailableSlot(model.SelectedId,out var slotReason)==null)
                    widgets.Paragraph(content,ref y,"Unavailable",slotReason,24);
                foreach(var group in CharacterDraft.Fields.GroupBy(f=>f.Group))
                {
                    var name=group.Key;
                    var groupButton=TextAction(content,"Group",ref y,(groups.Contains(name)?"－ ":"＋ ")+name,()=>Guard(()=>
                    {if(token!=detailGeneration || model.Draft!=draft)return;if(!groups.Add(name))groups.Remove(name);DrawDetails(true);}));
                    ((Text)Caption(groupButton)).alignment=TextAnchor.MiddleLeft;
                    if(RoleSheet)((Text)Caption(groupButton)).fontSize=29;
                    groupButton.gameObject.AddComponent<JournalIndexRow>().Key=name;
                    if(!groups.Contains(name))continue;
                    var columns=group.ToArray();float width=(content.rect.width-28)/2;
                    for(int i=0;i<columns.Length;i++)
                    {
                        var field=columns[i];float x=(i%2)*(width+28);float row=y+(i/2)*78;
                        var label=(Text)widgets.Label(content,"FieldLabel",new JournalBox(x+22,row,120,60),field.Label,27);
                        label.alignment=TextAnchor.MiddleLeft;
                        fields[field.Key]=BeaconInputs.Create(widgets,content,"Field_"+field.Key,new JournalBox(x+148,row,width-172,60),draft.Get(field.Key),"原值",32,true,
                            text=>{if(!disposed && token==detailGeneration && model.Draft==draft)draft.Set(field.Key,text);},palette);
                        fields[field.Key].gameObject.AddComponent<JournalIndexRow>().Key=field.Key;
                    }
                    y+=(columns.Length+1)/2*78+8;
                }
            }
            if(RoleSheet)RoleAction(content,"Review",ref y,"核对设定 →",()=>Guard(()=>ReviewDraft(draft,token)));
            else
            {
                var review=widgets.Button(content,"Review",new JournalBox(0,y+14,302,72),"核对人物设定",()=>Guard(()=>ReviewDraft(draft,token)));
                DeparturePanel.Align((RectTransform)review.transform);
                y+=102;
            }
            Notice("");
        }
        private Button RoleAction(RectTransform content,string key,ref float y,string title,Action click)
        {
            const float w=352;
            var action=widgets.Button(content,key,new JournalBox(content.rect.width-w,y+14,w,72),title,click);
            DeparturePanel.Align((RectTransform)action.transform);
            JournalActionInk.Leaf(action,main:true);
            y+=94;
            return action;
        }
        private void ReviewDraft(CharacterDraft draft,int token)
        {
            if(token!=detailGeneration || model.Draft!=draft)return;
            var values=draft.Review(out var error);
            var invalidKey=draft.InvalidKey;
            if(values!=null && newCharacter!=null && draft.Mode==EntryMode.NewRole)error=newCharacter.SettingsIssue(values,out invalidKey);
            if(values==null || !string.IsNullOrEmpty(error))
            {
                var invalid=CharacterDraft.Fields.FirstOrDefault(f=>f.Key==invalidKey);
                if(invalid!=null)groups.Add(invalid.Group);DrawDetails();Notice(error);
                if(invalidKey!=null && fields.TryGetValue(invalidKey,out var input))
                {
                    var scroll=details.GetComponentInChildren<ScrollRect>();var rect=(RectTransform)input.transform;
                    scroll.content.anchoredPosition=new Vector2(0,Math.Max(0,Math.Min(-rect.anchoredPosition.y-50,scroll.content.rect.height-details.rect.height)));
                    EventSystem.current.SetSelectedGameObject(input.gameObject);input.ActivateInputField();
                }
                return;
            }
            Notice("");reviewing=true;DrawDetails();
        }
        private void DrawDraftReview(RectTransform content,ref float y,CharacterDraft draft,int token)
        {
            var values=draft.Review(out var error);if(values==null){reviewing=false;Notice(error);return;}
            widgets.Paragraph(content,ref y,"Mode",draft.Mode==EntryMode.CurrentWorld?"沿用当前人物与江湖状况":"新建人物 · "+(draft.HardMode?"困难":"普通"),28,true);
            if(draft.Mode==EntryMode.NewRole)
            {
                foreach(var field in CharacterDraft.Fields.Where(f=>values.ContainsKey(f.Key)))widgets.Paragraph(content,ref y,"Configured",field.Label+"："+values[field.Key],ReadingSize(26));
                if(values.Count==0)widgets.Paragraph(content,ref y,"Unchanged","沿用初值",ReadingSize(24));
            }
            if(model.RouteMode)DrawRoutePresets(content,ref y,model.SelectedRoute);
            else widgets.Paragraph(content,ref y,"Landing",model.Selected.Landing,ReadingSize(24));
            if(newCharacter!=null && draft.Mode==EntryMode.NewRole)
            {
                string id=model.SelectedId;
                string reason="这段人物前情须从已有存档进入。";
                string slot=model.SelectedBranchContext==null?newCharacter.AvailableSlot(id,out reason):null;
                if(slot!=null)
                {
                    Action start=()=>Guard(()=>
                    {
                        if(disposed || token!=detailGeneration || model.Draft!=draft || model.SelectedId!=id)return;
                        try{newCharacter.Begin(id,slot,draft.HardMode,values);}
                        catch(InvalidOperationException e)
                        {
                            // 核对期间空档可能已被占用。撤掉旧确认，保留输入，不能替玩家改选下一格。
                            reviewing=false;DrawDetails();Notice(e.Message);return;
                        }
                        Dispose();
                    });
                    string caption="由空档 "+slot+" 启程";
                    if(RoleSheet)RoleAction(content,"StartNewRole",ref y,caption,start);
                    else ((Text)Caption(TextAction(content,"StartNewRole",ref y,caption,start))).alignment=TextAnchor.MiddleLeft;
                }
                else widgets.Paragraph(content,ref y,"Unavailable",reason,24);
                var revise=widgets.Button(RoleSheet?details:content,"Revise",
                    RoleSheet?new JournalBox(details.rect.width-242,-85,242,60):new JournalBox(0,y+8,226,66),RoleSheet?"← 返回修改":"返回修改",()=>Guard(()=>{if(token==detailGeneration && model.Draft==draft){reviewing=false;DrawDetails();}}));
                DeparturePanel.Align((RectTransform)revise.transform);
                if(RoleSheet)JournalActionInk.Leaf(revise,secondary:true);
                else y+=90;
                return;
            }
            var execute=TextAction(content,"ExecuteUnavailable",ref y,ExecutionAvailability.Caption,()=>{});execute.interactable=false;
            Caption(execute).color=palette.Muted;
            TextAction(content,"Revise",ref y,"返回修改",()=>Guard(()=>{if(token==detailGeneration && model.Draft==draft){reviewing=false;DrawDetails();}}));
            widgets.Paragraph(content,ref y,"ExecutionBoundary",ExecutionAvailability.Explanation,24);
            Notice("");
        }
    }
}
