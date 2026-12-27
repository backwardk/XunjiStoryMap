using System;
using System.Collections.Generic;
using System.Linq;
using MortalStoryMap.NativeJournal;
using UnityEngine;
using UnityEngine.UI;
using Xunji.Product;

namespace Xunji.ProductNative
{
    public sealed partial class NativeBeaconPage
    {
        public Func<StoryJournal> JournalSource {private get;set;}
        public Func<bool> JournalOwner {private get;set;}
        private Button journalReturn;
        private JournalShelf shelf;
        private Chronicle chronicle;
        private Button shelfBack;
        private bool shelfSynopsisOpen;
        private StoryJournal shelfHistory;
        private RectTransform shelfRoot,shelfBody;
        private NativePortraitLoader shelfArt;
        private GameObject shelfFocus;
        private readonly List<GameObject> underShelf=new List<GameObject>();
        private int shelfGeneration,sectionGeneration;
        private float ShelfWidth=>Math.Min(1840,layout.Width-144);
        private float ShelfLeft=>(layout.Width-ShelfWidth)/2;

        private bool ShelfValid()=>!disposed && !model.Closed && !PopupOpen && model.Draft==null &&
            !model.ConditionsOpen && !model.ChartOpen && !returnReview && JournalOwner?.Invoke()==true;

        // 浏览不提交执行请求。只有选定起点时才把选择交还原有页面和确认流程。
        private void OpenJournal()=>OpenJournalView(BookView.Shelf);
        // 一次翻卷只留位置。重新取原版记录，不缓存旧的页面、世界、委托或前情。
        private sealed class BookPlace
        {
            internal BookView View;
            internal string Opener,Focus,Destination,Branch,Person,Mission,Chapter,Detail,Query;
            internal int Year;
            internal JournalFilter Filter;
            internal StoryScope Scope;
            internal bool Important;
            internal float Scroll,ArticleScroll;
            internal bool FromOverview;
            internal BookPlace Previous;
        }
        private BookPlace returnBook;
        private string bookOpener;
        private void LeaveBook(BookPlace place,string detailId=null)
        {
            place.FromOverview=overview!=null;
            place.Opener=bookOpener;
            place.Destination=model.SelectedId;
            place.Branch=model.SelectedBranch?.Id;
            returnBook=place;
            if(place.View==BookView.People || place.View==BookView.Search && place.Person!=null)
            {
                PreparePersonLeaf(shelfHistory,place.Person);
                if(personLeaf!=null && place.Detail!=null)personLeaf.Detail=place.Detail;
            }
            CloseJournal();
            SuspendOverview();
            finding=coverPreview=false;
            coverChapter=place.View==BookView.Search && model.SelectedBranchContext!=null;
            pagePositions.Clear();
            RefreshBrowser(detailId,true);
            FocusBrowser();
        }

        private bool AtBookDestination=>returnBook!=null && pagePositions.Count==0 &&
            model.SelectedId==returnBook.Destination && model.SelectedBranch?.Id==returnBook.Branch;

        private bool BackToBook()
        {
            if(!AtBookDestination || !ShelfValid())return false;
            var place=returnBook;
            var current=JournalSource?.Invoke();
            if(current==null)return false;
            returnBook=null;
            personLeaf=null;
            RefreshToolbar();
            if(place.FromOverview)OpenOverview();
            var opener=overview!=null?overview.Find(place.Opener):journalReturn?.transform;
            if(opener!=null && opener.gameObject.activeInHierarchy)inputSystem.SetSelectedGameObject(opener.gameObject);
            ShowBook(place.View,current,place);
            return true;
        }

        private void OpenJournalView(BookView view)
        {
            if(shelfRoot!=null || !ShelfValid())return;
            var current=JournalSource?.Invoke();
            if(current==null)return;
            ShowBook(view,current,null);
        }

        private void ShowBook(BookView view,StoryJournal current,BookPlace place)
        {
            bookOpener=place?.Opener??(view==BookView.Search?"OpenClassic":view==BookView.People?"OpenPeople":view==BookView.Years?"OpenYears":"OpenJournal");
            shelfHistory=current;
            model.SetExperiencedDetails(current.Items.Where(i=>i.Matches(JournalFilter.Experienced)).Select(i=>i.Detail.Id));
            shelf=new JournalShelf(current);
            shelfFocus=inputSystem.currentSelectedGameObject;
            shelfRoot=Block(root,"StoryShelf",new JournalBox(0,0,layout.Width,layout.Height),InkPaper);
            shelfRoot.GetComponent<Image>().raycastTarget=true;
            foreach(Transform child in root)
            {
                if(child==shelfRoot || !child.gameObject.activeSelf)continue;
                if(child==overview){AllowCoverInput(overview,false);continue;}
                underShelf.Add(child.gameObject);
                child.gameObject.SetActive(false);
            }
            shelfArt=shelfRoot.gameObject.AddComponent<NativePortraitLoader>();
            if(view==BookView.Search)
            {
                DrawFinder(place);
                return;
            }
            if(view!=BookView.Shelf)
            {
                chronicle=new Chronicle(this,current,view==BookView.People,place);
                chronicle.Draw();
                return;
            }
            if(place==null)shelf.TurnToYear(overviewYear);
            else if(shelf.Search(place.Query,place.Year,place.Filter))
            {
                int i=0;
                foreach(var chapter in shelf.Chapters)
                {
                    if(chapter.Id!=place.Chapter){++i;continue;}
                    if(shelf.TurnTo(i) && shelf.Open(chapter) &&
                       !shelf.Select(shelf.Rows.FirstOrDefault(r=>r.Detail.Id==place.Detail)))shelf.CloseChapter();
                    break;
                }
            }
            DrawShelf(place?.Chapter,place?.Scroll??0);
            if(place!=null && shelf.Selected?.Detail.Id==place.Detail)
                RestoreArticle(shelfBody,"ShelfArticle",place.ArticleScroll);
        }

        private void CloseJournal()
        {
            ++shelfGeneration;++sectionGeneration;
            var old=shelfRoot;
            shelfRoot=null;shelfBody=null;shelfArt=null;shelf=null;
            chronicle=null;shelfBack=null;shelfSynopsisOpen=false;
            old.gameObject.SetActive(false);
            UnityEngine.Object.Destroy(old.gameObject);
            foreach(var control in underShelf)if(control!=null)control.SetActive(true);
            underShelf.Clear();
            if(overview!=null)AllowCoverInput(overview,true);
            if(shelfFocus!=null && shelfFocus.activeInHierarchy)inputSystem.SetSelectedGameObject(shelfFocus);
            shelfHistory=null;
            shelfFocus=null;
        }

        // 书签只存数值。正文若在返回时合上梗概或改变高度，偏移不得超出当前内容。
        private static void RestoreArticle(RectTransform parent,string name,float offset)
        {
            if(parent==null || offset<=0)return;
            var scroll=parent.Find(name)?.GetComponent<ScrollRect>();
            if(scroll==null || scroll.content==null || scroll.viewport==null)return;
            float range=Math.Max(0,scroll.content.rect.height-scroll.viewport.rect.height);
            scroll.content.anchoredPosition=new Vector2(0,Mathf.Clamp(offset,0,range));
        }

        private void BackJournal()
        {
            if(chronicle?.TryBack()==true)return;
            if(shelf.Selected==null){CloseJournal();return;}
            if(shelfSynopsisOpen){DrawSelection(false,true);return;}
            string id=shelf.Selected.Chapter.Id;
            shelf.CloseChapter();
            DrawShelf(id);
        }

        private Button ShelfButton(RectTransform parent,string name,JournalBox box,string label,Action choose,bool current=false)
        {
            var owner=shelfRoot;
            int gen=shelfGeneration;
            var button=widgets.Button(parent,name,box,label,()=>Guard(()=>
            {
                if(owner!=null && owner==shelfRoot && gen==shelfGeneration && ShelfValid())choose();
            }));
            var text=(Text)Caption(button);
            text.alignment=TextAnchor.MiddleCenter;text.fontSize=28;
            Place(text.transform,new JournalBox(0,0,box.Width,box.Height));
            var fx=button.GetComponent<JournalButtonFx>();
            fx.IdleColor=Ink;fx.ActiveColor=InkPaper;fx.SetCurrent(current);
            return button;
        }

        private void DrawShelf(string focus=null,float indexOffset=0)
        {
            Clear(shelfRoot);
            int gen=++shelfGeneration;
            float left=ShelfLeft,width=ShelfWidth,right=left+width;
            var selected=shelf.Selected;
            Block(shelfRoot,"Seal",new JournalBox(left,48,8,54),Cinnabar);
            Text(shelfRoot,"JournalTitle",new JournalBox(left+26,26,660,96),
                selected?.Chapter.Title??"江湖详录",48,Ink,true,TextAnchor.MiddleLeft);
            shelfBack=ShelfButton(shelfRoot,"ShelfBack",new JournalBox(right-172,38,172,72),
                selected==null?"返回":"返回详录",BackJournal);
            Block(shelfRoot,"Rule",new JournalBox(left,128,width,2),CardEdge);
            if(selected!=null)
            {
                Text(shelfRoot,"ChapterTime",new JournalBox(left+696,35,width-916,78),
                    BeaconDetailText.Calendar(selected.Chapter.TimeLabel),28,InkSoft,false,TextAnchor.MiddleRight);
                DrawChapter(gen,indexOffset);return;
            }
            if(shelf.CanFilter)
            {
                void Tab(JournalFilter filter,int i,string label)
                {
                    ShelfButton(shelfRoot,"ShelfFilter"+i,new JournalBox(right-716+i*172,38,166,72),label,()=>
                    {
                        if(shelf.Filter==filter)return;
                        int year=shelf.Cards.FirstOrDefault()?.Years[0]??overviewYear;
                        shelf.Search(shelf.Query,shelf.Year,filter);
                        shelf.TurnToYear(year);
                        DrawShelf("ShelfFilter"+i);
                    },shelf.Filter==filter);
                }
                Tab(JournalFilter.All,0,"全部");Tab(JournalFilter.Experienced,1,"已经历");Tab(JournalFilter.NotExperienced,2,"未经历");
            }
            int n=0;
            foreach(int year in new[]{0}.Concat(OverviewYears()))
            {
                int y=year;
                ShelfButton(shelfRoot,"ShelfYear"+y,new JournalBox(left+166*n++,152,158,62),
                    y==0?"历年":"第"+Numeral(y)+"年",()=>
                    {
                        if(shelf.Year==y)return;
                        int was=shelf.Year;
                        shelf.Search(shelf.Query,y,shelf.Filter);
                        if(y==0)shelf.TurnToYear(was);
                        DrawShelf("ShelfYear"+y);
                    },shelf.Year==y);
            }
            BeaconInputs.Create(widgets,shelfRoot,"ShelfSearch",new JournalBox(right-540,152,540,62),
                shelf.Query,"搜篇名、细目、地点",60,false,value=>Guard(()=>
                {
                    if(gen!=shelfGeneration || shelfRoot==null || !ShelfValid())return;
                    shelf.Search(value,shelf.Year,shelf.Filter);
                    DrawCards(null,false);
                }),palette);
            shelfBody=JournalWidgets.Box(shelfRoot,"Volumes",new JournalBox(left,246,width,layout.Height-264));
            DrawCards(focus,true);
            if(focus!=null)
            {
                var target=shelfRoot.GetComponentsInChildren<Button>().FirstOrDefault(b=>b.name==focus);
                if(target!=null)inputSystem.SetSelectedGameObject(target.gameObject);
            }
        }

        private void DrawCards(string focus,bool select)
        {
            int gen=++sectionGeneration;
            Clear(shelfBody);
            float width=ShelfWidth,height=layout.Height-264;
            Button first=null,active=null;
            int i=0;
            var cards=shelf.Cards.ToArray();
            if(cards.Length>0)
            {
                int yr=shelf.Year!=0?shelf.Year:cards[0].Years[0];
                string title=yr==0?"江湖杂记":"第"+Numeral(yr)+"年";
                Text(shelfBody,"YearHeading",new JournalBox(0,-6,164,62),title,38,Ink,true,TextAnchor.MiddleLeft);
                Block(shelfBody,"YearRule",new JournalBox(164,24,width-164,2),new Color(.37f,.26f,.15f,.38f));
            }
            // 当年仅一篇时展开整幅，篇数多时上下两排各自铺满。
            bool twoRows=cards.Length>3;
            int firstRow=twoRows?(cards.Length+1)/2:cards.Length;
            float cardHeight=twoRows?(height-208)/2:height-186;
            foreach(var chapter in cards)
            {
                var volume=chapter;
                bool lower=i>=firstRow;
                int columns=lower?cards.Length-firstRow:firstRow;
                float cw=(width+26)/columns-26;
                float x=(lower?i-firstRow:i)*(cw+26),y=62+(lower?cardHeight+22:0);
                ++i;
                var card=PlainButton(shelfBody,"ShelfCard_"+volume.Id,new JournalBox(x,y,cw,cardHeight),()=>
                {
                    if(gen==sectionGeneration && shelfRoot!=null && ShelfValid() && shelf.Open(volume))DrawShelf();
                });
                if(first==null)first=card;
                if(focus==chapter.Id)active=card;
                var panel=Block(card.transform,"Mount",new JournalBox(0,0,cw,cardHeight),new Color(.84f,.79f,.68f,1));
                float artHeight=cardHeight-104;
                var cover=Block(panel,"Picture",new JournalBox(0,0,cw,artHeight),InkSoft);
                if(Landscapes.TryGetValue(volume.Id,out var backdrop))
                {
                    var loader=cover.gameObject.AddComponent<NativePortraitLoader>();
                    Landscape(loader,cover,backdrop,cw,artHeight);
                    DrawCoverCast(cover,volume.Id,cw,artHeight,loader);
                }
                var status=JourneyLabels.Chapter(shelfHistory,volume);
                if(status=="未经历")Block(cover,"Mist",new JournalBox(0,0,cw,artHeight),new Color(.75f,.77f,.75f,.38f));
                if(status.Length>0)
                {
                    // 经历贴在图角，保留整行给跨年日期。放在面板上，避免立绘晚加载时压住字。
                    float badge=status=="已经历" || status=="未经历"?124:166;
                    Block(panel,"HistoryInk",new JournalBox(0,artHeight-48,badge,48),
                        status=="未经历"?new Color(.20f,.18f,.15f,.86f):Cinnabar);
                    Text(panel,"History",new JournalBox(0,artHeight-48,badge,48),status,25,InkPaper,true,TextAnchor.MiddleCenter);
                }
                float available=cw-136;
                int point=Math.Min(32,(int)((available-4)/volume.Title.Length));
                Text(panel,"Heading",new JournalBox(16,artHeight+4,available,48),volume.Title,point,Ink,true,TextAnchor.MiddleLeft);
                // 指定年份时只列当年的离散日期。连续时段和原版的模糊时点保持完整。
                string time=volume.TimeLabel;
                if(shelf.Year!=0 && time.Contains(" / "))
                    time=string.Join(" / ",volume.Times.Where(t=>t.Year==shelf.Year).Select(t=>t.Label));
                string period=BeaconDetailText.Calendar(time);
                Text(panel,"Period",new JournalBox(16,artHeight+49,cw-32,41),period,24,InkSoft,false,TextAnchor.MiddleLeft);
                Text(panel,"Number",new JournalBox(cw-116,artHeight+4,100,48),shelf.Count(volume)+" 段 →",25,Cinnabar,true,TextAnchor.MiddleRight);
                card.targetGraphic=Block(card.transform,"Focus",new JournalBox(0,cardHeight-6,cw,6),Color.white).GetComponent<Image>();
                var colors=card.colors;
                // ColorTint 会乘上底图透明度。用白底，静止时才把线隐去。
                colors.normalColor=Color.clear;colors.highlightedColor=InkSoft;
                colors.selectedColor=colors.pressedColor=Cinnabar;
                colors.fadeDuration=0;
                card.colors=colors;
            }
            float mid=width/2;
            if(i==0)
            {
                Text(shelfBody,"Empty",new JournalBox(0,130,width,80),"未寻得相应篇章",32,InkSoft,false,TextAnchor.MiddleCenter);
                var reset=ShelfButton(shelfBody,"ShelfClear",new JournalBox(mid-158,224,316,72),"清除搜索与筛选",()=>
                {
                    if(gen!=sectionGeneration)return;
                    shelf.Search("",0,JournalFilter.All);
                    shelf.TurnToYear(overviewYear);
                    DrawShelf();
                });
                if(select)inputSystem.SetSelectedGameObject(reset.gameObject);
                return;
            }
            Text(shelfBody,"Page",new JournalBox(mid-150,height-98,300,68),
                (shelf.Page+1)+" / "+shelf.PageCount+"　共 "+shelf.ResultCount+" 段",27,Ink,false,TextAnchor.MiddleCenter);
            void Turn(int delta)
            {
                if(gen==sectionGeneration && shelf.Turn(shelf.Page+delta))DrawCards(null,true);
            }
            if(shelf.Page>0)ShelfButton(shelfBody,"ShelfPrev",new JournalBox(mid-346,height-98,180,68),"上一页",()=>Turn(-1));
            if(shelf.Page+1<shelf.PageCount)ShelfButton(shelfBody,"ShelfNext",new JournalBox(mid+166,height-98,180,68),"下一页",()=>Turn(1));
            if(select)inputSystem.SetSelectedGameObject((active??first)?.gameObject??shelfBack.gameObject);
        }

        // 详录以所选片段为准。共用场景的片段取原版登场人物和表情，不把后继人物画到章节入口。
        private static readonly Dictionary<string,string> DetailPortraits=new Dictionary<string,string>(StringComparer.Ordinal)
        {
            {"meeting_option_01_20","Master/normal"},
            {"S0209_01_07","Player_主角/nervous1"},
            {"S0208_01","Brother3/nervous1"},
            {"S0208_05_01","Player_主角/normal"},
            {"S2504_02_04","Player_主角/nervous3"},
            {"ch7_5_5_5","Brother4/laugh1"},
            {"ch8_2_5_9","Girl2_葉雲裳/normal"},
            {"ch1_2_3","Sister/normal"},
            {"ch2_2_2","Master/normal"},
            {"ch2_2_3_2","Brother2/normal"},
            {"ch2_2_3_3","Brother2/gloomy2"},
            {"ch2_2_4_1","Brother4/normal"},
            {"S0208_04_break_start_01","Girl2_葉雲裳/normal"},
            {"ch5_6_5_2_2","Girl5_小梅/normal"},
            {"ch5_6_5_2_3","Girl7_小竹/normal"},
            {"ch6_4_3_4_2","Girl5_小梅/normal"},
            {"ch7_5_3_1","Brother4/normal"},
            {"ch7_5_5_4","Brother3/normal"},
            {"ch8_1_1_1","Brother4/normal"},
            {"ch8_1_1_2","Brother3/normal"},
            {"ch8_4_11_1_3","Girl2_葉雲裳/normal"},
            {"ch8_7_2_2","Special_999_瑞笙/angry1"},
            {"ch3_2_2_1","Girl5_小梅/nervous1"},
            {"S2321_02_03_01","Girl5_小梅/normal"},
            {"meeting_option_502_01","Brother3/normal"},
            {"S2504_02_06","Girl6_小蘭/normal"},
            {"S2504_04","Girl6_小蘭/normal"},
            {"S0018_01","Brother3/laugh1"},
            {"S0207_01","Girl2_葉雲裳/angry1"},
            {"S0204_01_04_02","Girl2_葉雲裳/normal"},
            {"S2310_01","Girl5_小梅/normal"},
            {"S2910_02","Blacksmith_鐵匠/鐵飛龍/normal"},
            {"S2901_03_01_08_02","Player_主角/shock"},
            {"S2901_04_02_07","Player_主角/normal"},
            {"ch4_2_2","Brother2/normal"},
            {"ch4_3_1","Master/normal"},
        };


        // 雪山归途先画赵活。是否有同行的人，留到本段揭晓。
        internal static string DetailPose(string script,bool reveal)
        {
            if(!reveal && script=="S2504_04")return "Player_主角/laugh1";
            return DetailPortraits.TryGetValue(script,out var pose)?pose:null;
        }

        private static void DrawDetailPortrait(NativePortraitLoader loader,RectTransform art,string script,float width,float height,bool reveal)
        {
            var pose=DetailPose(script,reveal);
            if(pose==null)return;
            var folder=pose.Substring(0,pose.LastIndexOf('/'));
            // 先占好图层，异步载入的立绘和背景仍一同受「未经历」薄雾遮罩。
            art.gameObject.AddComponent<RectMask2D>();
            var stage=JournalWidgets.Box(art,"DetailActor",new JournalBox(width*.53f,0,width*.43f,height));
            loader.Request(NativePortraitLoader.Prefix+pose+".png",texture=>
            {
                if(texture==null || stage==null || !stage.gameObject.activeInHierarchy)return;
                var box=new JournalBox(0,0,stage.rect.width,height);
                var actor=JournalWidgets.Box(stage,"Portrait",box).gameObject.AddComponent<StandingPortrait>();
                var bounds=PortraitBounds.TryGetValue(folder,out var area)?area:new Rect(0,0,1,1);
                actor.Pose(texture,bounds,stage.rect.width,height,false,true,false);
            });
        }

        private void DrawShelfImage(RectTransform parent,BeaconEvent volume,float width,float height,bool fade,BeaconDetail detail=null,bool reveal=false)
        {
            var art=Block(parent,"Picture",new JournalBox(0,0,width,height),new Color(.62f,.58f,.48f,1));
            var piece=StorySceneIndex.Preview(detail?.Script,reveal);
            // 细目图随右页释放，逐篇翻阅时不把全册原图留在内存中。
            if(piece!=null)
            {
                var loader=art.gameObject.AddComponent<NativePortraitLoader>();
                Landscape(loader,art,piece,width,height);
                DrawDetailPortrait(loader,art,detail.Script,width,height,reveal);
            }
            else if(Landscapes.TryGetValue(volume.Id,out var scene))Landscape(shelfArt,art,scene,width,height);
            // 只淡化已证实未经历的片段，题名、焦点和可操作性保持不变。
            if(fade)Block(art,"Mist",new JournalBox(0,0,width,height),new Color(.74f,.8f,.79f,.48f));
        }

        private void DrawChapter(int generation,float indexOffset)
        {
            float left=ShelfLeft,width=ShelfWidth,height=layout.Height-214,listWidth=width*.32f;
            var list=widgets.Scroll(shelfRoot,"ShelfIndex",new JournalBox(left,166,listWidth,height),height);
            shelfBody=JournalWidgets.Box(shelfRoot,"ShelfDetail",new JournalBox(left+listWidth+52,166,width-listWidth-52,height));
            float y=0;
            var buttons=new List<Button>();
            string section="";
            foreach(var row in shelf.Rows)
            {
                var item=row;
                var group=JourneyLabels.Section(item);
                if(group.Length>0 && section!=group)
                {
                    section=group;
                    float labelWidth=section.Length*31+32;
                    Text(list,"SectionHeading",new JournalBox(0,y,labelWidth,60),section,30,Cinnabar,true,TextAnchor.MiddleLeft);
                    y+=62;
                }
                int index=buttons.Count;
                var b=TextAction(list,"ShelfItem_"+item.Detail.Id,ref y,item.BrowseTitle,()=>Guard(()=>
                {
                    if(generation!=shelfGeneration || !ShelfValid() || !shelf.Select(item))return;
                    // 原版手柄和自动化点击可能没有 PointerDown。让焦点随选中行走。
                    inputSystem.SetSelectedGameObject(buttons[index].gameObject);
                    for(int i=0;i<buttons.Count;i++)buttons[i].GetComponent<JournalButtonFx>().SetCurrent(shelf.Rows[i]==item);
                    DrawSelection();
                }),trailingSpace:shelf.CanFilter?100:0);
                b.gameObject.AddComponent<JournalIndexRow>().Key=item.Detail.Id;
                var fx=b.GetComponent<JournalButtonFx>();
                if(shelf.CanFilter)
                {
                    var rect=(RectTransform)b.transform;
                    var status=Text(rect,"History",new JournalBox(rect.rect.width-102,0,88,rect.rect.height),
                        JourneyLabels.For(item),25,item.Matches(JournalFilter.Experienced)?Cinnabar:Color.Lerp(InkSoft,Ink,.34f),true,TextAnchor.MiddleRight);
                    fx.SetAside(status);
                }
                fx.IndexMark=Block(b.transform,"IndexMark",new JournalBox(1,9,6,((RectTransform)b.transform).rect.height-18),Cinnabar).gameObject;
                fx.SetCurrent(item==shelf.Selected);
                buttons.Add(b);
            }
            Fit(list,height,y);
            // 恢复离开时的纸面位置，再由选中行仅在越界时补滚。
            list.anchoredPosition=new Vector2(list.anchoredPosition.x,Mathf.Clamp(indexOffset,0,Math.Max(0,list.rect.height-height)));
            if(y>height)list.gameObject.AddComponent<BookScroll>().Bind(list,height);
            DrawSelection();
            inputSystem.SetSelectedGameObject(buttons.Single(b=>b.GetComponent<JournalIndexRow>().Key==shelf.Selected.Detail.Id).gameObject);
        }

        // 仅调整按文字测高的段落。小窗保留约 15 像素的正文，固定按钮和标题沿用原尺寸。
        private int ReadingSize(int normal)
        {
            if(!InkOverviewEnabled || Screen.width<=0 || Screen.height<=0)return normal;
            float scale=Mathf.Min(Screen.width/1920f,Screen.height/1080f);
            return Mathf.Max(normal,Mathf.Min(30,Mathf.CeilToInt(15f/scale)));
        }
        private void DrawSelection(bool reveal=false,bool refocus=false)
        {
            int gen=++sectionGeneration;
            Clear(shelfBody);
            var item=shelf.Selected;
            float w=shelfBody.rect.width,h=shelfBody.rect.height;
            var content=widgets.Scroll(shelfBody,"ShelfArticle",new JournalBox(0,0,w,h),h);
            float width=content.rect.width;
            float y=Math.Min(340,h*.37f);
            DrawShelfImage(content,item.Chapter,width,y,item.Matches(JournalFilter.NotExperienced),item.Detail,
                reveal || item.Matches(JournalFilter.Experienced));
            if(shelf.CanFilter)
            {
                var stamp=Block(content,"HistoryMount",new JournalBox(0,y-56,132,56),
                    item.Matches(JournalFilter.Experienced)?Cinnabar:new Color(.27f,.26f,.23f,.92f));
                Text(stamp,"History",new JournalBox(0,0,132,56),JourneyLabels.For(item),27,InkPaper,true,TextAnchor.MiddleCenter);
            }
            y+=18;
            widgets.Paragraph(content,ref y,"SelectedTitle",reveal?item.Detail.Title:item.BrowseTitle,38,true);
            string place=item.Location==JournalLocation.None?item.OpeningPlace:"亲往"+item.DeparturePlace;
            if(item.Detail.Id=="ye-cliff" && (reveal || item.Matches(JournalFilter.Experienced)))place="谷底";
            string time=BeaconDetailText.Timing(item.Detail.TimingNote);
            string region=string.IsNullOrEmpty(time)?place:place.Length==0?time:place+"　"+time;
            if(region.Length>0)widgets.Paragraph(content,ref y,"Region",region,25);
            var synopsis=item.Detail.Synopsis;
            if(synopsis!=null)
                widgets.Paragraph(content,ref y,reveal?"ShelfSynopsis":"ShelfBrief",synopsis.Text(reveal),ReadingSize(27));
            string note=BeaconDetailText.DepartureHint(item.Detail,reveal,Lodging,Farewell,Visit,CampusForge,Journey);
            if(!string.IsNullOrEmpty(note))widgets.Paragraph(content,ref y,"Story",note,ReadingSize(27));
            if(item.Location!=JournalLocation.None && item.Opportunity!=JournalOpportunity.Unknown &&
                (item.Location==JournalLocation.TangmenGate || CampusForge==null || string.IsNullOrEmpty(note)))
                widgets.Paragraph(content,ref y,"LocalCondition",item.LocationHint,ReadingSize(26),true);
            var paths=shelf.Starts(model);
            var savedStart=shelfHistory.SavedStartHint(model,item,paths,canRead:CanReadAtTitle);
            if(savedStart.Length>0)widgets.Paragraph(content,ref y,"SavedStart",savedStart,ReadingSize(26),true);
            var shared=JournalPath.SharedOrigin(model,paths);
            if(shared.Length>0)widgets.Paragraph(content,ref y,"SharedOrigin",shared,ReadingSize(26),true);
            foreach(var path in paths)
            {
                var start=path;
                string caption=start.ChoiceLabel(model,paths,shared);
                var button=TextAction(content,"ShelfStart",ref y,caption,()=>EnterFromShelf(item,start,gen),64);
                var rect=(RectTransform)button.transform;
                ((Text)Caption(button)).alignment=TextAnchor.MiddleLeft;
                var turn=Text(rect,"Turn",new JournalBox(width-74,0,50,rect.rect.height),"→",32,Cinnabar,true,TextAnchor.MiddleCenter);
                button.GetComponent<JournalButtonFx>().SetAside(turn);
                button.gameObject.AddComponent<JournalIndexRow>().Key=start.Id;
            }
            var locate=widgets.Button(content,"ShelfLocate",new JournalBox(0,y+6,212,64),"翻到原章",()=>EnterFromShelf(item,null,gen));
            DeparturePanel.Align((RectTransform)locate.transform);
            // 只在本段切换简介和梗概，不改变全册剧透选项和跨周目记录。
            Button show=null;
            if(!reveal && synopsis!=null)
            {
                show=widgets.Button(content,"ShelfSpoiler",new JournalBox(234,y+6,338,64),
                    SynopsisLabel(false),()=>Guard(()=>
                    {
                        if(gen==sectionGeneration && shelfRoot!=null && ShelfValid() && shelf.Selected==item)
                            DrawSelection(true,true);
                    }));
                DeparturePanel.Align((RectTransform)show.transform);
                show.gameObject.AddComponent<JournalIndexRow>().Key=item.Detail.Id;
            }
            y+=82;
            locate.gameObject.AddComponent<JournalIndexRow>().Key=item.Detail.Id;
            Fit(content,h,y);
            if(y>h)content.gameObject.AddComponent<BookScroll>().Bind(content,h);
            shelfSynopsisOpen=reveal && synopsis!=null;
            JournalTypography.Set(Caption(shelfBack),shelfSynopsisOpen?"收起梗概":"返回详录");
            if(refocus)inputSystem.SetSelectedGameObject((show??shelfBack).gameObject);
        }

        private void EnterFromShelf(JournalItem item,JournalPath path,int generation)=>Guard(()=>
        {
            if(generation!=sectionGeneration || shelfRoot==null || !ShelfValid() || shelf.Selected!=item)return;
            if(!(path==null?shelf.Locate(model,item):shelf.Choose(model,path)))return;
            var indexScroll=shelfRoot.GetComponentsInChildren<ScrollRect>().FirstOrDefault(s=>s.name=="ShelfIndex");
            LeaveBook(new BookPlace {View=BookView.Shelf,Chapter=item.Chapter.Id,Detail=item.Detail.Id,
                Scroll=indexScroll!=null?indexScroll.content.anchoredPosition.y:0,
                ArticleScroll=shelfSynopsisOpen?0:shelfBody.Find("ShelfArticle")?.GetComponent<ScrollRect>()?.content.anchoredPosition.y??0,
                Query=shelf.Query,Year=shelf.Year,Filter=shelf.Filter},path==null?item.Detail.Id:null);
        });
    }
}
