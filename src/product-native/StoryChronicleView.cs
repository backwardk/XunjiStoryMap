using System;
using System.Linq;
using MortalStoryMap.NativeJournal;
using UnityEngine;
using UnityEngine.UI;
using Xunji.Product;

namespace Xunji.ProductNative
{
    internal sealed class ChronicleFocus:MonoBehaviour,UnityEngine.EventSystems.ISelectHandler
    {
        internal Action Reveal;
        public void OnSelect(UnityEngine.EventSystems.BaseEventData data)
        {
            if(!(data is UnityEngine.EventSystems.PointerEventData))Reveal?.Invoke();
        }
    }

    // 只更新左幅所看的篇章。移到另一行不会应用前情，也不改变当前存档。
    internal sealed class ChroniclePreview:MonoBehaviour,UnityEngine.EventSystems.ISelectHandler,UnityEngine.EventSystems.IPointerEnterHandler
    {
        internal Action Show;
        public void OnSelect(UnityEngine.EventSystems.BaseEventData data)=>Show?.Invoke();
        public void OnPointerEnter(UnityEngine.EventSystems.PointerEventData data)=>Show?.Invoke();
    }

    public sealed partial class NativeBeaconPage
    {
        private void OpenYears()=>OpenJournalView(BookView.Years);
        private void OpenPeople()=>OpenJournalView(BookView.People);
        private enum BookView { Shelf, Years, People, Search }

        // 与详录共用遮罩、素材生命周期和返回路径。翻页不改本局或旧目录选择。
        private sealed class Chronicle
        {
            private readonly NativeBeaconPage page;
            private readonly StoryJournal story;
            private readonly ChroniclePeriod[] periods;
            private readonly RectTransform root;
            private readonly float left,width,height;
            private int year,index,part;
            private string person;
            private bool people;
            private BeaconBrowserModel Model=>page.model;
            private NativePortraitLoader Art=>page.shelfArt;
            private bool Active(int stamp)=>root!=null && root==page.shelfRoot && stamp==page.shelfGeneration && page.ShelfValid();

            private BookPlace resume,previous;
            private Button back,previousPage,nextPage;
            internal Chronicle(NativeBeaconPage host,StoryJournal journal,bool byPerson,BookPlace place)
            {
                page=host;story=journal;root=page.shelfRoot;
                left=page.ShelfLeft;width=page.ShelfWidth;height=page.layout.Height;
                periods=story.Calendar(Model).ToArray();
                year=periods.Any(t=>t.Year==page.overviewYear)?page.overviewYear:periods.FirstOrDefault()?.Year??1;
                index=Math.Max(0,Array.FindIndex(periods,t=>t.Year==year));
                person=page.coverPerson;
                people=byPerson || periods.Length==0;
                if(place==null)return;
                if(people)
                {
                    if(Model.Catalog.Romance.Characters.Any(c=>c.Id==place.Person)){person=place.Person;resume=place;}
                    return;
                }
                int slot=Array.FindIndex(periods,t=>t.Nodes.Any(n=>n.Mission==place.Mission));
                if(slot<0)return;
                index=slot;year=periods[slot].Year;
                part=Array.FindIndex(periods[slot].Nodes.ToArray(),n=>n.Mission==place.Mission);
                resume=place;previous=place.Previous;
            }

            private void Finish(bool selected,string focus)
            {
                if(!selected)return;
                var place=new BookPlace {View=people?BookView.People:BookView.Years,Focus=focus,Person=person};
                if(people)place.Scroll=root.Find("ChronicleChapters").GetComponent<ScrollRect>().content.anchoredPosition.y;
                else
                {
                    place.Mission=periods[index].Nodes[part].Mission;
                    place.Previous=previous;
                    place.Scroll=rail.content.anchoredPosition.x;
                }
                page.LeaveBook(place);
            }

            private Button Tab(string key,float x,float y,float w,string title,Action action,bool active=false)=>
                Slip(page.ShelfButton(root,key,new JournalBox(x,y,w,68),title,action,active));
            private void Label(string key,float x,float y,float w,float h,string title,int size,bool accent=false)=>
                page.Text(root,key,new JournalBox(x,y,w,h),title,size,accent?Cinnabar:Ink,true,TextAnchor.MiddleLeft);
            private Button Link(RectTransform p,string key,ref float y,string title,Action action,float inset=0)
            {
                int stamp=page.shelfGeneration;
                var b=page.TextAction(p,key,ref y,title,()=>page.Guard(()=>{if(Active(stamp))action();}),trailingSpace:54,inset:inset);
                b.gameObject.AddComponent<JournalIndexRow>().Key=key;
                return b;
            }

            internal void Draw()
            {
                Clear(root);++page.shelfGeneration;
                Block(root,"Seal",new JournalBox(left,46,8,55),Cinnabar);
                Label("Section",left+26,22,340,100,people?"人物因缘":"江湖年卷",48);
                back=Tab("ChronicleBack",left+width-178,39,178,previous==null?"返回":"返回上段",page.BackJournal);
                Block(root,"Rule",new JournalBox(left,128,width,2),Faint);
                if(people)DrawPeople();else DrawYear();
                var place=resume;resume=null;
                if(place==null)return;
                var focus=root.GetComponentsInChildren<Button>().FirstOrDefault(b=>b.name==place.Focus);
                if(focus==null || !focus.IsInteractable())return;
                if(people)
                {
                    var scroll=focus.GetComponentInParent<ScrollRect>();
                    if(scroll!=null)scroll.content.anchoredPosition=new Vector2(0,Mathf.Clamp(place.Scroll,0,Math.Max(0,scroll.content.rect.height-scroll.viewport.rect.height)));
                }
                page.inputSystem.SetSelectedGameObject(focus.gameObject);
            }

            private ScrollRect rail;
            private Button[] cards;
            private Button[] yearTabs;
            private RectTransform marker,article;
            private int startWindow=-1,articleStamp;
            private float stride,scaleWidth,mapX;
            private const int Visible=5;

            private void DrawYear()
            {
                int stamp=page.shelfGeneration;
                var years=periods.Select(t=>t.Year).Distinct().ToArray();
                yearTabs=new Button[years.Length];
                float tabStep=Math.Min(182,(width-470)/years.Length);
                for(int i=0;i<years.Length;i++)
                {
                    int y=years[i];
                    yearTabs[i]=Tab("ChronicleYear"+y,left+i*tabStep,148,tabStep-12,"第"+Numeral(y)+"年",
                        ()=>Choose(Array.FindIndex(periods,t=>t.Year==y),0,true),year==y);
                }
                // 刻度标出全卷位置。年份仅作定位，不截断相邻年月。
                mapX=left+years.Length*tabStep+46;
                scaleWidth=left+width-340-mapX;
                previousPage=Tab("ChroniclePrev",left+width-300,148,144,"往前",()=>Shift(-1));
                nextPage=Tab("ChronicleNext",left+width-144,148,144,"往后",()=>Shift(1));

                stride=(width+24)/Visible;
                var strip=page.widgets.Scroll(root,"ChronicleRail",new JournalBox(left,228,width,316),316);
                rail=strip.GetComponentInParent<ScrollRect>();
                // 本版 ScrollRect 在仅横向时会把纵向轮量反号映射到 X。向下滚应看到后面的月份。
                // 27412509 的 InputSystemUIInputModule.OnScrollCallback 将一格 120 乘以 0.05。
                const float wheelUnits=120f*.05f;
                rail.vertical=false;rail.horizontal=true;rail.inertia=false;rail.scrollSensitivity=-stride/wheelUnits;
                float length=stride*periods.Length-24;
                strip.sizeDelta=new Vector2(length,316);
                var range=page.Text(root,"YearRange",new JournalBox(mapX,40,scaleWidth,66),"",25,InkSoft,false,TextAnchor.MiddleCenter);
                marker=ReadingRail.Across(rail,mapX-left,scaleWidth,periods.Length,Math.Min(Visible,periods.Length),range,
                    first=>Date(periods[first])+" ～ "+Date(periods[Math.Min(first+Visible-1,periods.Length-1)]));
                Block(strip,"Axis",new JournalBox(0,20,length,2),InkSoft);
                cards=new Button[periods.Length];
                for(int i=0;i<periods.Length;i++)
                {
                    int slot=i;
                    var b=page.PlainButton(strip,"Period_"+periods[i].Nodes[0].Mission,
                        new JournalBox(stride*i,0,stride-24,312),()=>
                        {if(Active(stamp))Choose(slot,slot==index?part:0,false);});
                    // 焦点线另绘，透明命中面不应在时间刻度背后留下旧的悬停色。
                    b.GetComponent<Image>().color=Color.clear;
                    cards[i]=b;
                    b.gameObject.AddComponent<ChronicleFocus>().Reveal=()=>{if(Active(stamp))Reveal(slot,false);};
                }
                article=JournalWidgets.Box(root,"Article",new JournalBox(0,0,page.layout.Width,height));
                startWindow=-1;
                rail.onValueChanged.AddListener(_=>{if(Active(stamp))ShowWindow();});
                if(resume!=null)rail.content.anchoredPosition=new Vector2(resume.Scroll,0);
                Reveal(index,resume==null);
                ShowWindow();
                DrawArticle();
            }

            private void Shift(int step)
            {
                float pos=-rail.content.anchoredPosition.x/stride;
                int first=step>0?Mathf.FloorToInt(pos+.0001f):Mathf.CeilToInt(pos-.0001f);
                int slot=first+(step>0?Visible:-1);
                if(slot>=0 && slot<periods.Length)Choose(slot,0,false);
            }
            private void Reveal(int slot,bool align)
            {
                float x=-rail.content.anchoredPosition.x;
                float target=align?slot*stride:Mathf.Clamp(x,(slot-Visible+1)*stride,slot*stride);
                target=Mathf.Clamp(target,0,Math.Max(0,rail.content.rect.width-width));
                rail.StopMovement();
                rail.content.anchoredPosition=new Vector2(-target,0);
                ShowWindow();
            }
            private static void Edge(Button tab,bool available,string action,string bound)
            {
                if(tab.interactable==available)return;
                tab.interactable=available;
                JournalTypography.Set(Caption(tab),available?action:bound);
                tab.transform.Find("Hem").gameObject.SetActive(available);
                var fx=tab.GetComponent<JournalButtonFx>();
                fx.IdleColor=available?Ink:InkSoft;
                fx.FocusInk=(focused,hovered)=>tab.interactable && (focused || hovered);
                fx.SetCurrent(false);
            }
            private void ShowWindow()
            {
                int end=Math.Max(0,periods.Length-Visible);
                float pos=Mathf.Clamp(-rail.content.anchoredPosition.x/stride,0,end);
                Edge(previousPage,pos>.0001f,"往前","卷首");
                Edge(nextPage,pos<end-.0001f,"往后","卷末");
                var focus=page.inputSystem.currentSelectedGameObject;
                if((focus==previousPage.gameObject && !previousPage.interactable) ||
                   (focus==nextPage.gameObject && !nextPage.interactable))
                    page.inputSystem.SetSelectedGameObject(cards[focus==previousPage.gameObject?0:cards.Length-1].gameObject);
                marker.anchoredPosition=new Vector2(0,-pos*scaleWidth/periods.Length);
                int first=Mathf.FloorToInt(pos+.0001f);
                if(first==startWindow)return;
                startWindow=first;
                MarkYear();
                // 只为视口和两侧缓冲区请求原版场景。未显示的行保留导航按钮，避免手柄在卷边断开。
                for(int i=Math.Max(0,first-1);i<Math.Min(cards.Length,first+Visible+2);i++)
                    if(cards[i].transform.childCount==0)DrawCard(i);
            }
            private void DrawCard(int i)
            {
                var b=cards[i];Clear(b.transform);
                var period=periods[i];bool chosen=i==index;
                var shown=period.Nodes[chosen?part:0];
                float cw=stride-24;
                var dot=Block(b.transform,"DateSeal",new JournalBox(cw/2-12,20,17,17),chosen?Cinnabar:InkSoft);
                dot.localRotation=Quaternion.Euler(0,0,45);
                var mount=Block(b.transform,"Mount",new JournalBox(0,42,cw,268),chosen?new Color(.84f,.76f,.61f,1):new Color(.89f,.85f,.76f,1));
                Cover(mount,shown,cw,150);
                int count=period.Nodes.Count;
                if(count>1)
                {
                    Block(mount,"PartSeal",new JournalBox(cw-86,0,76,44),Cinnabar);
                    page.Text(mount,"More",new JournalBox(cw-86,0,76,44),Numeral(count)+"段",24,InkPaper,true,TextAnchor.MiddleCenter);
                }
                page.Text(mount,"Date",new JournalBox(16,158,cw-32,42),Date(period),24,chosen?Cinnabar:InkSoft,false,TextAnchor.MiddleLeft);
                string title=Episode(shown);
                page.Text(mount,"Title",new JournalBox(16,194,cw-32,64),title,title.Length>10?25:30,Ink,true,TextAnchor.MiddleLeft);
                if(chosen)Block(b.transform,"Current",new JournalBox(0,303,cw,7),Cinnabar);
                // 朱线认展开的段落，左上墨签只跟随手柄、键盘和鼠标。
                var mark=Block(b.transform,"Focus",new JournalBox(0,42,7,42),Color.white).GetComponent<Image>();
                b.targetGraphic=mark;
                var colors=b.colors;
                // 朱线只认下方展开的那一段。移鼠与方向键探看别处时分别用淡墨、浓墨。
                colors.normalColor=Color.clear;
                colors.highlightedColor=InkSoft;
                colors.selectedColor=colors.pressedColor=Ink;
                colors.fadeDuration=0;
                b.colors=colors;
            }
            // 只给明点的后续留书签。手动换线就从新位置开始，滚动或移焦不入栈。
            internal bool TryBack()
            {
                while(previous!=null)
                {
                    var origin=previous;
                    previous=origin.Previous;
                    int slot=Array.FindIndex(periods,t=>t.Nodes.Any(n=>n.Mission==origin.Mission));
                    if(slot<0)continue;
                    int branch=Array.FindIndex(periods[slot].Nodes.ToArray(),n=>n.Mission==origin.Mission);
                    rail.content.anchoredPosition=new Vector2(origin.Scroll,0);
                    Choose(slot,branch,false,previous);
                    var link=article.GetComponentsInChildren<Button>().FirstOrDefault(b=>b.name==origin.Focus);
                    if(link!=null && link.IsInteractable())page.inputSystem.SetSelectedGameObject(link.gameObject);
                    return true;
                }
                return false;
            }

            private void Choose(int slot,int branch,bool align,BookPlace trail=null)
            {
                if(slot<0 || slot>=periods.Length)return;
                if(slot==index && branch==part && !align){Reveal(index,false);return;}
                previous=trail;
                JournalTypography.Set(Caption(back),previous==null?"返回":"返回上段");
                int old=index;
                index=slot;part=branch;year=periods[index].Year;
                Reveal(index,align);
                if(index!=old)DrawCard(old);
                DrawCard(index);
                MarkYear();
                DrawArticle();
            }

            // 同旬的几段放在一起。右栏只列游戏已登记的实线后继，点它只换所看的段落。
            private void DrawArticle()
            {
                Clear(article);
                int generation=++articleStamp;
                var selected=periods[index];var node=selected.Nodes[part];
                var focus=cards[index];
                float top=576,h=height-top-56,artw=Math.Min(width*.40f,h*1.78f);
                // 条件与来路分栏。三条来路共存时也能在同一屏读到原版要求。
                float imageHeight=h;
                if(node.Note.Length>0)
                {
                    string hint=ChartCaption.Note(node.Mission,node.Note);
                    var note=page.Text(article,"Condition",new JournalBox(left+18,top,artw-26,48),hint,26,Ink,false);
                    float textHeight=Mathf.Ceil(JournalTypography.PreferredHeight(note,artw-26))+8;
                    imageHeight=h-textHeight-18;
                    if(imageHeight>=188)
                    {
                        Place(note.transform,new JournalBox(left+18,top+h-textHeight,artw-26,textHeight));
                        Block(article,"NoteSeal",new JournalBox(left,top+h-textHeight+6,5,30),Cinnabar);
                    }
                    else
                    {
                        // 后续游戏若增加更长的条件，不压住图题。
                        imageHeight=188;
                        var area=h-imageHeight-18;
                        var copy=page.widgets.Scroll(article,"LongCondition",new JournalBox(left,top+imageHeight+18,artw,area),textHeight);
                        note.transform.SetParent(copy,false);
                        Place(note.transform,new JournalBox(0,0,copy.rect.width,textHeight));
                        FitLinks(copy,area,textHeight);
                    }
                }
                var art=Block(article,"FullScene",new JournalBox(left,top,artw,imageHeight),InkSoft);
                Cover(art,node,artw,imageHeight);
                float x=left+artw+40,available=width-artw-40;
                // 多段占用同一条横卷刻度。页签按题名留足字宽，避免长题挤满而短题空一半。
                TitleOnScene(art,artw,imageHeight,selected,node);
                var starts=story.TimelineStarts(Model,node.Mission);
                float linksTop=top+4;
                if(selected.Nodes.Count>1)
                {
                    float weight=selected.Nodes.Sum(n=>Episode(n).Length+6);
                    float cursor=x;
                    for(int i=0;i<selected.Nodes.Count;i++)
                    {
                        int branch=i;
                        var option=selected.Nodes[i];
                        string title=Episode(option);
                        float span=(available+10)*(title.Length+6)/weight;
                        var tab=Slip(page.ShelfButton(article,"PeriodPart_"+option.Mission,
                            new JournalBox(cursor,top,span-10,68),title,
                            ()=>{if(generation==articleStamp)Choose(index,branch,false);},i==part));
                        ((Text)Caption(tab)).fontSize=Mathf.Clamp(Mathf.FloorToInt((span-30)/title.Length),24,30);
                        if(i==part && part>0)focus=tab;
                        cursor+=span;
                    }
                    linksTop=top+88;
                }

                var after=Model.Chart.Edges.Where(e=>!e.Weak && e.From==node.Mission)
                    .Select(e=>Model.Chart.Find(e.To)).Where(n=>n!=null).ToArray();
                float w=after.Length==0?available:available*.53f;
                float space=height-56-linksTop;
                void Heading(string name,float dx,string label,float length)
                {
                    Block(article,name+"Seal",new JournalBox(dx,9+linksTop,6,30),Cinnabar);
                    page.Text(article,name,new JournalBox(dx+20,linksTop,170,50),label,31,Ink,true,TextAnchor.MiddleLeft);
                    Block(article,name+"Rule",new JournalBox(dx+label.Length*32+38,linksTop+26,length-label.Length*32-62,2),Faint);
                }
                Heading("From",x,node.Routes.Count==0?"由前段起":starts.Count>1?"选择来路":"剧情起点",w);
                var body=page.widgets.Scroll(article,"ChronicleRoutes",new JournalBox(x,linksTop+62,w,space-62),space-62);
                float pos=0;
                foreach(var route in starts)
                {
                    var label=node.Routes.Count==0?"从「"+route.Title+"」起":
                        starts.Count==1 && route.CustomPremise.Length==0 && route.Via.Length==0?"从「"+route.Title+"」起":Model.Routes.ViaCaption(route);
                    if(node.Routes.Count==0 && starts.Count>1 && starts.Count(r=>r.Title==route.Title)>1)
                        label+=" · "+Model.Routes.ViaCaption(route);
                    var choice=Link(body,"PeriodStart_"+route.Id,ref pos,label,()=>
                    {if(generation==articleStamp)Finish(story.SelectTimeline(Model,node.Mission,route.Id),"PeriodStart_"+route.Id);});
                    Row(choice,true);
                }
                FitLinks(body,space-62,pos);

                if(after.Length>0)
                {
                    float column=x+w+26;
                    Heading("Following",column,"查看后续",available-w-26);
                    var tree=page.widgets.Scroll(article,"ChronicleAfter",new JournalBox(column,linksTop+62,available-w-26,space-62),space-62);
                    float y=0,last=0;
                    foreach(var child in after)
                    {
                        int slot=Array.FindIndex(periods,p=>p.Nodes.Contains(child));
                        if(slot<0)continue;
                        int sub=Array.IndexOf(periods[slot].Nodes.ToArray(),child);
                        int stamp=page.shelfGeneration;
                        var b=page.TextAction(tree,"Following_"+child.Mission,ref y,Episode(child),()=>page.Guard(()=>
                        {
                            if(!Active(stamp) || generation!=articleStamp)return;
                            Choose(slot,sub,false,new BookPlace {Mission=node.Mission,Focus="Following_"+child.Mission,
                                Scroll=rail.content.anchoredPosition.x,Previous=previous});
                        }),trailingSpace:54,inset:38);
                        b.gameObject.AddComponent<JournalIndexRow>().Key=b.name;
                        Row(b);
                        float mid=((RectTransform)b.transform).rect.height/2;
                        float start=y-12-2*mid;
                        Block(b.transform,"Fork",new JournalBox(-28,last-start,2,start+mid-last),Faint);
                        Block(b.transform,"Twig",new JournalBox(-28,mid,23,2),Faint);
                        Block(b.transform,"Joint",new JournalBox(-34,mid,10,10),InkSoft).localRotation=Quaternion.Euler(0,0,45);
                        last=start+mid;
                    }
                    FitLinks(tree,space-62,y);
                }
                page.inputSystem.SetSelectedGameObject(focus.gameObject);
            }

            private static readonly Color Faint=new Color(.37f,.26f,.15f,.34f);

            private static string Episode(RouteChartNode node)=>node.Mission switch
            {
                "M5001_00"=>"道别 · 独立开场",
                "M5001_01"=>"道别 · 求亲之后",
                _=>node.Title
            };

            private static string Date(ChroniclePeriod period)
            {
                var raw=period.Time;
                var prefix="第"+period.Year+"年";
                if(!raw.StartsWith(prefix,StringComparison.Ordinal))return raw;
                string rest=raw.Substring(prefix.Length);
                int monthEnd=rest.IndexOf('月');
                return monthEnd>0 && int.TryParse(rest.Substring(0,monthEnd),out var month)
                    ?Numeral(period.Year)+"年"+Numeral(month)+rest.Substring(monthEnd):raw;
            }

            // 年份和人名共用薄签。短签居中，已选的保留原版笔触。
            private static Button Slip(Button b)
            {
                var paper=b.transform.Find("ActionInk")?.GetComponent<Graphic>();
                if(paper!=null)paper.enabled=false;
                float w=((RectTransform)b.transform).rect.width;
                Block(b.transform,"Hem",new JournalBox(7,64,w-14,2),Faint);
                var label=(Text)Caption(b);
                label.fontSize=29;
                return b;
            }

            // 起点有整行边框，后续用细线和缩进区分。焦点仍由原版导航接管。
            private void Row(Button b,bool primary=false)
            {
                var rect=(RectTransform)b.transform;
                var t=(Text)Caption(b);
                float w=rect.rect.width,h=rect.rect.height;
                t.alignment=TextAnchor.MiddleLeft;
                Place(t.transform,new JournalBox(24,0,w-80,h));
                if(primary)
                {
                    Block(rect,"StartTop",new JournalBox(0,0,w,2),Faint);
                    Block(rect,"StartBottom",new JournalBox(0,h-2,w,2),Faint);
                    Block(rect,"StartLeft",new JournalBox(0,0,3,h),Cinnabar);
                    Block(rect,"StartRight",new JournalBox(w-2,0,2,h),Faint);
                }
                var arrow=page.Text(rect,"Turn",new JournalBox(w-55,0,48,h),"→",26,primary?Cinnabar:InkSoft,false,TextAnchor.MiddleCenter);
                // 文字与底纹一起换色，长来路永不挤进右端。
                b.GetComponent<JournalButtonFx>().SetAside(arrow);
            }

            private void TitleOnScene(RectTransform art,float w,float h,ChroniclePeriod period,RouteChartNode node)
            {
                var wash=JournalWidgets.Box(art,"Wash",new JournalBox(0,0,w,h)).gameObject.AddComponent<OverviewWash>();
                wash.color=new Color(.055f,.045f,.04f,.96f);wash.raycastTarget=false;
                var name=Episode(node);
                int size=Mathf.Clamp(Mathf.FloorToInt((w*.78f-40)/name.Length),32,46);
                Block(art,"SceneSeal",new JournalBox(38,h-152,54,6),Cinnabar);
                page.Text(art,"SceneDate",new JournalBox(38,h-140,w-66,48),Date(period),27,InkPaper,false,TextAnchor.MiddleLeft);
                page.Text(art,"SceneTitle",new JournalBox(36,h-100,w-56,76),name,size,Color.white,true,TextAnchor.MiddleLeft);
            }

            private static void FitLinks(RectTransform content,float space,float total)
            {
                Fit(content,space,total);
                if(total>space)content.gameObject.AddComponent<BookScroll>().Bind(content,space);
            }

            private void Cover(RectTransform target,RouteChartNode node,float w,float h)
            {
                var scene=StorySceneIndex.Find(node.Mission);
                if(scene!=null){Landscape(Art,target,scene,w,h);return;}
                // 后续游戏新增的节点，尚未配图时先沿用本章。未找到章时保留素色与标题。
                var chapter=Model.Catalog.Events.FirstOrDefault(e=>e.Details.Any(d=>d.AnchorMission==node.Mission) ||
                    MenuEntryRegistry.Current.RoutesFor(e.Id).Any(id=>node.Routes.Contains(id)));
                if(chapter!=null)page.DrawShelfImage(target,chapter,w,h,false);
            }

            private void DrawPeople()
            {
                var roster=story.PortraitRoster(Model);
                if(roster.Length==0)return;
                // 从卷首来就沿用选中的人，从详情回来则优先用原书签。
                person=StoryJournal.RosterSelection(roster,person);
                float each=width/roster.Length,x=left;
                Button focus=null;
                foreach(var who in roster)
                {
                    var b=Tab("ChroniclePerson_"+who.Id,x,153,each-8,who.Name,()=>{person=who.Id;Draw();},person==who.Id);
                    if(person==who.Id)focus=b;
                    x+=each;
                }
                var actor=roster.First(p=>p.Id==person);
                float top=258,h=height-top-62,w=width*.34f;
                var picture=Block(root,"Companion",new JournalBox(left,top,w,h),InkSoft);
                picture.gameObject.AddComponent<RectMask2D>();
                var rows=story.ChaptersFor(Model,actor.Id);
                var backdrop=JournalWidgets.Box(picture,"Backdrop",new JournalBox(0,0,w,h));
                int pictureStamp=page.shelfGeneration;
                string displayed=null;
                var plaque=Block(picture,"NameSeal",new JournalBox(0,h-102,w,102),new Color(.11f,.075f,.05f,.84f));
                Block(plaque,"Red",new JournalBox(22,21,174,60),Cinnabar);
                page.Text(plaque,"Name",new JournalBox(22,21,174,60),actor.Name,32,InkPaper,true,TextAnchor.MiddleCenter);
                var source=page.Text(plaque,"CompanionChapter",new JournalBox(216,0,w-238,102),"",29,InkPaper,true,TextAnchor.MiddleLeft);
                void See(BeaconEvent chapter)
                {
                    if(!Active(pictureStamp) || backdrop==null || displayed==chapter.Id)return;
                    displayed=chapter.Id;
                    JournalTypography.Set(source,chapter.Title);
                    // 异步回调只写入自己所属的底景，人物本身无需重新入场。
                    Clear(backdrop);
                    page.DrawShelfImage(backdrop,chapter,w,h,false);
                }
                if(rows.Count!=0)See(rows[0].Chapter);
                if(RomanceFolder.TryGetValue(person,out var folder))
                {
                    int stamp=page.shelfGeneration;
                    Art.Request(NativePortraitLoader.Prefix+folder+"/normal.png",texture=>
                    {
                        if(texture==null || picture==null || !Active(stamp))return;
                        var image=JournalWidgets.Box(picture,"Portrait",new JournalBox(0,0,w,h)).gameObject.AddComponent<StandingPortrait>();
                        image.transform.SetSiblingIndex(1);
                        image.Pose(texture,PortraitBounds.TryGetValue(folder,out var rect)?rect:new Rect(0,0,1,1),w,h,false,true,false);
                    });
                }
                float gap=w+62;
                var body=page.widgets.Scroll(root,"ChronicleChapters",new JournalBox(left+gap,top,width-gap,h),h);
                float line=0;
                if(actor.Pending)page.widgets.Paragraph(body,ref line,"Common","共通见闻",32,true);
                foreach(var row in rows)
                {
                    var chapter=row.Chapter;
                    var chapterButton=Link(body,"PersonChapter_"+chapter.Id,ref line,chapter.Title,
                        ()=>Finish(story.OpenCharacterChapter(Model,actor.Id,chapter.Id),"PersonChapter_"+chapter.Id));
                    var head=(RectTransform)chapterButton.transform;
                    var caption=(Text)Caption(chapterButton);
                    float full=head.rect.width;
                    float dateWidth=full*.53f;
                    float startY=-head.anchoredPosition.y;
                    // 日期与篇名属于同一可点行，卷动时不让日期落在上一屏。
                    string when=BeaconDetailText.Calendar(chapter.TimeLabel);
                    var date=page.Text(head,"When",new JournalBox(full-dateWidth-64,0,dateWidth,72),
                        when,24,InkSoft,false,TextAnchor.MiddleRight);
                    caption.fontSize=32;caption.alignment=TextAnchor.MiddleLeft;
                    float labelWidth=full-dateWidth-82;
                    float headingHeight=Math.Max(78,Math.Max(JournalTypography.PreferredHeight(caption,labelWidth),
                        JournalTypography.PreferredHeight(date,dateWidth))+16);
                    Place(head,new JournalBox(0,startY,full,headingHeight));
                    Place(head.Find("Ink"),new JournalBox(0,0,full,headingHeight));
                    Place(caption.transform,new JournalBox(22,0,labelWidth,headingHeight));
                    Place(date.transform,new JournalBox(full-dateWidth-64,0,dateWidth,headingHeight));
                    line=startY+headingHeight+12;
                    var arrow=page.Text(head,"Turn",new JournalBox(full-64,0,46,headingHeight),"→",26,InkSoft,false,TextAnchor.MiddleCenter);
                    chapterButton.GetComponent<JournalButtonFx>().SetAside(date,arrow);
                    chapterButton.gameObject.AddComponent<ChroniclePreview>().Show=()=>See(chapter);
                    foreach(var branch in row.Branches)
                    {
                        float before=line;
                        var link=Link(body,"PersonBranch_"+branch.Id+"_"+chapter.Id,ref line,branch.Title,
                            ()=>Finish(story.OpenCharacterChapter(Model,actor.Id,chapter.Id,branch.Id),"PersonBranch_"+branch.Id+"_"+chapter.Id),inset:62);
                        link.gameObject.AddComponent<ChroniclePreview>().Show=()=>See(chapter);
                        Row(link);
                        // 连线与按钮共用裁切和显隐，卷边不单留一枚红点。
                        float middle=(line-before-12)/2;
                        Block(link.transform,"BranchLine",new JournalBox(-36,-12,2,middle+12),Faint);
                        Block(link.transform,"BranchJoint",new JournalBox(-43,middle,12,12),Cinnabar).localRotation=Quaternion.Euler(0,0,45);
                        Block(link.transform,"BranchArm",new JournalBox(-35,middle,31,2),Faint);
                        if(branch!=row.Branches.Last())Block(link.transform,"BranchStem",new JournalBox(-36,middle,2,middle),Faint);
                    }
                    line+=28;
                }
                FitLinks(body,h,line);
                page.inputSystem.SetSelectedGameObject(focus.gameObject);
            }

            private int propYear;
            private void MarkYear()
            {
                // 所选段仍在卷内，就标那一年。翻远后用正中一张的年份，不改选段和剧情起点。
                bool here=index>=startWindow && index<startWindow+Visible;
                int shown=here?index:Mathf.Clamp(startWindow+Visible/2,0,periods.Length-1);

                string key="ChronicleYear"+periods[shown].Year;
                foreach(var tab in yearTabs)tab.GetComponent<JournalButtonFx>().SetCurrent(tab.name==key);
                int next=periods[shown].Year;
                if(propYear==next)return;
                propYear=next;
                var grip=marker.GetComponentInParent<ReadingRail>();
                grip.SetProp(null);
                // 仅借用本机原版道具。换年、关卷或载入失败时仍是普通滑块。
                string item=next switch {1=>"wood_sword",2=>"boat",3=>"umbrella",4=>"letter",_=>null};
                if(item==null)return;
                int stamp=page.shelfGeneration;
                Art.Request("pic_"+item+"_001",texture=>
                {
                    if(grip!=null && propYear==next && Active(stamp))grip.SetProp(texture);
                });
            }
        }
    }
}
