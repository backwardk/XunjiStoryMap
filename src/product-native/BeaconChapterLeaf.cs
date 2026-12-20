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
        // 篇章只给一个阅读重心。翻阅、换路和查看人物均不生成进入请求。
        private enum ChapterTab { Front, Parts, Routes, People }
        private ChapterTab chapterTab;
        private string chapterKey;
        private Button chapterPrimary;
        public bool EmptyLibrary { private get; set; }
        public Action OpenTitleSlots { private get; set; }
        private bool OnChapter=>chapterKey!=null && model.SelectedId==chapterKey && SinglePage && !model.RouteMode &&
            !model.RomanceMode && model.SelectedBranch==null && !model.ConditionsOpen && model.Draft==null &&
            !model.CanReturnToPage && personLeaf==null && !returnReview;

        private float LeafFrame(float width,float height,string title,string backTitle,Button close)
        {
            float x=(layout.Width-width)/2,y=(layout.Height-height)/2;
            Place(root.Find("PlainSurface"),new JournalBox(x-44,y-40,width+88,height+80));
            Place(root.Find("Margin"),new JournalBox(x,y+6,6,48));
            Place(close.transform,new JournalBox(x+width-228,y-4,228,68));
            JournalActionInk.Leaf(close,secondary:true);
            JournalTypography.Set(Caption(close),"←  "+backTitle);
            JournalWidgets.Stretch((RectTransform)close.transform.Find("Ink"));
            Place(details,new JournalBox(x,y,width,height));
            float sectionX=LeafHeading(details,title,width);
            Block(details,"HeaderRule",new JournalBox(0,86,width,2),new Color(.37f,.24f,.12f,.66f));
            Block(details,"HeaderSeal",new JournalBox(0,82,10,10),Cinnabar).localRotation=Quaternion.Euler(0,0,45);
            Block(details,"FooterRule",new JournalBox(0,height-96,width,2),new Color(.45f,.34f,.24f,.52f));
            return sectionX;
        }

        private void ChapterToolbar()
        {
            bool front=chapterTab==ChapterTab.Front;
            bool choose=model.HasEventRouteChoices;
            currentEntry.gameObject.SetActive(front && !choose && model.AllowedEntryMode!=EntryMode.NewRole);
            newEntry.gameObject.SetActive(front && !choose && model.AllowedEntryMode!=EntryMode.CurrentWorld);
            back.gameObject.SetActive(false);
            conditionsButton.gameObject.SetActive(front);
            spoilersButton.gameObject.SetActive(chapterTab==ChapterTab.Parts);
            overviewReturn?.gameObject.SetActive(false);
            root.Find("Close").gameObject.SetActive(true);
            root.Find("Heading").gameObject.SetActive(false);
            root.Find("Location")?.gameObject.SetActive(false);
            notice.gameObject.SetActive(false);
            if(currentEntry.interactable)JournalTypography.Set(Caption(currentEntry),"动身  →");
            JournalTypography.Set(Caption(conditionsButton),"前情条件");
        }

        private void FocusChapter(string key=null)
        {
            var next=key==null?null:details.GetComponentsInChildren<Button>().FirstOrDefault(b=>b.name==key);
            if(next==null || !next.IsInteractable())next=chapterPrimary;
            if(next==null || !next.isActiveAndEnabled || !next.IsInteractable())next=root.Find("Close").GetComponent<Button>();
            inputSystem.SetSelectedGameObject(next.gameObject);
        }
        private bool BackChapter()
        {
            if(!OnChapter || chapterTab==ChapterTab.Front)return false;
            var tab=chapterTab;
            chapterTab=ChapterTab.Front;
            DrawDetails();
            FocusChapter(tab==ChapterTab.Parts?"ChapterParts":tab==ChapterTab.Routes?"ChapterRoutes":"ChapterPeople");
            return true;
        }

        private void DrawChapterLeaf(bool keepScroll)
        {
            var entry=model.Selected;
            float old=keepScroll?details.GetComponentInChildren<ScrollRect>()?.content.anchoredPosition.y??0:0;
            Clear(details);
            int gen=++detailGeneration;
            chapterPrimary=null;
            branchRouteTop=branchDetailTop=-1;
            pageNotice=inlineRoleIssue=null;
            RefreshToolbar();
            bool front=chapterTab==ChapterTab.Front;
            var links=StoryJournal.ChapterPeople(model);
            string people=links.All(c=>c.Pending)?"人物见闻":links.Any(c=>c.Pending)?"相关人物":"人物支线";
            int count=chapterTab==ChapterTab.Routes?model.SelectedEventRoutes.Length:
                chapterTab==ChapterTab.People?links.Length:0;
            float w=chapterTab==ChapterTab.People?Math.Min(922,ArticleWidth):ArticleWidth,h=front?618:count>0?Mathf.Clamp(236+count*78,400,744):758;
            float x=(layout.Width-w)/2,y=(layout.Height-h)/2;
            var close=root.Find("Close").GetComponent<Button>();
            float sectionX=LeafFrame(w,h,entry.Title,front?"返回总览":"返回本篇",close);
            void Dock(Button b,float left,float width)
            {
                var r=(RectTransform)b.transform;
                Place(r,new JournalBox(x+left,y+h-68,width,68));
                JournalWidgets.Stretch((RectTransform)r.Find("Ink"));
                DeparturePanel.Align(r);
            }
            bool Valid()=>gen==detailGeneration && OnChapter && !PopupOpen && overview==null && shelfRoot==null;
            Button Key(string name,JournalBox box,string title,Action click)
            {
                var b=widgets.Button(details,name,box,title,()=>Guard(()=>{if(Valid())click();}));
                DeparturePanel.Align((RectTransform)b.transform);
                bool main=name=="ChapterLoad" || name=="ChapterRoutes";
                JournalActionInk.Leaf(b,main,!main);
                return b;
            }
            void Turn(ChapterTab tab)
            {
                chapterTab=tab;
                DrawDetails();
                FocusChapter();
            }
            void Related(Transform parent,JournalBox box,RomanceCharacter actor)
            {
                Button b=null;
                b=widgets.Button(parent,"RelatedCharacter",box,actor.Name,()=>Guard(()=>
                {
                    if(!Valid())return;
                    var book=JournalSource?.Invoke();
                    if(book==null || !book.OpenChapterPerson(model,actor))return;
                    PreparePersonLeaf(book,actor.Id,fromChapter:true);
                    if(personLeaf!=null)personLeaf.FromChapter=true;
                    RefreshBrowser();
                    FocusBrowser();
                }));
                DeparturePanel.Align((RectTransform)b.transform);
                JournalActionInk.Leaf(b,secondary:true);
                if(chapterTab==ChapterTab.People)
                {
                    var name=(Text)Caption(b);
                    name.alignment=TextAnchor.MiddleLeft;
                    name.rectTransform.offsetMin=new Vector2(60,0);
                    name.rectTransform.offsetMax=new Vector2(-362,0);
                    int scenes=actor.Pending?model.ReadingsFor(actor.Id).Count(r=>r.EventId==entry.Id):
                        model.Catalog.Romance.ForEvent(entry.Id,actor.Id).SelectMany(l=>l.Evidence)
                            .Where(e=>model.ShowSpoilers || !e.NameIsSpoiler).Select(e=>e.Detail.Id).Distinct().Count();
                    var kind=actor.Pending?"见闻":"支线";
                    var side=Text((RectTransform)b.transform,"Kind",new JournalBox(box.Width-362,0,302,box.Height),
                        kind+"  ·  "+scenes+" 段     →",25,InkSoft,false,TextAnchor.MiddleRight);
                    b.GetComponent<JournalButtonFx>().SetAside(side);
                }
                chapterPrimary??=b;
            }

            if(!front)
            {
                float visible=h-232;
                var content=widgets.Scroll(details,"ChapterList",new JournalBox(0,112,w,visible),visible);
                float line=0;
                string sub=chapterTab==ChapterTab.Parts?"剧情细目":chapterTab==ChapterTab.Routes?"选择起点":people;
                Text(details,"Section",new JournalBox(sectionX,0,310,60),"·  "+sub,30,InkSoft,false,TextAnchor.MiddleLeft);
                if(chapterTab==ChapterTab.Parts)
                {
                    Dock(spoilersButton,w-300,300);
                    if(model.ShowSpoilers && entry.Impact.Length>0)widgets.Paragraph(content,ref line,"Impact",entry.Impact,25);
                    var rows=JournalSource?.Invoke()?.Find(chapterId:entry.Id).ToArray();
                    string section="";
                    foreach(var d in entry.Details)
                    {
                        var item=rows?.FirstOrDefault(r=>r.Detail==d);
                        var group=item==null?"":JourneyLabels.Section(item);
                        if(entry.Details.Count>8 && group.Length>0 && group!=section)
                        {
                            section=group;
                            Text(content,"PartSection",new JournalBox(0,line,w-40,60),section,30,Cinnabar,true,TextAnchor.MiddleLeft);
                            line+=64;
                        }
                        float before=line;
                        DrawOneDetail(content,ref line,d,gen);
                        if(d==entry.Details[0] && content.Find("DetailTitle")!=null)
                            Text(content,"Opening",new JournalBox(content.rect.width-158,before,148,42),"本篇开场",24,InkSoft,false,TextAnchor.MiddleRight);
                    }
                }
                else if(chapterTab==ChapterTab.Routes)
                {
                    var routes=model.SelectedEventRoutes;
                    foreach(var route in routes)
                    {
                        string label=route.Title;
                        if(route.Via.Length>0 && routes.Count(r=>r.Title==label)>1)label+="（经「"+route.ViaTitle+"」）";
                        var b=PageLink(content,"EventRoute",ref line,label,gen,()=>model.OpenEventRoute(route.Id),trailingSpace:54);
                        JournalActionInk.Leaf(b,secondary:true);
                        b.gameObject.AddComponent<JournalIndexRow>().Key=route.Id;
                        var rect=(RectTransform)b.transform;
                        var mark=Text(rect,"Turn",new JournalBox(rect.rect.width-58,0,52,rect.rect.height),"→",30,Cinnabar,true,TextAnchor.MiddleCenter);
                        b.GetComponent<JournalButtonFx>().SetAside(mark);
                    }
                }
                else foreach(var link in links)
                {
                    Related(content,new JournalBox(0,line,content.rect.width,64),link);
                    line+=78;
                }
                Fit(content,visible,line);
                content.anchoredPosition=new Vector2(0,Mathf.Clamp(old,0,Mathf.Max(0,line-visible)));
                if(line>visible)content.gameObject.AddComponent<BookScroll>().Bind(content,visible);
                chapterPrimary=content.GetComponentsInChildren<Button>().FirstOrDefault(b=>b.IsInteractable());
                if(chapterTab!=ChapterTab.Parts)
                    Key("ChapterParts",new JournalBox(0,h-68,216,68),"剧情细目",()=>Turn(ChapterTab.Parts));
                return;
            }

            float art=w*.44f,rx=art+46,rw=w-rx;
            var pic=Block(details,"ChapterArt",new JournalBox(0,118,art,372),InkSoft);
            pic.gameObject.AddComponent<RectMask2D>();
            var loader=pic.gameObject.AddComponent<NativePortraitLoader>();
            if(Landscapes.TryGetValue(entry.Id,out var scene))Landscape(loader,pic,scene,art,372);
            if(ChapterCover.All.TryGetValue(entry.Id,out var cast))
            {
                for(int i=cast.Cast.Length-1;i>=0;i--)
                {
                    bool solo=cast.Cast.Length==1;
                    Portrait(pic,cast.Cast[i],new JournalBox(art*(solo?.10f:i==0?.015f:.425f),0,art*(solo?.80f:i==0?.58f:.555f),372),
                        i==0,eventId:entry.Id,thumbnail:loader);
                }
            }
            var progress=JourneyLabels.Chapter(JournalSource?.Invoke(),entry);
            if(progress=="未经历")Block(pic,"Mist",new JournalBox(0,0,art,372),new Color(.74f,.8f,.79f,.17f));
            if(progress.Length>0)
            {
                var mark=Block(pic,"ChapterStamp",new JournalBox(art-159,12,147,46),progress=="已经历"?Cinnabar:new Color(.13f,.1f,.08f,.82f));
                Text(mark,"State",new JournalBox(0,0,147,46),progress,25,InkPaper,true,TextAnchor.MiddleCenter);
            }
            if(entry.Id=="kongtong-study")
            {
                var names=Block(pic,"Meeting",new JournalBox(12,308,246,52),new Color(.085f,.052f,.03f,.8f));
                Text(names,"Names",new JournalBox(0,0,246,52),"掌门　·　二师兄",26,InkPaper,true,TextAnchor.MiddleCenter);
            }
            Border(pic,true);
            float space=links.Length==0?372:286;
            var info=widgets.Scroll(details,"ChapterInfo",new JournalBox(rx,118,rw,space),space);
            float at=0;
            widgets.Paragraph(info,ref at,"When",BeaconDetailText.Calendar(entry.TimeLabel)+"   ·   "+entry.Place,27,true);
            info.Find("When").GetComponent<Graphic>().color=Cinnabar;
            string summary=entry.Summary;
            if(entry.Id=="tangmen-civil-war")summary="掌门醒了，二师兄守着丹炉。山下的弟子还没回来，得有人去找。";
            if(entry.Id=="sister-marriage")summary="小师妹要招亲了。你有话要说么？";
            if(entry.Id=="kongtong-study")summary="各派要互派弟子。唐门肯不肯放人，崆峒肯不肯收人，都看这场家会。";
            widgets.Paragraph(info,ref at,"Summary",summary,28);
            string landing=entry.Landing;
            if(entry.Id=="kongtong-study")landing="年节家会，商议留学。";
            if(entry.Id=="tangmen-civil-war")landing="从请脉或弟子齐集时起。";
            if(entry.Id=="sister-marriage")landing="代掌门召见。";
            if(!string.IsNullOrEmpty(landing))
            {
                Block(info,"LeadMark",new JournalBox(0,at+4,4,34),Cinnabar);
                var lead=Text(info,"Landing",new JournalBox(18,at,info.rect.width-18,52),
                    (model.HasEventRouteChoices?"":"起点  ·  ")+landing,25,Ink,true);
                float leadHeight=JournalTypography.PreferredHeight(lead,info.rect.width-18)+10;
                lead.rectTransform.sizeDelta=new Vector2(info.rect.width-18,leadHeight);
                at+=leadHeight;
            }
            if(!model.HasEventRouteChoices)
            {
                string why=model.AllowedEntryMode==EntryMode.NewRole?model.NewRoleIssue:
                    !currentEntry.interactable?(notice as Text)?.text:null;
                if(!string.IsNullOrEmpty(why))widgets.Paragraph(info,ref at,"Reason",why,24);
            }
            Fit(info,space,at);
            if(at>space)info.gameObject.AddComponent<BookScroll>().Bind(info,space);
            if(links.Length>0)
            {
                if(links.Length<=3)
                {
                    Text(details,"People",new JournalBox(rx,420,132,62),people,26,InkSoft,false,TextAnchor.MiddleLeft);
                    float cell=Math.Min(186,(rw-124)/links.Length);
                    for(int i=0;i<links.Length;i++)Related(details,new JournalBox(rx+132+i*cell,420,cell-12,62),links[i]);
                }
                else Key("ChapterPeople",new JournalBox(rx,420,282,62),people+"  ·  "+links.Length+" 人",()=>Turn(ChapterTab.People));
            }
            var parts=Key("ChapterParts",new JournalBox(0,h-68,246,68),"剧情细目  ·  "+entry.Details.Count,()=>Turn(ChapterTab.Parts));
            JournalActionInk.Leaf(newEntry,secondary:true);
            JournalActionInk.Leaf(conditionsButton,secondary:true);
            JournalActionInk.Leaf(currentEntry,main:true);
            Dock(conditionsButton,264,196);
            Dock(newEntry,EmptyLibrary?w-286:w-520,EmptyLibrary?286:208);
            if(EmptyLibrary)JournalActionInk.Leaf(newEntry,main:true);
            if(!newEntry.interactable)newEntry.gameObject.SetActive(false);
            Dock(currentEntry,w-286,286);
            if(model.HasEventRouteChoices)
                chapterPrimary=Key("ChapterRoutes",new JournalBox(w-286,h-68,286,68),"选择起点  →",()=>Turn(ChapterTab.Routes));
            else if(model.AllowedEntryMode==EntryMode.NewRole && OpenTitleSlots!=null)
                chapterPrimary=Key("ChapterLoad",new JournalBox(w-286,h-68,286,68),"读取存档  →",OpenTitleSlots);
            else chapterPrimary=currentEntry.isActiveAndEnabled && currentEntry.IsInteractable()?currentEntry:
                newEntry.isActiveAndEnabled && newEntry.IsInteractable()?newEntry:parts;
        }
    }
}
