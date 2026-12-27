using System;
using System.Linq;
using System.Collections.Generic;
using MortalStoryMap.NativeJournal;
using UnityEngine;
using UnityEngine.UI;
using Xunji.Product;

namespace Xunji.ProductNative
{
    public sealed partial class NativeBeaconPage
    {
        // 沿用年卷的场景索引。选中行才加载，离开当前预览立即随页释放，不缓存整册立绘。
        private float FinderCover(RectTransform body,StoryHit hit)
        {
            var detail=hit.Item?.Detail;
            if(hit.Branch!=null)
                detail=hit.Chapter.Details.FirstOrDefault(d=>hit.Branch.IncludesDetail(hit.Chapter.Id,d.Id));
            string scene=StorySceneIndex.Find(hit.Route?.Mission??hit.Ending?.Mission)??
                StorySceneIndex.Preview(hit.Route?.Script??detail?.Script,hit.Item?.Matches(JournalFilter.Experienced)==true);
            if(scene==null && hit.Chapter!=null)Landscapes.TryGetValue(hit.Chapter.Id,out scene);
            if(scene==null && hit.Kind==StoryKind.Person)scene="screen_mountain_road";
            float w=body.rect.width,h=scene==null?150:246;
            var art=Block(body,"FindCover",new JournalBox(0,0,w,h),new Color(.27f,.225f,.173f));
            if(scene!=null)
            {
                var loader=art.gameObject.AddComponent<NativePortraitLoader>();
                // 放弃输入法组词、快速换条目时已翻走的预览。
                System.Collections.IEnumerator Show()
                {
                    yield return new WaitForSecondsRealtime(.13f);
                    if(art==null || !art.gameObject.activeInHierarchy)yield break;
                    Landscape(loader,art,scene,w,h);
                    if(hit.Person!=null && RomanceFolder.TryGetValue(hit.Person.Id,out var folder))
                    {
                        string pose=detail!=null && PagePoses.TryGetValue(detail.Script,out var choice) &&
                            choice.StartsWith(folder+"/",StringComparison.Ordinal)?choice:folder+"/normal";
                        // Pose 在父物件里居中，单独的舞台保留右侧取景位置。
                        var stage=JournalWidgets.Box(art,"FindStage",new JournalBox(w*.58f,0,w*.39f,h));
                        stage.SetSiblingIndex(art.Find("Scene")==null?0:1);
                        loader.Request(NativePortraitLoader.Prefix+pose+".png",texture=>
                        {
                            if(texture==null || stage==null || !stage.gameObject.activeInHierarchy)return;
                            var portrait=JournalWidgets.Box(stage,"FindPortrait",new JournalBox(0,0,stage.rect.width,h));
                            var bounds=PortraitBounds.TryGetValue(folder,out var b)?b:new Rect(0,0,1,1);
                            portrait.gameObject.AddComponent<StandingPortrait>().Pose(texture,bounds,stage.rect.width,h*1.44f,false,true,false);
                        });
                    }
                }
                loader.Opening=Show();
            }
            art.gameObject.AddComponent<RectMask2D>();
            var wash=JournalWidgets.Box(art,"Wash",new JournalBox(0,0,w,h)).gameObject.AddComponent<OverviewWash>();
            wash.color=new Color(.09f,.055f,.035f,.97f);wash.raycastTarget=false;
            var seal=Block(art,"FindKind",new JournalBox(32,h-136,150,46),Cinnabar);
            Text(seal,"Kind",new JournalBox(0,0,150,46),hit.Category,26,InkPaper,true,TextAnchor.MiddleCenter);
            string name=hit.Person!=null && hit.Kind!=StoryKind.Person?hit.Person.Name:"";
            Text(art,"FindWho",new JournalBox(202,h-136,252,46),name,29,InkPaper,true,TextAnchor.MiddleLeft);
            int size=Math.Min(44,(int)(w*.62f/Math.Max(1,hit.Title.Length)));
            Text(art,"FindTitle",new JournalBox(32,h-86,w*.68f,70),hit.Title,size,InkPaper,true,TextAnchor.MiddleLeft);
            return h+22;
        }

        // 仍是卷首的一张纸。左栏只翻看，右栏才选去处；离开只带走检索词、筛选及位置。
        private void DrawFinder(BookPlace restore)
        {
            int gen=++shelfGeneration;
            var book=shelfHistory;
            var lookup=book.Index(model);
            if(lookup==null){CloseJournal();return;}
            var scope=restore?.Scope??StoryScope.All;
            var year=restore?.Year??0;
            var important=restore?.Important??false;
            int turn=0;
            const int pageSize=18;
            float left=ShelfLeft,width=ShelfWidth,right=left+width;
            float height=layout.Height-294,listWidth=width*.405f;
            var rootView=shelfRoot;
            var tabs=new Dictionary<StoryScope,Button>();
            var dates=new Dictionary<int,Button>();
            var lines=new Dictionary<StoryHit,Button>();
            StoryHit[] results=Array.Empty<StoryHit>(),matches=Array.Empty<StoryHit>();
            InputField edit=null;
            RectTransform column=null,previewBox=null;
            Button keyOnly=null,earlier=null,later=null;
            Graphic countLabel=null;
            StoryHit current=null;
            RectTransform list=null;
            int preview=0;
            bool Valid()=>gen==shelfGeneration && rootView!=null && rootView==shelfRoot && ShelfValid();
            Block(rootView,"Seal",new JournalBox(left,44,8,52),Cinnabar);
            Text(rootView,"JournalTitle",new JournalBox(left+26,25,270,90),"查找",48,Ink,true,TextAnchor.MiddleLeft);
            edit=BeaconInputs.Create(widgets,rootView,"FindQuery",new JournalBox(left+244,34,width-696,74),
                restore?.Query??"","搜人名、地名、情节或来路",120,false,_=>Guard(()=>{if(Valid())Refresh();}),palette);
            edit.textComponent.fontSize=32;
            Block(rootView,"QueryRule",new JournalBox(left+244,108,width-696,3),InkSoft);
            ShelfButton(rootView,"FindClear",new JournalBox(right-426,34,164,74),"清空",()=>ClearQuery());
            shelfBack=ShelfButton(rootView,"ShelfBack",new JournalBox(right-224,34,224,74),"←  返回",BackJournal);
            Block(rootView,"Rule",new JournalBox(left,130,width,2),CardEdge);
            float x=left;
            void Tab(StoryScope mode,string label,float w)
            {
                tabs[mode]=ShelfButton(rootView,"FindTab"+mode,new JournalBox(x,152,w,64),label,()=>
                {
                    if(scope==mode)return;
                    scope=mode;
                    if(scope!=StoryScope.All && scope!=StoryScope.Chapters)important=false;
                    Refresh();
                });
                JournalActionInk.Leaf(tabs[mode],secondary:true);
                x+=w+10;
            }
            Tab(StoryScope.All,"全册",136);
            Tab(StoryScope.Chapters,"篇章",136);
            Tab(StoryScope.People,"人物",136);
            Tab(StoryScope.Routes,"来路",136);
            Tab(StoryScope.Endings,"结局（剧透）",218);
            keyOnly=ShelfButton(rootView,"FindKey",new JournalBox(x+4,152,156,64),"关键篇章",()=>
            {important=!important;Refresh();});
            JournalActionInk.Leaf(keyOnly,secondary:true);
            JournalActionInk.Leaf(shelfBack,secondary:true);
            var years=new[]{0}.Concat(OverviewYears()).ToArray();
            float dateWidth=Math.Min(148,(right-x-202)/years.Length);
            x=right-dateWidth*years.Length;
            foreach(int number in years)
            {
                int y=number;
                dates[y]=ShelfButton(rootView,"FindYear"+y,new JournalBox(x+6,152,dateWidth-6,64),
                    y==0?"历年":"第"+Numeral(y)+"年",()=>{if(year!=y){year=y;Refresh();}});
                JournalActionInk.Leaf(dates[y],secondary:true);
                x+=dateWidth;
            }
            Block(rootView,"Divider",new JournalBox(left+listWidth+23,250,2,height),CardEdge);
            column=JournalWidgets.Box(rootView,"FindColumn",new JournalBox(left,246,listWidth,height-86));
            previewBox=JournalWidgets.Box(rootView,"FindPreview",new JournalBox(left+listWidth+52,246,width-listWidth-52,height));
            countLabel=Text(rootView,"FindCount",new JournalBox(left,layout.Height-120,listWidth-356,68),"",27,InkSoft,false,TextAnchor.MiddleLeft);
            earlier=ShelfButton(rootView,"FindPrevious",new JournalBox(left+listWidth-346,layout.Height-120,168,68),"← 上一页",()=>Move(-1));
            later=ShelfButton(rootView,"FindNext",new JournalBox(left+listWidth-168,layout.Height-120,168,68),"下一页 →",()=>Move(1));
            Refresh(restore?.Focus,restore?.Scroll??0);
            if(current!=null && restore!=null)
            {
                if(current.Key==restore.Focus)RestoreArticle(previewBox,"FindArticle",restore.ArticleScroll);
                inputSystem.SetSelectedGameObject(lines[current].gameObject);
            }
            else inputSystem.SetSelectedGameObject(tabs[scope].gameObject);

            void ClearQuery(string value="")
            {
                scope=StoryScope.All;year=0;important=false;
                edit.SetTextWithoutNotify(value);Refresh();
                inputSystem.SetSelectedGameObject(value.Length>0 && current!=null?lines[current].gameObject:edit.gameObject);
            }
            void Refresh(string restoreId=null,float offset=0)
            {
                foreach(var tab in tabs)tab.Value.GetComponent<JournalButtonFx>().SetCurrent(tab.Key==scope);
                foreach(var d in dates)d.Value.GetComponent<JournalButtonFx>().SetCurrent(d.Key==year);
                keyOnly.gameObject.SetActive(scope==StoryScope.All || scope==StoryScope.Chapters);
                keyOnly.GetComponent<JournalButtonFx>().SetCurrent(important);
                matches=lookup.Find(edit.text,scope,year,important);
                // 同一个因缘节点只占一行；右栏列出此次命中的所有篇章。
                results=matches.GroupBy(h=>h.Branch?.Id??h.Key).Select(group=>group.First()).ToArray();
                int i=restoreId==null?0:Math.Max(0,Array.FindIndex(results,h=>h.Key==restoreId));
                turn=i/pageSize;
                DrawRows(i,offset);
            }
            void Move(int delta)
            {
                int next=turn+delta;
                if(next<0 || next*pageSize>=results.Length)return;
                turn=next;DrawRows(turn*pageSize,0);
                inputSystem.SetSelectedGameObject(lines[current].gameObject);
            }
            void DrawRows(int selected,float offset)
            {
                int stamp=++sectionGeneration;
                Clear(column);lines.Clear();
                int pages=(results.Length+pageSize-1)/pageSize;
                earlier.gameObject.SetActive(pages>1);later.gameObject.SetActive(pages>1);
                earlier.interactable=turn>0;later.interactable=turn+1<pages;
                JournalTypography.Set(countLabel,results.Length+" 条"+(pages>1?"　"+(turn+1)+" / "+pages:""));
                float h=column.rect.height;
                list=widgets.Scroll(column,"FindResults",new JournalBox(0,0,listWidth,h),h);
                float y=0,w=list.rect.width;
                current=results.Length==0?null:results[selected];
                foreach(var hit in results.Skip(turn*pageSize).Take(pageSize))
                {
                    var row=ShelfButton(list,"FindHit_"+lines.Count,new JournalBox(0,y,w,98),hit.Title,()=>
                    {
                        if(stamp!=sectionGeneration || hit==current)return;
                        lines[current].GetComponent<JournalButtonFx>().SetCurrent(false);
                        current=hit;lines[hit].GetComponent<JournalButtonFx>().SetCurrent(true);
                        ShowHit();
                    },hit==current);
                    lines.Add(hit,row);
                    row.gameObject.AddComponent<JournalIndexRow>().Key=hit.Key;
                    var title=(Text)Caption(row);
                    title.alignment=TextAnchor.MiddleLeft;title.fontSize=32;
                    string secondary=hit.Category+(hit.Where.Length>0?"　"+hit.Where:"");
                    var sub=Text(row.transform,"FindContext",new JournalBox(22,52,w-44,42),secondary,
                        26,InkSoft,false,TextAnchor.MiddleLeft);
                    float top=Math.Max(50,JournalTypography.PreferredHeight(title,w-44)+6);
                    float bottom=Math.Max(40,JournalTypography.PreferredHeight(sub,w-44)+6);
                    float rowHeight=top+bottom+12;
                    Place(row.transform,new JournalBox(0,y,w,rowHeight));
                    Place(row.transform.Find("Ink"),new JournalBox(0,0,w,rowHeight));
                    Place(title.transform,new JournalBox(22,3,w-44,top));
                    Place(sub.transform,new JournalBox(22,top+2,w-44,bottom));
                    var fx=row.GetComponent<JournalButtonFx>();fx.SetAside(sub);
                    fx.IndexMark=Block(row.transform,"IndexMark",new JournalBox(2,9,6,rowHeight-18),Cinnabar).gameObject;
                    fx.SetCurrent(hit==current);
                    y+=rowHeight+8;
                }
                if(current==null)
                    widgets.Paragraph(list,ref y,"FindEmpty","没找到相符的条目",32,true);
                Fit(list,h,y);
                list.anchoredPosition=new Vector2(0,Mathf.Clamp(offset,0,Math.Max(0,y-h)));
                if(y>h)list.gameObject.AddComponent<BookScroll>().Bind(list,h);
                ShowHit();
            }
            void ShowHit()
            {
                int ticket=++preview;
                Clear(previewBox);
                float h=previewBox.rect.height;
                var body=widgets.Scroll(previewBox,"FindArticle",new JournalBox(0,0,previewBox.rect.width,h),h);
                var hit=current;
                float y=0;
                bool Live()=>ticket==preview && hit==current && Valid();
                void Say(string label,string text,int size=28,bool bold=false)
                {
                    if(!string.IsNullOrWhiteSpace(text))widgets.Paragraph(body,ref y,label,text,size,bold);
                }
                void ActionRow(string key,string label,Action go)
                {
                    if(key is "FindOpen" or "FindBranch" or "FindReading" or "FindRoute" or "FindEndingHint" or "FindLocate")
                    {
                        bool main=key!="FindLocate" || body.Find("FindStart")==null;
                        float width=Math.Max(306,Math.Min(body.rect.width,32*label.Length+122));
                        var button=ShelfButton(body,key,new JournalBox(0,y+4,width,74),label+"  →",()=>{if(Live())go();});
                        JournalActionInk.Leaf(button,main:main,secondary:!main);
                        button.gameObject.AddComponent<JournalIndexRow>().Key=key;
                        y+=96;
                        return;
                    }
                    var row=TextAction(body,key,ref y,label,()=>Guard(()=>{if(Live())go();}),66);
                    row.gameObject.AddComponent<JournalIndexRow>().Key=key;
                    var r=(RectTransform)row.transform;
                    var arrow=Text(r,"Turn",new JournalBox(r.rect.width-62,0,48,r.rect.height),"→",32,Cinnabar,true,TextAnchor.MiddleCenter);
                    row.GetComponent<JournalButtonFx>().SetAside(arrow);
                }
                void Finish(bool ok,string person=null,string detail=null,string focus=null)
                {
                    if(!ok){Refresh(hit.Key,list.anchoredPosition.y);return;}
                    if(edit.isFocused)edit.DeactivateInputField();
                    model.ForgetPageHistory();
                    LeaveBook(new BookPlace{View=BookView.Search,Scope=scope,Query=edit.text,Year=year,Important=important,
                        Focus=hit.Key,Scroll=list.anchoredPosition.y,ArticleScroll=body.anchoredPosition.y,Person=person,Detail=detail},focus);
                }
                if(hit==null)
                {
                    var alternatives=lookup.Suggestions(edit.text);
                    if(scope!=StoryScope.Endings && lookup.Find(edit.text,StoryScope.Endings,year,false).Length>0 && !string.IsNullOrWhiteSpace(edit.text))
                        ActionRow("FindEndingHint","查看结局线索（剧透）",()=>{scope=StoryScope.Endings;important=false;Refresh();inputSystem.SetSelectedGameObject(tabs[scope].gameObject);});
                    if(alternatives.Length>0)Say("FindShorter","换个词试试",34,true);
                    foreach(var word in alternatives)ActionRow("FindRetry",word,()=>ClearQuery(word));
                    if(scope!=StoryScope.All || year!=0 || important)
                        ActionRow("FindWiden","在全册查找",()=>ClearQuery(edit.text));
                    ActionRow("FindReset","清空查找",()=>ClearQuery());
                }
                else
                {
                    string date=BeaconDetailText.Calendar(hit.When);
                    y=FinderCover(body,hit);
                    string sub=hit.Chapter?.Title;
                    string small=string.Join("　",new[]{sub==hit.Title?"":sub,date}.Where(v=>!string.IsNullOrEmpty(v)));
                    Say("FindDate",small,27,true);
                    if(hit.Kind==StoryKind.Chapter)
                    {
                        Say("FindPlace",hit.Chapter.Place);
                        Say("FindBrief",hit.Chapter.Summary);
                        var starts=MenuEntryRegistry.Current.RoutesFor(hit.Chapter.Id);
                        Say("FindEntry",starts.Count>0?"本篇有 "+starts.Count+" 条来路":MenuEntryRegistry.Current.UnavailableReason(hit.Chapter.Id));
                        ActionRow("FindOpen","翻开本篇",()=>
                        {
                            if(!lookup.Open(hit))return;
                            chapterKey=hit.Chapter.Id;chapterTab=ChapterTab.Front;
                            Finish(true);
                        });
                    }
                    else if(hit.Kind==StoryKind.Person)
                    {
                        var chapters=book.ChaptersFor(model,hit.Person.Id).Where(c=>StoryJournal.PortraitLink(model,hit.Person.Id,c.Chapter.Id));
                        Say("FindMode",hit.Person.Pending?"人物见闻":"相关篇章",28,true);
                        foreach(var row in chapters)
                        {
                            var c=row.Chapter;
                            ActionRow("FindPerson",c.Title+"　"+BeaconDetailText.Calendar(c.TimeLabel),
                                ()=>Finish(book.OpenCharacterChapter(model,hit.Person.Id,c.Id),hit.Person.Id));
                        }
                    }
                    else if(hit.Kind==StoryKind.Reading)
                    {
                        Say("FindBrief",hit.Reading.Synopsis?.Brief);
                        Say("FindMode","共通见闻，不能单独动身。");
                        ActionRow("FindReading","翻到这则见闻",()=>Finish(lookup.Open(hit),hit.Person.Id,hit.Item.Detail.Id));
                    }
                    else if(hit.Kind==StoryKind.Branch)
                    {
                        if(hit.Entry!=null)
                        {
                            Say("FindOrigin","从「"+hit.Entry.EntryTitle+"」起",32,true);
                            var scene=hit.Chapter.Details.FirstOrDefault(d=>hit.Branch.IncludesDetail(hit.Chapter.Id,d.Id));
                            Say("FindBrief",scene?.Synopsis?.Brief,ReadingSize(28));
                            Say("FindMode",model.AllowedEntryMode==EntryMode.NewRole?PageNoticePolicy.SavedStart(CanReadAtTitle):hit.Entry.HasOptionalPremise?"沿用本局，或调整前情。":"沿用本局。");
                        }
                        else Say("FindMode","在本篇中查看相关片段与起点。");
                        ActionRow("FindBranch",hit.Entry!=null?(model.AllowedEntryMode==EntryMode.NewRole?(CanReadAtTitle?"查看前情":"查看条件与起点"):"核对前情"):"查看这段因缘",()=>Finish(lookup.Open(hit)));
                        foreach(var related in matches.Where(r=>r.Branch==hit.Branch && r!=hit))
                            ActionRow("FindRelated","另见 · "+related.Chapter.Title,()=>Finish(lookup.Open(related)));
                    }
                    else if(hit.Route!=null)
                    {
                        Say("FindVia",hit.Via,30,true);
                        string conditions=hit.Route.Note;
                        string standard=hit.Route.Via.Length>0?"从「"+hit.Route.ViaTitle+"」来。":
                            hit.Route.Mission=="M0001"?"从故事开端进入。":"从本段起。";
                        if(conditions!=standard+"故事时点："+hit.Route.TimeLabel+"。" &&
                            conditions.StartsWith("按原作时序，",StringComparison.Ordinal))
                            Say("FindTiming",conditions.Substring("按原作时序，".Length),ReadingSize(27));
                        string why=model.AllowedEntryMode==EntryMode.NewRole?hit.Route.NewRoleUnavailable:null;
                        var state=executionState?.Invoke(hit.Route.Id);
                        if(string.IsNullOrEmpty(why) && state!=null && !state.CanEnter && model.AllowedEntryMode!=EntryMode.NewRole)
                            why=state.Message;
                        Say("FindCondition",string.IsNullOrEmpty(why)?(model.AllowedEntryMode==EntryMode.NewRole?
                            (CanReadAtTitle?"可新建人物。沿用本局须先读档。":"可新建人物。"):"动身前核对本局条件。"):BeaconDetailText.Prerequisite(why));
                        ActionRow("FindRoute","查看来路",()=>Finish(lookup.Open(hit)));
                    }
                    else if(hit.Ending!=null)
                    {
                        Say("FindNode","相关主线 · "+hit.Ending.Title,32,true);
                        Say("FindMode","结局随原版选择而定，只能从前情走起。");
                        foreach(var route in book.TimelineStarts(model,hit.Ending.Mission))
                            ActionRow("FindLead",route.Title+"　"+model.Routes.ViaCaption(route),
                                ()=>Finish(book.SelectTimeline(model,hit.Ending.Mission,route.Id)));
                    }
                    else
                    {
                        var row=hit.Item;
                        Say("FindHistory",JourneyLabels.For(row),26,true);
                        Say("FindBrief",row.Detail.Synopsis?.Brief,ReadingSize(28));
                        if(row.Location!=JournalLocation.None)
                        {
                            Say("FindPlace","须亲往"+row.DeparturePlace,32,true);
                            if(row.Opportunity!=JournalOpportunity.Unknown)Say("FindCondition",row.LocationHint);
                        }
                        else
                        {
                            var note=BeaconDetailText.DepartureHint(row.Detail,false,Lodging,Farewell,Visit,CampusForge,Journey);
                            Say("FindCondition",note,ReadingSize(26));
                            var paths=book.Paths(model,row);
                            var shared=JournalPath.SharedOrigin(model,paths);
                            Say("FindOrigin",shared,30,true);
                            foreach(var path in paths)
                                ActionRow("FindStart",path.ChoiceLabel(model,paths,shared),()=>Finish(book.SelectPath(model,path)));
                            if(paths.Count==0)
                            {
                                var hint=book.SavedStartHint(model,row,paths,canRead:CanReadAtTitle);
                                Say("FindMode",hint.Length>0?hint:"本段未设独立起点。");
                            }
                        }
                        ActionRow("FindLocate","查看本篇片段",()=>Finish(lookup.Open(hit),focus:row.Detail.Id));
                    }
                }
                Fit(body,h,y);
                if(y>h)body.gameObject.AddComponent<BookScroll>().Bind(body,h);
            }
        }
    }
}
