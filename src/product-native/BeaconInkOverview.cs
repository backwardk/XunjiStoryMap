using System;
using System.Collections.Generic;
using System.Linq;
using MortalStoryMap.NativeJournal;
using UnityEngine;
using UnityEngine.UI;
using Xunji.Product;
namespace Xunji.ProductNative
{
    // 整卷共用一幅山水。下缘渐隐到纸色，留出一条清楚的题名带。
    internal sealed class PortraitMist:MaskableGraphic
    {
        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            var r=rectTransform.rect;
            var paper=color;
            for(int i=0;i<4;i++)
            {
                float p=i==0?0:i==1?.24f:i==2?.55f:1;
                paper.a=i==0?1f:i==1?.74f:i==2?.24f:0f;
                float y=r.yMin+p*r.height;
                mesh.AddVert(new Vector3(r.xMin,y),paper,Vector2.zero);
                mesh.AddVert(new Vector3(r.xMax,y),paper,Vector2.zero);
                if(i==0)continue;
                int k=i*2;
                mesh.AddTriangle(k-2,k,k-1);
                mesh.AddTriangle(k,k+1,k-1);
            }
        }
    }

    internal sealed class PortraitFocus:MonoBehaviour,UnityEngine.EventSystems.ISelectHandler,UnityEngine.EventSystems.IDeselectHandler,
        UnityEngine.EventSystems.IPointerEnterHandler,UnityEngine.EventSystems.IPointerExitHandler
    {
        internal GameObject Mark;
        internal PortraitAside Aside;
        internal string Person,ActorName;
        public void OnPointerEnter(UnityEngine.EventSystems.PointerEventData e){if(Aside!=null)Aside.Point(this);}
        public void OnPointerExit(UnityEngine.EventSystems.PointerEventData e){if(Aside!=null)Aside.Leave(this);}
        public void OnSelect(UnityEngine.EventSystems.BaseEventData e)
        {
            if(Mark!=null)Mark.SetActive(true);
            if(Aside!=null)Aside.Point(this);
        }
        public void OnDeselect(UnityEngine.EventSystems.BaseEventData e)=>ResetMark();
        private void OnDisable()=>ResetMark();
        private void ResetMark()
        {
            if(Mark!=null)Mark.SetActive(false);
            if(Aside!=null)Aside.Leave(this);
        }
    }

    // 一张渐变网格给题字留暗部，场景、人物与文字仍由原版画布分层绘制。
    internal sealed class OverviewWash:MaskableGraphic
    {
        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            var rect=rectTransform.rect;
            Color ink=color;
            for(int i=0;i<4;i++)
            {
                float part=i==0?0:i==1?.30f:i==2?.53f:1;
                float x=rect.xMin+rect.width*part;
                ink.a=color.a*(i==0?1:i==1?.88f:i==2?.44f:0);
                mesh.AddVert(new Vector3(x,rect.yMin),ink,Vector2.zero);
                ink.a*=.70f;
                mesh.AddVert(new Vector3(x,rect.yMax),ink,Vector2.zero);
                if(i==0)continue;
                int k=2*i;
                mesh.AddTriangle(k-2,k-1,k);
                mesh.AddTriangle(k,k-1,k+1);
            }
        }
    }

    // 章封共用同一处原版场景和登场人物。演员可以指定该场表情，默认用常服。
    internal sealed class ChapterCover
    {
        internal readonly string Scene;
        internal readonly string[] Cast;
        private ChapterCover(string scene,params string[] cast){Scene=scene;Cast=cast;}
        // 脚本和取景点由 check_scenes.py 对照当前版本核查。段考不预定考官，决战不预告援军。
        internal static readonly Dictionary<string,ChapterCover> All=new Dictionary<string,ChapterCover>(StringComparer.Ordinal)
        {
            {"tangmen-exam",new ChapterCover("screen_center")}, // ch1_2_1 @ center
            {"nangong-birthday",new ChapterCover("screen_tang_mall","Master","Brother1")}, // ch2_2_1 @ tang_mall
            {"kongtong-study",new ChapterCover("screen_tang_mall","Master","Brother2")}, // ch2_3_2 @ tang_mall
            {"sister-marriage",new ChapterCover("screen_tang_mall","Sister/nervous1","Brother3")}, // ch5_2_1 @ tang_mall
            {"martial-congress",new ChapterCover("screen_section_100_day")}, // ch6_4_4_1 @ section_100
            {"tangmen-fate",new ChapterCover("screen_tang_mall","Brother3","Brother4")}, // ch7_2_1 @ tang_mall
            {"west-congress",new ChapterCover("screen_center_evening","Brother3","Brother4")}, // ch7_5_6_1 @ center_evening
            {"tangmen-battle",new ChapterCover("screen_center","Brother4","Brother3/nervous3")}, // ch8_1_1_1 @ center
            {"rain-encounter",new ChapterCover("screen_temple_night","Girl4_龍湘")}, // S0017_03 @ temple_night
            {"jiangling-journey",new ChapterCover("screen_guesthouse")}, // ch3_2_1 @ guest1
            {"woyungang-lantern",new ChapterCover("screen_tang_mall","Brother3/nervous1")}, // ch4_4_1 @ tang_mall
            {"snow-journey",new ChapterCover("screen_snow_mountain","Girl6_小蘭")}, // S2502_01_02 @ snow_mountain
            {"ye-tangmen",new ChapterCover("screen_alchemy","Girl2_葉雲裳","Special_003_葉雲舟")}, // S0202_01 @ alchemy
            {"qingcheng-journey",new ChapterCover("screen_section_002_mall_day","Girl2_葉雲裳","Special_201_鄒博")}, // ch3_1_2_1 @ section_002_mall
            {"ye-treatment",new ChapterCover("screen_room","Girl2_葉雲裳","Special_003_葉雲舟")}, // S0204_01_03 @ room
            {"kongtong-meizhu",new ChapterCover("screen_section_001_market_day","Girl5_小梅")}, // S2310_01 @ section_001_market
            {"zhu-homecoming",new ChapterCover("screen_forge2","Girl7_小竹")}, // S2901_01 @ forge2
            {"tangmen-study",new ChapterCover("screen_center","Brother3")}, // ch2_4_1 @ center
            {"tangmen-civil-war",new ChapterCover("screen_tang_mall","Master")}, // ch4_2_1 @ tang_mall
        };
    }

    // 总览是卷首。篇章、人物、查找共用同一套进入与确认逻辑，按入口限定可见范围。
    // 回退开关：配置 UI/InkOverview=false 时不显示总览，直接是旧册页。
    // 尺寸都按 layout.Width/Height（册页已按画布等比缩放），不写死 1920×1080。
    // 立绘异步加载（NativePortraitLoader），加载前和失败时显示名字印章。章封最多两人，具体片段另取本段人物。
    public sealed partial class NativeBeaconPage
    {
        public static bool InkOverviewEnabled=true;
        private RectTransform overview;private int overviewYear;
        internal bool OverviewOpen=>overview!=null;
        private static readonly Color InkPaper=new Color(.93f,.89f,.80f,1),Ink=new Color(.16f,.13f,.10f,1),InkSoft=new Color(.40f,.34f,.28f,1),
            Cinnabar=new Color(.66f,.17f,.13f,1),CardEdge=new Color(.30f,.24f,.19f,1);
        private static readonly Dictionary<string,string> FolderName=new Dictionary<string,string>(StringComparer.Ordinal)
        {
            {"Master","唐中翎"},{"Brother1","唐布衣"},{"Brother2","唐铮"},{"Brother3","唐升"},{"Brother4","唐惟元"},{"Sister","唐默铃"},
            {"Girl1_瑞杏","瑞杏"},{"Girl2_葉雲裳","叶云裳"},{"Girl4_龍湘","龙湘"},{"Girl5_小梅","虞小梅"},{"Girl6_小蘭","夏侯兰"},
            {"Girl7_小竹","郁竹"},{"Girl8_小菊","魏菊"},{"Girl9_上官瑩","上官萤"},{"Special_003_葉雲舟","叶云舟"},{"Special_201_鄒博","邹博"},
        };
        // 感情线人物 id → 立绘文件夹
        private static readonly Dictionary<string,string> RomanceFolder=new Dictionary<string,string>(StringComparer.Ordinal)
        {
            {"sister1","Sister"},{"girl1","Girl1_瑞杏"},{"girl2","Girl2_葉雲裳"},{"girl4","Girl4_龍湘"},{"girl5","Girl5_小梅"},
            {"girl6","Girl6_小蘭"},{"girl7","Girl7_小竹"},{"girl8","Girl8_小菊"},{"girl9","Girl9_上官瑩"},
        };
        // 原版立绘的非透明范围，以左上角为原点。各人物留白不同。
        private static readonly Dictionary<string,Rect> PortraitBounds=new Dictionary<string,Rect>
        {
            {"Special_201_鄒博",new Rect(52f/1400,360f/1700,1310f/1400,1340f/1700)},
            {"Sister/nervous1",new Rect(119f/720,662f/1700,527f/720,1038f/1700)},
            {"Brother3/nervous1",new Rect(0,412f/1700,777f/820,1288f/1700)},
            {"Brother3/nervous3",new Rect(0,412f/1700,777f/820,1288f/1700)},
            {"Sister",new Rect(0.1653f,0.3971f,0.725f,0.6029f)},
            {"Master",new Rect(0.1311f,0.2282f,0.8453f,0.7718f)},
            {"Brother1",new Rect(0.0577f,0.2447f,0.91f,0.7553f)},
            {"Brother2",new Rect(0.1229f,0.1565f,0.8754f,0.8435f)},
            {"Brother3",new Rect(0.1012f,0.2429f,0.8402f,0.7571f)},
            {"Brother4",new Rect(0.162f,0.3212f,0.787f,0.6782f)},
            {"Girl1_瑞杏",new Rect(0.0631f,0.3535f,0.8612f,0.6465f)},
            {"Girl2_葉雲裳",new Rect(0.1578f,0.3682f,0.7011f,0.6318f)},
            {"Special_003_葉雲舟",new Rect(13f/1060,400f/1700,903f/1060,1300f/1700)},
            {"Girl4_龍湘",new Rect(0.074f,0.2076f,0.881f,0.7924f)},
            {"Girl5_小梅",new Rect(0.2f,0.2741f,0.6528f,0.7259f)},
            {"Girl6_小蘭",new Rect(0.1184f,0.1988f,0.8636f,0.8012f)},
            {"Girl7_小竹",new Rect(0.193f,0.3576f,0.6f,0.6424f)},
            {"Girl8_小菊",new Rect(0.1245f,0.3606f,0.7491f,0.6394f)},
            {"Girl9_上官瑩",new Rect(0.0767f,0.2618f,0.8578f,0.7382f)},
        };
        private NativePortraitLoader portraits;
        private readonly List<GameObject> obscuredControls=new List<GameObject>();
        private string overviewFocus,coverPerson;
        private float portraitOffset;
        private bool coverChapter,coverPreview;
        private void ReturnCover()
        {
            if(coverPerson==null){Dispose();return;}
            overviewFocus="Romance_"+coverPerson;
            coverPerson=null;
            DrawOverview();
        }
        // 头像是卷首筛选。只换上幅的景、人和题签，未选择某一段之前不改变浏览模型。
        private void ChooseCoverPerson(RomanceCharacter who)
        {
            if(overview==null || shelfRoot!=null)return;
            if(coverPerson==who.Id){ReturnCover();return;}
            if(JournalSource==null){LeaveOverview(()=>Browse(true,who.Id));return;}
            coverPerson=who.Id;overviewFocus="Romance_"+who.Id;
            DrawOverview();
        }

        private void DrawPersonCover(StoryJournal journal,RomanceCharacter person,float left,float top,float width,float height)
        {
            var rows=journal.ChaptersFor(model,person.Id);
            float art=width*.41f;
            var picture=Block(overview,"PersonLandscape",new JournalBox(left,top,art,height),InkSoft);
            picture.gameObject.AddComponent<RectMask2D>();
            var backdrop=JournalWidgets.Box(picture,"Backdrop",new JournalBox(0,0,art,height));
            var links=widgets.Scroll(overview,"PersonStories",new JournalBox(left+art+46,top,width-art-46,height),height);
            string current=null;
            void See(BeaconEvent chapter)
            {
                if(backdrop==null || current==chapter.Id || !backdrop.gameObject.activeInHierarchy)return;
                current=chapter.Id;
                Clear(backdrop);
                if(!Landscapes.TryGetValue(chapter.Id,out var scene))scene="screen_mountain_road";
                var holder=JournalWidgets.Box(backdrop,"Stage",new JournalBox(0,0,art,height));
                Landscape(portraits,holder,scene,art,height);
            }
            if(rows.Count!=0)See(rows[0].Chapter);
            var wash=JournalWidgets.Box(picture,"Wash",new JournalBox(0,0,art*.68f,height)).gameObject.AddComponent<OverviewWash>();
            wash.color=new Color(.08f,.05f,.02f,.9f);wash.raycastTarget=false;
            if(RomanceFolder.TryGetValue(person.Id,out var image))
                Portrait(picture,image,new JournalBox(art*.14f,0,art*.86f,height),true);
            Block(picture,"Seal",new JournalBox(40,52,6,58),Cinnabar);
            Text(picture,"Companion",new JournalBox(64,38,art-76,82),person.Name+(person.Pending?" · 见闻":""),person.Pending?42:50,InkPaper,true,TextAnchor.MiddleLeft);
            float y=0;
            foreach(var row in rows)
            {
                var chapter=row.Chapter;
                void Link(string branch,string title)
                {
                    var key=branch==null?"StoryOf_"+chapter.Id:"BondOf_"+branch+"_"+chapter.Id;
                    float indent=branch==null?0:44;
                    var b=TextAction(links,key,ref y,title,()=>Guard(()=>
                    {
                        if(overview==null || shelfRoot!=null || !links.gameObject.activeInHierarchy || coverPerson!=person.Id || !ShelfValid())return;
                        var fresh=JournalSource?.Invoke();
                        if(fresh==null || !fresh.OpenCharacterChapter(model,person.Id,chapter.Id,branch))return;
                        model.ForgetPageHistory();
                        LeaveOverview(()=>
                        {
                            coverChapter=true;
                            PreparePersonLeaf(fresh,person.Id);
                            RefreshBrowser(model.BranchFocusDetailId,true);
                            if(branch!=null && model.SelectedBranchContext!=null && model.AllowedEntryMode==EntryMode.CurrentWorld &&
                               currentEntry.isActiveAndEnabled && currentEntry.IsInteractable())
                            {
                                OpenCurrentAction();
                                coverPreview=model.Draft!=null;
                            }
                        });
                    }),trailingSpace:56,inset:indent);
                    var rect=(RectTransform)b.transform;
                    b.gameObject.AddComponent<JournalIndexRow>().Key=key;
                    b.gameObject.AddComponent<ChroniclePreview>().Show=()=>See(chapter);
                    var label=(Text)Caption(b);
                    label.fontSize=branch==null?32:28;
                    float w=rect.rect.width;
                    float tw=branch==null?Mathf.Clamp(JournalTypography.PreferredHeight(label,w*.43f)>56?w*.54f:w*.43f,340,w*.56f):w-96;
                    float h=branch==null?86:68;
                    Graphic date=null;
                    if(branch==null)
                    {
                        date=Text(rect,"When",new JournalBox(0,0,0,0),BeaconDetailText.Calendar(chapter.TimeLabel),24,InkSoft,false,TextAnchor.MiddleRight);
                        h=Math.Max(h,JournalTypography.PreferredHeight(date,w-tw-92)+18);
                    }
                    h=Math.Max(h,JournalTypography.PreferredHeight(label,tw)+18);
                    float dy=-rect.anchoredPosition.y;
                    Place(rect,new JournalBox(indent,dy,w,h));
                    Place(rect.Find("Ink"),new JournalBox(0,0,w,h));
                    label.alignment=TextAnchor.MiddleLeft;
                    Place(label.transform,new JournalBox(18,0,tw,h));
                    if(date!=null)Place(date.transform,new JournalBox(tw+32,0,w-tw-92,h));
                    else Block(rect,"BranchSeal",new JournalBox(-28,h/2-7,14,14),Cinnabar).localRotation=Quaternion.Euler(0,0,45);
                    var turn=Text(rect,"Turn",new JournalBox(w-50,0,40,h),"→",28,Cinnabar,true,TextAnchor.MiddleCenter);
                    b.GetComponent<JournalButtonFx>().SetAside(turn,date);
                    y=dy+h+12;
                }
                Link(null,chapter.Title);
                foreach(var branch in row.Branches)Link(branch.Id,branch.Title);
                y+=10;
            }
            Fit(links,height,y);
            if(y>height)links.gameObject.AddComponent<BookScroll>().Bind(links,height);
        }
        private bool finding;
        private bool SearchIndex=>!InkOverviewEnabled || finding && !model.RomanceMode && pagePositions.Count==0 && returnBook==null;
        private bool PersonIndex=>personLeaf==null && InkOverviewEnabled && !(coverChapter && pagePositions.Count==0) && model.RomanceMode && !model.RouteMode && model.Character!=null;
        private bool SinglePage=>!SearchIndex && !PersonIndex;
        private bool CoverBond=>personLeaf==null && coverChapter && pagePositions.Count==0 && model.SelectedBranchContext!=null && !model.ConditionsOpen;
        private bool WorldReview=>model.Draft?.Mode==EntryMode.CurrentWorld && executionState!=null && !returnReview;
        private bool RoleSheet=>InkOverviewEnabled && SinglePage && !returnReview && model.Draft?.Mode==EntryMode.NewRole && newCharacter!=null;
        private bool SmallSheet=>SinglePage && (model.Draft==null || CoverBond || WorldReview || RoleSheet) && !returnReview;
        private bool FromYearRoute=>model.RouteMode && AtBookDestination && returnBook.View==BookView.Years;
        // 只在书签对应的正文或来路页收起旧目录按钮，人物见闻沿用专页。
        private bool FromSearch=>AtBookDestination && returnBook.View==BookView.Search;
        private bool FromDetailShelf=>AtBookDestination && (returnBook.View==BookView.Shelf || FromSearch) &&
            !OnChapter && !OnPersonLeaf && !model.ReadingMode;
        private bool CompactPath=>SmallSheet && !model.ConditionsOpen && model.Draft==null &&
            (CoverBond || FromYearRoute || FromDetailShelf ||
                model.RouteMode && (chapterKey!=null || personLeaf!=null || pagePositions.Count>0));
        private float ArticleWidth=>Math.Min(1240,geometry.Details.Width);
        private float ArticleHeight=>Math.Min(650,layout.Height-396);

        // 短篇只铺一张笺。正文量完再定纸高，长文保留原有滚动和焦点。
        private void FitReadingSheet(RectTransform body,float measured)
        {
            if(!InkOverviewEnabled)return;
            foreach(var item in new[]{currentEntry,newEntry,back,conditionsButton,root.Find("Close").GetComponent<Button>()})
                JournalActionInk.Leaf(item);
            root.Find("Heading").gameObject.SetActive(true);
            JournalTypography.Set(Caption(root.Find("Close").GetComponent<Button>()),"返回");
            JournalTypography.Set(Caption(conditionsButton),"剧情条件");
            root.Find("Close").gameObject.SetActive(true);
            notice.gameObject.SetActive(true);
            bool small=SmallSheet;
            JournalTypography.Set(root.Find("Heading").GetComponent<Graphic>(),!small?"寻迹江湖":
                RoleSheet?(reviewing?"核对人物":"人物设定"):WorldReview?"动身之前":model.ConditionsOpen?"前情条件":CoverBond?"人物因缘":model.RouteMode?"起点与来路":"篇章");
            if(small && (model.ConditionsOpen || WorldReview || RoleSheet))back.gameObject.SetActive(false);
            float width=ArticleWidth;
            float height=Mathf.Clamp(measured+12,280,ArticleHeight);
            bool canRead=CompactPath && CanReadAtTitle;
            bool actions=canRead || currentEntry.gameObject.activeSelf || newEntry.gameObject.activeSelf || back.gameObject.activeSelf;
            float footer=actions?162:94;
            if(CoverBond || WorldReview)height=Math.Max(height,454);
            // 预览、采用和切回本局时，两枚切换签留在同一位置，长前情由左栏滚动。
            if(WorldReview && model.SelectedBranchContext?.HasOptionalPremise==true)height=ArticleHeight;
            float paper=height+132+footer;
            float x=(layout.Width-width)/2,y=(layout.Height-paper)/2;
            void Position(string key,JournalBox full,JournalBox compact)
            {
                var t=root.Find(key);
                if(t!=null)Place(t,small?compact:full);
            }
            Position("PlainSurface",layout.Sheet,new JournalBox(x-46,y,width+92,paper));
            Position("Margin",new JournalBox(layout.Sheet.X+28,layout.Sheet.Y+22,4,64),new JournalBox(x-18,y+29,5,56));
            Position("Heading",layout.Header,new JournalBox(x,y+26,364,66));
            Position("Conditions",geometry.Conditions,new JournalBox(x+width-706,y+29,218,60));
            Position("Spoilers",geometry.Spoilers,new JournalBox(x+width-470,y+29,274,60));
            Position("Close",geometry.Close,new JournalBox(x+width-176,y+29,176,60));
            Position("Notice",geometry.Notice,new JournalBox(x,y+height+134,width,76));
            float by=y+paper-83;
            Position("OpenOverview",new JournalBox(geometry.CatalogSource.X,geometry.CatalogSource.Y,160,geometry.CatalogSource.Height),
                new JournalBox(x,by,176,56));
            var primary=new JournalBox(x+(width-390)/2,by,390,56);
            Position("CurrentEntry",geometry.CurrentEntry,primary);
            Position("NewEntry",model.AllowedEntryMode==EntryMode.NewRole?geometry.CurrentEntry:geometry.NewEntry,
                model.AllowedEntryMode==EntryMode.NewRole?primary:new JournalBox(x+width-352,by,352,56));
            Position("Back",geometry.Back,new JournalBox(x+width-340,by,340,56));
            foreach(var btn in new[]{currentEntry,newEntry,yearButton,conditionsButton,spoilersButton,back,overviewReturn,root.Find("Close").GetComponent<Button>()})
                if(btn!=null)JournalWidgets.Stretch((RectTransform)btn.transform.Find("Ink"));
            spoilersButton.gameObject.SetActive(!RoleSheet && !CoverBond && !WorldReview);
            conditionsButton.gameObject.SetActive(!RoleSheet && !WorldReview && (!small || !model.ConditionsOpen) && (!CoverBond || model.Draft==null));
            var location=root.Find("Location");
            if(location!=null)location.gameObject.SetActive(!small);
            if(!small)return;
            if(model.ConditionsOpen)JournalTypography.Set(Caption(root.Find("Close").GetComponent<Button>()),"返回上页");
            Place(details,new JournalBox(x,y+114,width,height));
            var pane=new JournalBox(0,0,body.parent.GetComponent<RectTransform>().rect.width,height);
            Place(body.parent.parent,pane);
            Place(body.parent,pane);
            if(RoleSheet)
            {
                // 核对页用同一位置的“返回修改”接管焦点，留住刚填的数值。
                var closeDraft=root.Find("Close").GetComponent<Button>();
                closeDraft.gameObject.SetActive(!reviewing);
                if(!reviewing)
                {
                    JournalTypography.Set(Caption(closeDraft),"← 返回");
                    JournalActionInk.Leaf(closeDraft,secondary:true);
                }
                return;
            }
            if(WorldReview)
            {
                var closeReview=root.Find("Close").GetComponent<Button>();
                JournalTypography.Set(Caption(closeReview),"← 返回");
                JournalActionInk.Leaf(closeReview,secondary:true);
                return;
            }
            if(!CompactPath)return;
            var close=root.Find("Close").GetComponent<Button>();
            JournalTypography.Set(Caption(close),FromSearch?"← 返回查找":CoverBond?"← 返回人物":FromYearRoute?"← 返回年卷":FromDetailShelf?"← 返回选段":"← 返回上页");
            JournalActionInk.Leaf(close,secondary:true);
            if(canRead)
            {
                int stamp=detailGeneration;
                var read=widgets.Button(details,"PathLoad",new JournalBox(width-286,by-y-114,286,62),"读取存档  →",
                    ()=>Guard(()=>{if(stamp==detailGeneration && CompactPath && !PopupOpen && overview==null &&
                        shelfRoot==null && !model.Closed && model.AllowedEntryMode==EntryMode.NewRole)OpenTitleSlots?.Invoke();}));
                DeparturePanel.Align((RectTransform)read.transform);
                JournalActionInk.Leaf(read,main:true);
                Place(newEntry.transform,new JournalBox(x+width-522,by,212,62));
                JournalActionInk.Leaf(newEntry,secondary:true);
                if(!newEntry.interactable)newEntry.gameObject.SetActive(false);
            }
            else if(CompactPath && EmptyLibrary && newEntry.isActiveAndEnabled)
            {
                Place(newEntry.transform,new JournalBox(x+width-286,by,286,62));
                JournalActionInk.Leaf(newEntry,main:true);
                if(!newEntry.interactable)newEntry.gameObject.SetActive(false);
            }
            else if(currentEntry.isActiveAndEnabled)
            {
                Place(currentEntry.transform,new JournalBox(x+width-326,by,326,62));
                if(currentEntry.interactable)JournalActionInk.Leaf(currentEntry,main:true);
            }
        }

        private RectTransform underPage,shade;
        private GameObject coverFocus;
        private static void AllowCoverInput(RectTransform cover,bool enable)
        {
            var group=cover.GetComponent<CanvasGroup>()??cover.gameObject.AddComponent<CanvasGroup>();
            group.blocksRaycasts=group.interactable=enable;
            if(!enable)
            {
                cover.GetComponentInChildren<PortraitAside>()?.Clear();
                foreach(var scroll in cover.GetComponentsInChildren<ScrollRect>())scroll.StopMovement();
            }
        }

        private void OpenOverview()
        {
            if(!InkOverviewEnabled || overview!=null || disposed)return;
            try
            {
                // 返回时沿用同一张卷首和同一组按钮，绝不重建或重新加载人物。
                personLeaf=null;
                chapterKey=null;
                chapterTab=ChapterTab.Front;
                bool returning=underPage!=null;
                overview=returning?underPage:JournalWidgets.Box(root,"InkOverview",new JournalBox(0,0,layout.Width,layout.Height));
                underPage=null;
                if(shade!=null)shade.gameObject.SetActive(false);
                foreach(Transform child in root)
                {
                    if(child==overview || !child.gameObject.activeSelf)continue;
                    obscuredControls.Add(child.gameObject);
                    child.gameObject.SetActive(false);
                }
                if(returning)
                {
                    overview.SetAsLastSibling();
                    AllowCoverInput(overview,true);
                    var last=coverFocus;
                    coverFocus=null;
                    if(last==null || !last.activeInHierarchy)last=overview.Find("Year"+overviewYear)?.gameObject;
                    if(last!=null)inputSystem.SetSelectedGameObject(last);
                    return;
                }
                var paper=overview.gameObject.AddComponent<Image>();paper.color=InkPaper;paper.raycastTarget=true;
                portraits=overview.gameObject.AddComponent<NativePortraitLoader>();
                if(!OverviewYears().Contains(overviewYear))overviewYear=model.Selected?.Years[0]??OverviewYears().FirstOrDefault();
                DrawOverview();
                overview.SetAsLastSibling();
                Debug.Log("XUNJI_OVERVIEW 打开 年份="+overviewYear+" 尺寸="+layout.Width.ToString("0")+"x"+layout.Height.ToString("0")+" 缩放="+layout.Scale.ToString("0.###"));
            }
            catch(Exception error)
            {
                Debug.Log("XUNJI_OVERVIEW 打开失败，回到旧册页 "+error);
                if(overview!=null){overview.gameObject.SetActive(false);UnityEngine.Object.Destroy(overview.gameObject);}
                overview=null;portraits=null;
                RevealPage();
            }
        }
        private void SuspendOverview()
        {
            if(overview==null)return;
            var focus=inputSystem.currentSelectedGameObject;
            coverFocus=focus!=null && focus.transform.IsChildOf(overview)?focus:null;
            underPage=overview;overview=null;
            AllowCoverInput(underPage,false);
            underPage.SetAsFirstSibling();
            if(shade==null)
            {
                shade=Block(root,"PageShade",new JournalBox(0,0,layout.Width,layout.Height),new Color(.06f,.04f,.02f,.65f));
                shade.GetComponent<Image>().raycastTarget=true;
            }
            shade.SetSiblingIndex(1);
            shade.gameObject.SetActive(true);
            RevealPage();
        }
        private void RevealPage()
        {
            foreach(var control in obscuredControls)if(control!=null)control.SetActive(true);
            obscuredControls.Clear();
            // 搜索框收到焦点会排队激活文字编辑，下一帧可能从刚打开的核对页抢回焦点。
            if(yearButton!=null && yearButton.isActiveAndEnabled && yearButton.IsInteractable())
                inputSystem.SetSelectedGameObject(yearButton.gameObject);
            else if(conditionsButton!=null && conditionsButton.isActiveAndEnabled)
                inputSystem.SetSelectedGameObject(conditionsButton.gameObject);
        }
        private static readonly Dictionary<string,string> Landscapes=
            ChapterCover.All.ToDictionary(pair=>pair.Key,pair=>pair.Value.Scene,StringComparer.Ordinal);

        private int[] OverviewYears()=>model.Catalog.Events.SelectMany(entry=>entry.Years)
            .Distinct().OrderBy(year=>year).ToArray();

        private void DrawOverview()
        {
            for (int i=overview.childCount-1; i>=0; i--)
            {
                var child=overview.GetChild(i).gameObject;
                child.SetActive(false);
                // Destroy 到帧末才移除。重新定位年份时只认新按钮。
                child.name="Retired";
                UnityEngine.Object.Destroy(child);
            }
            void CoverFace(Button button,RectTransform picture,float width,float height,string title,string place,bool withCast)
            {
                float titleY=height*.47f;
                var ivory=new Color(1,.968f,.865f,1);
                var wash=JournalWidgets.Box(picture,"TitleWash",new JournalBox(0,0,width*(withCast?.84f:1),height)).gameObject.AddComponent<OverviewWash>();
                wash.raycastTarget=false;wash.color=new Color(.085f,.062f,.05f,.94f);
                // 场景异步放到最底，题字墨色位于人物后面。人物和场景都可能先从缓存拿到。
                var scene=picture.Find("Scene");
                wash.transform.SetSiblingIndex(scene==null?0:1);
                Block(button.transform,"Accent",new JournalBox(44,titleY-24,66,6),new Color(.87f,.29f,.18f,1));
                float textWidth=withCast?width*.405f:width-72;
                Text(button.transform,"CardTitle",new JournalBox(40,titleY,textWidth,78),title,
                    Math.Min(54,2*(int)((textWidth-8)/(2*Math.Max(1,title.Length)))),ivory,true,TextAnchor.MiddleLeft);
                Text(button.transform,"Place",new JournalBox(44,titleY+82,textWidth,52),place,30,InkPaper,false,TextAnchor.MiddleLeft);
                Block(button.transform,"OpenSeal",new JournalBox(44,height-96,138,58),Cinnabar);
                Text(button.transform,"OpenLabel",new JournalBox(44,height-96,138,58),"翻阅",30,ivory,true,TextAnchor.MiddleCenter);
                button.targetGraphic=Block(button.transform,"Focus",new JournalBox(0,height-7,width,7),Color.white).GetComponent<Image>();
                var focus=button.colors;
                focus.normalColor=Color.clear;focus.selectedColor=focus.highlightedColor=Cinnabar;focus.pressedColor=InkPaper;
                button.colors=focus;
            }
            float w=layout.Width, h=layout.Height, m=(w-Math.Min(w-144,1920))/2, inner=w-2*m;
            float bodyTop=144, bodyHeight=Math.Min(646,536+(h-1080)*.62f),left=inner*.565f,right=m+left+56;
            Block(overview,"Margin",new JournalBox(m,39,7,58),Cinnabar);
            Text(overview,"InkTitle",new JournalBox(m+23,15,340,104),"寻迹江湖",56,Ink,true,TextAnchor.MiddleLeft);
            if(JournalSource!=null)
            {
                if(model.Chart!=null)InkButton("OpenYears",new JournalBox(m+274,30,118,76),"年卷",OpenYears);
                InkButton("OpenPeople",new JournalBox(m+404,30,146,76),"人物志",OpenPeople);
                InkButton("OpenJournal",new JournalBox(m+562,30,118,76),"详录",OpenJournal);
            }
            var person=coverPerson==null?null:model.Catalog.Romance.Characters.FirstOrDefault(c=>c.Id==coverPerson);
            var journal=JournalSource?.Invoke();
            model.SetExperiencedDetails(journal?.Items.Where(i=>i.Matches(JournalFilter.Experienced)).Select(i=>i.Detail.Id));
            bool noJournal=journal==null;
            if(noJournal)coverPerson=null;
            InkButton("OpenClassic",new JournalBox(w-m-350,34,188,68),"查找",()=>
            {
                if(noJournal)LeaveOverview(()=>Browse(false),true);
                else OpenJournalView(BookView.Search);
            });
            InkButton("CloseOverviewPage",new JournalBox(w-m-146,34,146,68),coverPerson==null?"合卷":"返回",ReturnCover);
            Rule(new JournalBox(m,118,inner,2));

            var years=OverviewYears();
            float x=(w-years.Length*154)/2+165;
            // 分隔视图、年份和工具，不改变原来的点击区域。窄屏先让给按钮。
            float yearEnd=x+years.Length*154-6;
            if(x-(m+680)>24 && w-m-350-yearEnd>24)
            {
                Block(overview,"ViewDivider",new JournalBox((m+680+x)/2,47,2,42),CardEdge);
                Block(overview,"ToolsDivider",new JournalBox((yearEnd+w-m-350)/2,47,2,42),CardEdge);
            }
            foreach(var year in years)
            {
                int selectedYear=year;
                var tab=InkButton("Year"+year,new JournalBox(x,30,148,76),"第"+Numeral(year)+"年",
                    ()=>{if(overviewYear==selectedYear && coverPerson==null)return;coverPerson=null;overviewYear=selectedYear;DrawOverview();});
                bool active=coverPerson==null && year==overviewYear;
                tab.GetComponent<JournalButtonFx>().SetCurrent(active);
                if(active)Block(tab.transform,"Underline",new JournalBox(48,80,52,6),Cinnabar);
                x+=154;
            }
            void History(Button b,BeaconEvent entry,float x,float y,bool dark)
            {
                var label=JourneyLabels.Chapter(journal,entry);
                if(label.Length==0)return;
                if(dark)Block(b.transform,"HistoryPlate",new JournalBox(x,y,158,50),new Color(.13f,.09f,.06f,.80f));
                Text(b.transform,"History",new JournalBox(x,y,158,50),label,25,dark?InkPaper:label=="未经历"?InkSoft:Cinnabar,
                    true,dark?TextAnchor.MiddleCenter:TextAnchor.MiddleRight);
            }
            var events=model.Catalog.Filter(year:overviewYear).OrderBy(entry=>entry.OrderInYear(overviewYear)).ToArray();
            if(coverPerson!=null)DrawPersonCover(journal,person,m,bodyTop,inner,bodyHeight);
            else if(events.Length>0)
            {
                // 末年两篇按原版先后并列，选中后一篇再回卷也不交换左右位置。
                bool pair=events.Length==2 && Landscapes.ContainsKey(events[1].Id);
                var featured=pair?events[0]:events.FirstOrDefault(e=>e.Id==model.SelectedId)??events[0];
                if(pair){left=(inner-32)*.54f;right=m+left+32;}
                var cover=PlainButton(overview,"Card_"+featured.Id,new JournalBox(m,bodyTop,left,bodyHeight),()=>LeaveOverview(()=>SelectFromOverview(featured.Id)));
                var imageHeight=bodyHeight;
                var landscape=Block(cover.transform,"Landscape",new JournalBox(0,0,left,imageHeight),new Color(.76f,.72f,.62f,1));
                if(featured.Id=="jiangling-journey")
                    DrawStoryScene(landscape,new JournalBox(0,0,left,imageHeight),"M2007_02");
                else if(Landscapes.TryGetValue(featured.Id,out var scene))
                    Landscape(portraits,landscape,scene,left,imageHeight);
                DrawCoverCast(landscape,featured.Id,left,imageHeight,null);
                CoverFace(cover,landscape,left,imageHeight,featured.Title,featured.Place,true);
                History(cover,featured,42,34,true);
                float rowHeight=Math.Min(158,(bodyHeight-68)/Math.Max(1,events.Length-1));
                if(!pair)
                {
                    Block(overview,"YearSeal",new JournalBox(right,bodyTop+12,7,36),Cinnabar);
                    Text(overview,"IndexTitle",new JournalBox(right+22,bodyTop,inner-left-82,58),"同年纪事",36,Ink,true,TextAnchor.MiddleLeft);
                }
                int row=0;
                foreach(var entry in events.Where(e=>e!=featured))
                {
                    float width=w-m-right;
                    var area=pair?new JournalBox(right,bodyTop,width,imageHeight):new JournalBox(right,bodyTop+68+row++*rowHeight,width,rowHeight);
                    var button=PlainButton(overview,"Card_"+entry.Id,area,()=>LeaveOverview(()=>SelectFromOverview(entry.Id)));
                    if(pair)
                    {
                        var second=Block(button.transform,"Landscape",new JournalBox(0,0,width,imageHeight),InkSoft);
                        Landscape(portraits,second,Landscapes[entry.Id],width,imageHeight);
                        DrawCoverCast(second,entry.Id,width,imageHeight,null);
                        CoverFace(button,second,width,imageHeight,entry.Title,entry.Place,true);
                        History(button,entry,42,34,true);
                        continue;
                    }
                    var time=entry.Times.FirstOrDefault(t=>t.Year==overviewYear);
                    // 年份已在总览页眉。随活动推进的篇章留出标题行，不把其中一个任务的月份当作整篇日期。
                    bool fixedDate=entry.PeriodLabel.Length==0 && time!=null;
                    bool withPlace=rowHeight>=110;
                    float headline=withPlace?rowHeight*.60f:rowHeight-2;
                    // 紧凑行只省去地点。日期和经历各有一列，经历不可用时还给题名。
                    bool compact=!withPlace && JourneyLabels.Chapter(journal,entry).Length>0;
                    float titleWidth=width-(compact?(fixedDate?380:226):(fixedDate?256:60));
                    int titleSize=compact?Mathf.Min(32,Mathf.FloorToInt((titleWidth-4)/entry.Title.Length)):withPlace?36:32;
                    Text(button.transform,"Caption",new JournalBox(4,0,titleWidth,headline),entry.Title,titleSize,Ink,false,TextAnchor.MiddleLeft);
                    History(button,entry,width-214,withPlace?headline-8:(headline-50)*.5f,false);
                    if(withPlace)Text(button.transform,"Where",new JournalBox(6,headline-8,width-232,rowHeight-headline),entry.Place,27,InkSoft,false,TextAnchor.MiddleLeft);
                    if(fixedDate)Text(button.transform,"Date",new JournalBox(width-(compact?366:238),0,compact?144:182,headline),Numeral(time.Month)+"月"+time.StageLabel,26,InkSoft,false,TextAnchor.MiddleRight);
                    Text(button.transform,"Turn",new JournalBox(width-44,0,44,rowHeight),"→",31,Cinnabar,true,TextAnchor.MiddleRight);
                    Block(button.transform,"Line",new JournalBox(0,rowHeight-2,width,2),new Color(CardEdge.r,CardEdge.g,CardEdge.b,.32f));
                }
            }
            float y=bodyTop+bodyHeight+26;
            Rule(new JournalBox(m,y,inner,2));
            Block(overview,"PeopleSeal",new JournalBox(m,y+28,7,36),Cinnabar);
            Text(overview,"RomanceHeading",new JournalBox(m+22,y+12,320,66),"人物与因缘",36,Ink,true,TextAnchor.MiddleLeft);
            var characters=journal?.PortraitRoster(model)??model.Catalog.Romance.Characters.ToArray();
            if(characters.Length==0)return;
            // Unity 可能把 960 像素窗口映射到 1920 单位的画布，须按窗口真实占用宽度判断。
            int slots=StoryJournal.PortraitSlots(Screen.width,inner,w);
            Debug.Log("XUNJI_ROSTER 屏宽="+Screen.width+" 可见="+Math.Min(slots,characters.Length));
            int visible=Math.Min(slots,characters.Length),windows=characters.Length-visible;
            float gap=30,step=inner/visible,widthPer=step-gap;
            float cardHeight=Math.Min(300,h-y-110);
            float art=cardHeight-56;
            var panorama=Block(overview,"MountainWash",new JournalBox(m,y+82,inner,art),InkPaper);
            Landscape(portraits,panorama,"screen_mountain_road",inner,art);
            Block(panorama,"Paper",new JournalBox(0,0,inner,art),new Color(InkPaper.r,InkPaper.g,InkPaper.b,.74f));
            var strip=widgets.Scroll(overview,"PortraitRow",new JournalBox(m,y+82,inner,cardHeight),cardHeight);
            var rail=strip.GetComponentInParent<ScrollRect>();
            strip.sizeDelta=new Vector2(step*characters.Length,cardHeight);
            rail.vertical=false;rail.horizontal=true;rail.inertia=false;rail.scrollSensitivity=-step/6f;
            float trackWidth=Math.Min(640,inner*.38f);
            Button prev=null,nextPerson=null;
            if(windows>0)
            {
                // 滚动和点击共用同一个位置。箭头不占手柄导航，点完把焦点给刚移进来的画像。
                prev=PlainButton(overview,"PortraitPrev",new JournalBox(m+inner-trackWidth-126,y+10,58,62),()=>Step(-1));
                nextPerson=PlainButton(overview,"PortraitNext",new JournalBox(m+inner-trackWidth-62,y+10,58,62),()=>Step(1));
                foreach(var b in new[]{prev,nextPerson})
                {
                    b.navigation=new Navigation{mode=Navigation.Mode.None};
                    var colors=b.colors;
                    colors.disabledColor=Color.clear;
                    b.colors=colors;
                    Text(b.transform,"Caption",new JournalBox(0,0,58,62),b==prev?"←":"→",34,Cinnabar,true,TextAnchor.MiddleCenter);
                }
                void Step(int sign)
                {
                    if(strip==null || !strip.gameObject.activeInHierarchy)return;
                    var firstSlot=Mathf.Clamp(Mathf.RoundToInt(-strip.anchoredPosition.x/step)+sign,0,windows);
                    rail.StopMovement();
                    strip.anchoredPosition=new Vector2(-firstSlot*step,0);
                    JournalButton.FocusVisible(rail,sign>0);
                }
            }
            var marker=windows==0?null:ReadingRail.Across(rail,inner-trackWidth,trackWidth,characters.Length,visible,
                Text(overview,"PeopleRange",new JournalBox(m+inner-trackWidth-518,y+10,376,60),"",26,InkSoft,false,TextAnchor.MiddleRight),
                start=>characters[start].Name+" ～ "+characters[start+visible-1].Name);
            var position=windows==0?null:Text(overview,"PeoplePosition",new JournalBox(m+350,y+12,240,64),"",25,InkSoft,false,TextAnchor.MiddleLeft);
            // 题签和页码复用同一行，保留横卷的浏览位置。
            var note=JournalWidgets.Box(overview,"PortraitAside",new JournalBox(m+330,y+10,inner-330-(windows==0?0:trackWidth+136),64));
            var aside=note.gameObject.AddComponent<PortraitAside>();
            aside.Loader=portraits;
            aside.Prop=JournalWidgets.Box(note,"Prop",new JournalBox(0,1,62,60)).gameObject.AddComponent<RawImage>();
            aside.Prop.raycastTarget=false;
            aside.Prop.enabled=false;
            aside.Counter=position;
            aside.Caption=Text(note,"Caption",new JournalBox(68,0,note.rect.width-68,64),"",26,InkSoft,false,TextAnchor.MiddleLeft);
            aside.Caption.enabled=false;
            var ids=new List<string>();
            if(coverPerson==null)
            {
                foreach(var entry in events)
                {
                    var card=overview.Find("Card_"+entry.Id) as RectTransform;
                    if(card==null)continue;
                    bool large=card.rect.height>=bodyHeight-1;
                    var sign=Block(card,"PortraitLink",new JournalBox(large?card.rect.width-32:-15,large?0:10,large?15:8,large?48:32),Cinnabar);
                    sign.gameObject.SetActive(false);
                    aside.Signs.Add(sign.gameObject);
                    ids.Add(entry.Id);
                }
            }
            aside.Related=id=>ids.Select(key=>StoryJournal.PortraitLink(model,id,key)).ToArray();
            void Track()
            {
                if(strip==null || !strip.gameObject.activeInHierarchy)return;
                if(windows==0){portraitOffset=0;return;}
                portraitOffset=Mathf.Clamp(-strip.anchoredPosition.x/step,0,windows);
                marker.anchoredPosition=new Vector2(0,-portraitOffset*trackWidth/characters.Length);
                void EnableArrow(Button button,bool enabled)
                {
                    if(button==null || button.interactable==enabled)return;
                    button.interactable=enabled;
                    button.transform.Find("Caption").GetComponent<Graphic>().color=enabled?Cinnabar:new Color(.4f,.32f,.25f,.32f);
                }
                EnableArrow(prev,portraitOffset>.001f);
                EnableArrow(nextPerson,portraitOffset<windows-.001f);
                int firstSlot=Mathf.RoundToInt(portraitOffset);
                JournalTypography.Set(position,(firstSlot+1)+" – "+(firstSlot+visible)+" / "+characters.Length);
            }
            void RevealPerson(int slot)
            {
                if(strip==null || !strip.gameObject.activeInHierarchy)return;
                var start=Mathf.Clamp(-strip.anchoredPosition.x/step,Math.Max(0,slot-visible+1),Math.Min(slot,windows));
                rail.StopMovement();
                strip.anchoredPosition=new Vector2(-start*step,0);
                Track();
            }
            strip.anchoredPosition=new Vector2(-Mathf.Clamp(portraitOffset,0,windows)*step,0);
            rail.onValueChanged.AddListener(_=>
            {
                if(strip==null || !strip.gameObject.activeInHierarchy || aside==null)return;
                if(windows>0 && Mathf.Abs(-strip.anchoredPosition.x/step-portraitOffset)>.001f)aside.Clear();
                Track();
            });
            Track();
            for(int i=0;i<characters.Length;i++)
            {
                int slot=i;
                var ch=characters[slot];
                var card=PlainButton(strip,"Romance_"+ch.Id,new JournalBox(slot*step+gap*.5f,0,widthPer,cardHeight),()=>
                {
                    if(strip==null || !strip.gameObject.activeInHierarchy)return;
                    RevealPerson(slot);
                    ChooseCoverPerson(ch);
                });
                card.gameObject.AddComponent<ChronicleFocus>().Reveal=()=>RevealPerson(slot);
                // 翻看的那个人有朱线，键盘或手柄正在指向的人另有一对朱色边签。
                if(ch.Id==coverPerson)Block(card.transform,"SelectedPerson",new JournalBox(widthPer*.26f,cardHeight-5,widthPer*.48f,4),Cinnabar);
                // 侧边空隙透出同一幅远山，题签不参与立绘点击。
                RomanceFolder.TryGetValue(ch.Id,out var folder);
                Portrait(card.transform,folder??"印:"+ch.Name,new JournalBox(0,0,widthPer,art),true,ch.Name);
                Text(card.transform,"Caption",new JournalBox(0,art+1,widthPer,50),ch.Name,32,ch.Id==coverPerson?Cinnabar:Ink,true,TextAnchor.MiddleCenter);
                if(ch.Pending)
                {
                    var seal=Block(card.transform,"ReadingSeal",new JournalBox(widthPer-44,16,38,70),new Color(.45f,.29f,.17f,.90f));
                    Text(seal,"Tag",new JournalBox(0,1,38,68),"见\n闻",23,InkPaper,true,TextAnchor.MiddleCenter);
                }
                var mark=JournalWidgets.Box(card.transform,"PortraitFocus",new JournalBox(0,art,widthPer,52));
                float margin=(widthPer-ch.Name.Length*32)*.5f-23;
                Block(mark,"Left",new JournalBox(margin,13,5,26),Cinnabar);
                Block(mark,"Right",new JournalBox(widthPer-margin-5,13,5,26),Cinnabar);
                mark.gameObject.SetActive(false);
                var pointer=card.gameObject.AddComponent<PortraitFocus>();
                pointer.Mark=mark.gameObject;
                pointer.Person=ch.Id;
                pointer.ActorName=ch.Name;
                pointer.Aside=aside;
            }
            var mist=JournalWidgets.Box(overview,"PaperMist",new JournalBox(m,y+82+art*.78f,inner,art*.22f)).gameObject.AddComponent<PortraitMist>();
            mist.raycastTarget=false;
            mist.color=InkPaper;
            var first=overviewFocus==null?null:overview.GetComponentsInChildren<Button>().FirstOrDefault(b=>b.name==overviewFocus)?.transform;
            overviewFocus=null;
            if(first==null)first=overview.Find("Year"+overviewYear);
            if(first!=null)inputSystem.SetSelectedGameObject(first.gameObject);
        }

        private static void Landscape(NativePortraitLoader loader,RectTransform parent,string scene,float width,float height)
        {
            loader.Request("Assets/__Project/Images/Background/"+scene+".png",texture=>
            {
                if(parent==null || texture==null)return;
                var view=JournalWidgets.Box(parent,"Scene",new JournalBox(0,0,width,height)).gameObject.AddComponent<RawImage>();
                view.raycastTarget=false;
                view.texture=texture;
                float crop=width/height*texture.height/texture.width;
                float u=Math.Min(crop,1),v=Math.Min(1/crop,1);
                view.uvRect=new Rect((1-u)/2,(1-v)/2,u,v);
                view.transform.SetAsFirstSibling();
            });
        }
        private void LeaveOverview(Action then,bool searchMode=false)=>Guard(()=>
        {
            if(overview==null || shelfRoot!=null)return;
            SuspendOverview();
            finding=searchMode;coverChapter=coverPreview=false;
            pagePositions.Clear();returnBook=null;
            then();
            if(model.Draft==null)FocusBrowser();
        });
        private void FocusBrowser()
        {
            if(OnPersonLeaf){FocusPersonLeaf();return;}
            if(OnChapter){FocusChapter();return;}
            var target=SearchIndex?yearButton:PersonIndex?index.GetComponentsInChildren<Button>().FirstOrDefault(b=>
                b.IsInteractable() && b.GetComponent<JournalIndexRow>()?.Key==model.SelectedId):
                details.GetComponentsInChildren<Button>().FirstOrDefault(b=>b.IsInteractable() && b.name!="RelatedCharacter");
            if(SmallSheet && !CoverBond && model.SelectedBranch==null)target=conditionsButton;
            if(CompactPath)
            {
                var read=details.GetComponentsInChildren<Button>().FirstOrDefault(b=>b.name=="PathLoad");
                if(read!=null)target=read;
                else if(EmptyLibrary && newEntry.isActiveAndEnabled && newEntry.IsInteractable())target=newEntry;
                else if(currentEntry.isActiveAndEnabled && currentEntry.IsInteractable())target=currentEntry;
                else if(EmptyLibrary && CoverBond)target=root.Find("Close").GetComponent<Button>();
            }
            inputSystem.SetSelectedGameObject((target??conditionsButton).gameObject);
        }
        private void SelectFromOverview(string id)
        {
            if(!model.Browse(false) || !model.Select(id))return;
            chapterKey=id;
            chapterTab=ChapterTab.Front;
            RefreshBrowser(revealSelected:true);
        }
        private static string Display(string person)=>person.StartsWith("印:")?person.Substring(2):FolderName.TryGetValue(person,out var n)?n:person;
        private static string Numeral(int n)=>n>=0 && n<=10?"〇一二三四五六七八九十"[n].ToString():n==11?"十一":n==12?"十二":n.ToString();
        private Graphic Text(Transform parent,string name,JournalBox box,string value,int size,Color color,bool heading,TextAnchor anchor=TextAnchor.UpperLeft)
        {
            var g=widgets.Label(parent,name,box,value,size,heading);g.color=color;g.raycastTarget=false;
            if(g is UnityEngine.UI.Text t){t.alignment=anchor;t.horizontalOverflow=HorizontalWrapMode.Wrap;t.verticalOverflow=VerticalWrapMode.Overflow;}
            return g;
        }
        private static RectTransform Block(Transform parent,string name,JournalBox box,Color color)
        {var r=JournalWidgets.Box(parent,name,box);var i=r.gameObject.AddComponent<Image>();i.color=color;i.raycastTarget=false;return r;}
        private void Rule(JournalBox box)=>Block(overview,"Rule",box,new Color(.55f,.47f,.38f,.6f));
        private Button PlainButton(Transform parent,string name,JournalBox box,Action click)
        {
            var r=JournalWidgets.Box(parent,name,box);var hit=r.gameObject.AddComponent<Image>();hit.color=new Color(0,0,0,0.001f);
            r.gameObject.AddComponent<BeaconBackTarget>();
            var b=r.gameObject.AddComponent<JournalButton>();b.targetGraphic=hit;b.transition=Selectable.Transition.ColorTint;
            hit.color=Color.white;
            var colors=b.colors; colors.normalColor=Color.clear; colors.highlightedColor=colors.selectedColor=new Color(.52f,.35f,.22f,.14f); colors.pressedColor=new Color(.52f,.35f,.22f,.25f); b.colors=colors;
            b.onClick.AddListener(()=>{if(AcceptBookPress(b))Guard(click);});return b;
        }
        private Button InkButton(string name,JournalBox box,string caption,Action click)
        {
            var b=widgets.Button(overview,name,box,caption,()=>Guard(click));
            var label=b.transform.Find("Caption").GetComponent<UnityEngine.UI.Text>();
            label.alignment=TextAnchor.MiddleCenter;
            label.fontSize=name.StartsWith("Year",StringComparison.Ordinal)?32:30;
            label.rectTransform.anchoredPosition=Vector2.zero;
            label.rectTransform.sizeDelta=new Vector2(box.Width,box.Height);
            var effect=b.GetComponent<JournalButtonFx>();
            effect.IdleColor=name is "OpenYears" or "OpenPeople" or "OpenJournal"?Cinnabar:Ink;
            effect.ActiveColor=InkPaper;
            effect.SetCurrent(false);
            return b;
        }
        // 先放名字印章；立绘加载完再盖上（取头胸部分，宽高比跟格子一致）。“印:名字”只放印章。
        private void Portrait(Transform parent,string person,JournalBox box,bool front,string sealName=null,string eventId=null,NativePortraitLoader thumbnail=null)
        {
            var holder=JournalWidgets.Box(parent,front?"Front":"Back",box);
            var folder=person.Split('/')[0];
            var name=sealName??Display(folder);
            float d=Math.Min(box.Width,box.Height)*(front?.42f:.36f);
            var seal=Block(holder,"Seal",sealName!=null
                ?new JournalBox((box.Width-d)*.5f,(box.Height-d)*.5f,d,d)
                :new JournalBox(box.Width-d-8,box.Height-d-8,d,d),Cinnabar);
            Text(seal,"SealText",new JournalBox(0,0,d,d),name,Math.Max(18,(int)(d/Math.Max(2,name.Length)*.9f)),new Color(.97f,.93f,.86f,1),true,TextAnchor.MiddleCenter);
            var loader=thumbnail??portraits;
            if(person.StartsWith("印:") || loader==null)return;
            holder.gameObject.AddComponent<RectMask2D>();
            var owner=overview;
            string pose=person==folder?person+"/normal":person;
            void PlacePortrait(Texture2D texture)
            {
                if(holder==null || (thumbnail==null && overview!=owner && underPage!=owner))return;
                if(texture==null)
                {
                    if(person!=folder && loader!=null)
                    {
                        person=folder;
                        loader.Request(NativePortraitLoader.Prefix+folder+"/normal.png",PlacePortrait);
                    }
                    return;
                }
                var img=JournalWidgets.Box(holder,"Image",new JournalBox(0,0,box.Width,box.Height)).gameObject.AddComponent<StandingPortrait>();
                img.transform.SetAsFirstSibling();
                var bounds=PortraitBounds.TryGetValue(person,out var area) || PortraitBounds.TryGetValue(folder,out area)?area:new Rect(0,0,1,1);
                bool rain=thumbnail==null && holder.gameObject.activeInHierarchy && eventId=="rain-encounter" && person=="Girl4_龍湘";
                // 小图只取上身，不循环演动作。主图沿用原来的全身比例与剑势。
                bool leaf=thumbnail!=null && (parent.name=="ChapterArt" || parent.name=="PersonArt");
                img.Pose(texture,bounds,box.Width,box.Height*(thumbnail==null?1f:parent.name=="PersonArt"?1.51f:leaf?1.36f:1.52f),sealName!=null,front,rain);
                if(thumbnail!=null)
                {
                    var rect=img.rectTransform;
                    rect.anchoredPosition=new Vector2(rect.anchoredPosition.x,-box.Height*(leaf?(front?.105f:.165f):(front?.055f:.15f)));
                }
                seal.gameObject.SetActive(person.StartsWith("印:"));
                if(rain)loader.Request(NativePortraitLoader.Prefix+person+"/angry3.png",challenge=>
                {
                    if(img!=null && overview==owner)img.PlayRainEncounter(challenge,bounds,box.Width,box.Height,front);
                });
            }
            loader.Request(NativePortraitLoader.Prefix+pose+".png",PlacePortrait);
        }

        private void DrawCoverCast(RectTransform panel,string id,float width,float height,NativePortraitLoader thumbnail)
        {
            if(!ChapterCover.All.TryGetValue(id,out var cover))return;
            bool small=thumbnail!=null;
            for(int i=cover.Cast.Length-1;i>=0;i--)
            {
                bool solo=cover.Cast.Length==1;
                float x=small?(solo?.48f:i==0?.29f:.63f):(solo?.48f:i==0?.427f:.722f);
                float w=small?(solo?.47f:i==0?.38f:.35f):(solo?.49f:i==0?.34f:.275f);
                Portrait(panel,cover.Cast[i],new JournalBox(width*x,0,width*w,height),i==0,eventId:id,thumbnail:thumbnail);
            }
        }
    }
}
