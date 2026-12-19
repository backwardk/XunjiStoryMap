using System;
using System.Linq;
using MortalStoryMap.NativeJournal;
using UnityEngine;
using UnityEngine.UI;
using Xunji.Product;
namespace Xunji.ProductNative
{
    public sealed partial class NativeBeaconPage
    {
        private Button majorTab,romanceTab,routeTab,characterButton;
        private bool characterPicker;
        private void CreateCategories()
        {
            majorTab=widgets.Button(root,"MajorEvents",geometry.MajorTab,InkOverviewEnabled?"搜篇章":"大事件",()=>Guard(()=>Browse(false)));
            romanceTab=widgets.Button(root,"Romance",geometry.RomanceTab,"感情线",()=>Guard(()=>Browse(true)));
            routeTab=widgets.Button(root,"MainRoute",geometry.RouteTab,InkOverviewEnabled?"搜主线":"主线",()=>Guard(BrowseRoutes));
            foreach(var tab in new[]{majorTab,romanceTab,routeTab})Compact(tab);
            characterButton=widgets.Button(root,"RomanceCharacter",geometry.Categories(true).Character,"",()=>Guard(()=>
            {if(model.Draft!=null || !model.RomanceMode)return;characterPicker=!characterPicker;yearPicker=false;DrawIndex();}));
            PositionCategories();
        }
        private void Browse(bool romance,string characterId="")
        {
            if(model.Browse(romance,characterId))RefreshBrowser();
        }
        private void RefreshBrowser(string focusDetailId=null,bool revealSelected=false)
        {
            search.SetTextWithoutNotify(model.Query);yearPicker=false;characterPicker=false;branchPicker=false;
            PositionCategories();DrawIndex(revealSelected:revealSelected || focusDetailId!=null);DrawDetails(focusDetailId:focusDetailId);
        }
        // 三个分类挤在一行，标签收窄字号并居中，不让“大事件”“感情线”折成两行。
        private static void Compact(Button tab)
        {
            var caption=(RectTransform)tab.transform.Find("Caption");
            caption.anchoredPosition=new Vector2(4,caption.anchoredPosition.y);caption.sizeDelta=new Vector2(((RectTransform)tab.transform).sizeDelta.x-8,caption.sizeDelta.y);
            if(caption.GetComponent<Text>() is Text text){text.fontSize=24;text.alignment=TextAnchor.UpperCenter;text.horizontalOverflow=HorizontalWrapMode.Overflow;}
        }
        private void PositionCategories()
        {
            // 角色选择只在感情线显示；不占用大事件模式的常驻空间。位置统一取自 BeaconPageGeometry（与离线几何检查同一份）。
            var column=geometry.Categories(model.RomanceMode);
            if(search.placeholder is Text hint)hint.text=model.ShowRouteIndex?"搜主线、来路":"搜篇名、人物、地点";
            Place(search.transform,column.Search);Place(yearButton.transform,column.Year);Place(criticalButton.transform,column.Critical);
            Place(chartButton.transform,column.RouteChart);Place(count.transform,column.Count);Place(index,column.Index);
            characterButton.gameObject.SetActive(!InkOverviewEnabled && column.CharacterVisible);
            if(InkOverviewEnabled)
            {
                Place(majorTab.transform,new JournalBox(110,222,164,56));
                Place(routeTab.transform,new JournalBox(286,222,164,56));
                foreach(var button in new[]{majorTab,routeTab,yearButton,criticalButton})
                {
                    JournalWidgets.Stretch((RectTransform)button.transform.Find("Ink"));
                    DeparturePanel.Align((RectTransform)button.transform);
                }
                if(PersonIndex)
                {
                    Place(count.transform,new JournalBox(110,222,340,48));
                    Place(index,new JournalBox(110,280,340,layout.Height-492));
                }
                else if(model.ShowRouteIndex)Place(yearButton.transform,new JournalBox(110,350,340,56));
            }
        }
        private static void Place(Transform target,JournalBox box)
        {var rect=(RectTransform)target;rect.anchoredPosition=new Vector2(box.X,-box.Y);rect.sizeDelta=new Vector2(box.Width,box.Height);}
        private void RefreshCategories(bool browsing)
        {
            majorTab.gameObject.SetActive(SearchIndex);
            romanceTab.gameObject.SetActive(!InkOverviewEnabled);
            majorTab.interactable=browsing;romanceTab.interactable=browsing && model.Catalog.Romance.Characters.Count>0;
            characterButton.interactable=browsing;
            majorTab.GetComponent<JournalButtonFx>().SetCurrent(!model.RomanceMode && !model.ShowRouteIndex);
            routeTab.gameObject.SetActive(SearchIndex && model.RoutesAvailable);routeTab.interactable=browsing;routeTab.GetComponent<JournalButtonFx>().SetCurrent(model.ShowRouteIndex);
            romanceTab.GetComponent<JournalButtonFx>().SetCurrent(model.RomanceMode);
            var character=model.Character;
            JournalTypography.Set(Caption(characterButton),(character?.Name??"全部感情线"));
        }
        private void DrawCharacters(RectTransform content,ref float y,int token)
        {
            JournalTypography.Set(count,"选择角色");
            Add("","全部感情线",false,ref y);
            // 待核定人物仅在已有共通片段可查时出现，不把它计为已接通的感情线。
            foreach(var character in model.Catalog.Romance.Characters.Where(c=>!c.Pending || model.HasReadings(c.Id)))Add(character.Id,character.Name,character.Pending,ref y);
            void Add(string id,string name,bool pending,ref float row)
            {
                var total=pending?model.ReadingsFor(id).Length:model.Catalog.Events.Count(e=>model.Catalog.Romance.Contains(e.Id,id));
                var button=TextAction(content,"Character",ref row,name+" · "+total+(pending?"段见闻":"个事件"),()=>Guard(()=>
                {if(token==indexGeneration)Browse(true,id);}));
                button.GetComponent<JournalButtonFx>().SetCurrent(model.CharacterId==id);button.interactable=model.Draft==null;
            }
        }
        private bool DrawPendingCharacter(RectTransform content,ref float y)
        {
            var character=model.Character;if(character==null || !character.Pending || model.ReadingMode)return false;
            var token=detailGeneration;
            widgets.Paragraph(content,ref y,"PendingCharacter",character.Name+" · 感情线待补全",36,true);
            widgets.Paragraph(content,ref y,"PendingExplanation",character.CoverageNote,26);
            TextAction(content,"ReturnIndexedRomance",ref y,"返回感情线",()=>Guard(()=>{if(token==detailGeneration)Browse(true);}));
            PageNotice("");return true;
        }
        private RomanceLink[] EventLinks()=>model.Selected==null?new RomanceLink[0]:model.Catalog.Romance.ForEvent(model.Selected.Id,model.RomanceMode?model.CharacterId:"");
        private bool IsCurrentCharacter(RomanceLink link)=>model.RomanceMode && model.CharacterId==link.Character.Id;
        private void DrawRomanceLinks(RectTransform content,ref float y)
        {
            var links=EventLinks();if(links.Length==0)return;var token=detailGeneration;
            var choices=links.Where(l=>!IsCurrentCharacter(l) && l.CanShowName(model.ShowSpoilers)).ToArray();
            if(choices.Length>0)widgets.Paragraph(content,ref y,"RomanceHeading","关联感情线",24);
            // 最多三列，后续即使增角色也保持可读宽度，不把所有标签挤在一行。
            for(int start=0;start<choices.Length;start+=3)
            {
                int size=Math.Min(3,choices.Length-start);float width=(content.rect.width-12*(size-1))/size;
                for(int col=0;col<size;col++)
                {
                    var link=choices[start+col];
                    Button person=null;
                    person=widgets.Button(content,"RelatedCharacter",new JournalBox(col*(width+12),y,width,56),link.Character.Name,()=>Guard(()=>
                    {
                        if(token!=detailGeneration)return;
                        FollowLink(person,link.Character.Name,()=>model.OpenRelatedCharacter(link.Character.Id),null);
                    }));
                }
                y+=68;
            }
            if(model.RomanceMode)
            {
                foreach(var link in links)
                {
                    var note=link.Note;
                    if(note.Length>0)widgets.Paragraph(content,ref y,"RelationNote",note,24);
                }
                PageLink(content,"ReturnMajor",ref y,"查看本篇",token,()=>model.Browse(false,keepEventBranch:true),model.BranchFocusDetailId);
            }
            else if(model.SelectedBranch!=null)
                TextAction(content,"ClearLinkedBranch",ref y,model.SelectedBranch.Title+"  ×",()=>Guard(()=>{if(token==detailGeneration)Browse(false);}));
        }
        private void DrawRomanceEvidence(RectTransform content,ref float y,BeaconDetail detail,RomanceLink[] links)
        {
            if(links.Length==0)return;
            var names=links.Where(l=>!IsCurrentCharacter(l) && l.Character.Id!=model.SelectedBranch?.CharacterId).Select(l=>l.Character.Name).ToArray();
            if(names.Length>0)widgets.Paragraph(content,ref y,"RelatedNames","此间人物 · "+string.Join("、",names),24,true);
            if(!model.ShowSpoilers)return;
            foreach(var evidence in links.SelectMany(l=>l.Evidence).Where(e=>e.Detail==detail).GroupBy(e=>e.TextKey).Select(g=>g.First()))
                widgets.Paragraph(content,ref y,"RelationEvidence",evidence.DisplayText,24);
        }
    }
}
