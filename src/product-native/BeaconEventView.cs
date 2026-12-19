using System;
using System.Linq;
using Xunji.Product;
using MortalStoryMap.NativeJournal;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using System.Collections.Generic;
namespace Xunji.ProductNative
{
    internal sealed class DetailRouteIdentity:MonoBehaviour
    {
        internal string DetailId,RouteId;
    }

    internal sealed class JournalIndexRow:MonoBehaviour,ISelectHandler
    {
        internal string Key;
        public void OnSelect(BaseEventData data)
        {
            // 鼠标尚未松开时移动目标会吞掉点击；键盘移焦才需立即卷入视口。
            if(data is PointerEventData)return;
            var item=(RectTransform)transform;
            var scroll=GetComponentInParent<ScrollRect>();
            if(scroll==null || scroll.content==null || !item.IsChildOf(scroll.content))return;
            var pos=scroll.content.anchoredPosition;
            // 流程图按钮位于节点层，间接来路还隔着节点框，须换算到整卷坐标。
            float top=-scroll.content.InverseTransformPoint(item.TransformPoint(new Vector3(0,item.rect.yMax))).y;
            float target=BeaconPageGeometry.RevealIndexEntry(pos.y,top,item.rect.height,
                scroll.viewport.rect.height,scroll.content.rect.height);
            if(Mathf.Abs(target-pos.y)<.01f)return;
            scroll.StopMovement();
            scroll.content.anchoredPosition=new Vector2(pos.x,target);
        }
    }

    // 只接收册页内的指针事件。轮量继续由父级 ScrollRect 处理，不另占一个手柄焦点。
    internal sealed class ReadingRail:MonoBehaviour,IPointerDownHandler,IPointerUpHandler,
        IBeginDragHandler,IDragHandler,IEndDragHandler,IPointerEnterHandler,IPointerExitHandler
    {
        private ScrollRect scroll;
        private RectTransform handle,track;
        private Image thumb;
        private RawImage prop;
        private bool dragging,over;
        private float grab;
        private static Image Band(Transform parent,string name,float x,float width,float y,float height,Color color)
        {
            var image=JournalWidgets.Box(parent,name,new JournalBox(x,y,width,height)).gameObject.AddComponent<Image>();
            image.raycastTarget=false;image.color=color;
            return image;
        }

        internal static RectTransform Attach(ScrollRect scroll,float height)
        {
            float length=Mathf.Clamp(height*height/scroll.content.rect.height,Mathf.Min(46,height*.6f),height);
            // 视觉宽度与拖动面分开。保留正文外的整列命中范围。
            var track=Band(scroll.transform,"ReadingTrack",scroll.content.rect.width,24,0,height,Color.clear);
            track.raycastTarget=true;
            return MakeGrip(scroll,track,track.rectTransform,length).handle;
        }

        // 年卷的标记覆盖五张卡所占的范围。点击区域含轨道上下留白。
        internal static RectTransform Across(ScrollRect scroll,float x,float width,
            int count,int visible,Graphic range,Func<int,string> caption)
        {
            float length=width*visible/count;
            var hit=Band(scroll.transform,"YearTrack",x,width,-78,66,Color.clear);
            hit.raycastTarget=count>visible;
            var axis=JournalWidgets.Box(hit.transform,"Axis",new JournalBox(0,45,24,width));
            axis.localRotation=Quaternion.Euler(0,0,90);
            var rail=MakeGrip(scroll,hit,axis,length);
            rail.windows=count-visible;
            rail.range=range;rail.caption=caption;
            range.gameObject.SetActive(false);
            return rail.handle;
        }
        private int windows;
        private Graphic range;
        private Func<int,string> caption;
        private static ReadingRail MakeGrip(ScrollRect scroll,Image hit,RectTransform axis,float length)
        {
            var rail=hit.gameObject.AddComponent<ReadingRail>();
            rail.scroll=scroll;
            rail.track=axis;
            Band(axis,"Track",8,8,0,axis.rect.height,new Color(.32f,.24f,.16f,.18f));
            rail.handle=JournalWidgets.Box(rail.track,"ReadingMark",new JournalBox(0,0,24,length));
            rail.thumb=Band(rail.handle,"Thumb",6,12,0,length,Color.clear);
            if(scroll.horizontal)
            {
                var box=JournalWidgets.Box(rail.handle,"Prop",new JournalBox(0,0,48,48));
                box.anchorMin=box.anchorMax=box.pivot=new Vector2(.5f,.5f);
                box.anchoredPosition=Vector2.zero;
                box.localRotation=Quaternion.Euler(0,0,-90);
                rail.prop=box.gameObject.AddComponent<RawImage>();
                rail.prop.raycastTarget=false;
            }
            rail.Tint();
            return rail;
        }

        internal void SetProp(Texture2D texture)
        {
            if(prop==null)return;
            prop.texture=texture;
            if(texture!=null)prop.rectTransform.sizeDelta=new Vector2(texture.width,texture.height)*(48f/Math.Max(texture.width,texture.height));
            Tint();
        }
        private void Tint()
        {
            if(thumb!=null)thumb.color=dragging?new Color(.22f,.15f,.09f,1):over?
                new Color(.30f,.22f,.14f,1):new Color(.42f,.33f,.24f,1);
            if(prop!=null)prop.enabled=(dragging || over) && prop.texture!=null;
        }

        private bool Position(PointerEventData e,out float y)
        {
            y=0;
            if(e.button!=PointerEventData.InputButton.Left || scroll==null || !scroll.isActiveAndEnabled ||
               !RectTransformUtility.ScreenPointToLocalPointInRectangle(track,e.position,e.pressEventCamera,out var point))return false;
            y=-point.y;
            return true;
        }
        private void Move(float y)
        {
            float travel=track.rect.height-handle.rect.height;
            if(travel<=0)return;
            scroll.StopMovement();
            float fraction=Mathf.Clamp01((y-grab)/travel);
            if(windows>0)
            {
                int first=Mathf.RoundToInt(fraction*windows);
                scroll.horizontalNormalizedPosition=(float)first/windows;
                JournalTypography.Set(range,caption(first));
                range.gameObject.SetActive(true);
            }
            else scroll.verticalNormalizedPosition=1-fraction;
        }
        public void OnPointerDown(PointerEventData e)
        {
            if(!Position(e,out var y))return;
            grab=y+handle.anchoredPosition.y;
            if(grab<0 || grab>handle.rect.height)grab=handle.rect.height*.5f;
            dragging=true;Tint();Move(y);
        }
        public void OnBeginDrag(PointerEventData e){}
        public void OnDrag(PointerEventData e){if(dragging && Position(e,out var y))Move(y);}
        public void OnPointerUp(PointerEventData e)
        {
            if(!dragging || e.button!=PointerEventData.InputButton.Left)return;
            dragging=false;Tint();
            if(range!=null)range.gameObject.SetActive(false);
            // 原版输入模块按下空白轨道时可能会取消选择。松手时补回卷内焦点，不打开条目。
            if(EventSystem.current!=null && EventSystem.current.currentSelectedGameObject==null)
                JournalButton.FocusVisible(scroll,false);
        }
        public void OnEndDrag(PointerEventData e)=>OnPointerUp(e);
        public void OnPointerEnter(PointerEventData e){over=true;Tint();}
        public void OnPointerExit(PointerEventData e){over=false;Tint();}
        private void OnDisable()
        {
            dragging=over=false;Tint();
            if(range!=null)range.gameObject.SetActive(false);
        }
    }

    public sealed partial class NativeBeaconPage
    {
        // 内容坐标不变，滚到边缘的短行整行收起。长文可逐行滚动，滑块随滚轮、拖动和方向移焦同步。
        [DefaultExecutionOrder(1000)]
        internal sealed class BookScroll:MonoBehaviour
        {
            private RectTransform content,marker;
            private float window,range,lastOffset=-1;
            private readonly List<(RectTransform row,float top,float height)> rows=new List<(RectTransform,float,float)>();
            private readonly Dictionary<RectTransform,CanvasGroup> edges=new Dictionary<RectTransform,CanvasGroup>();

            internal void Bind(RectTransform body,float height)
            {
                // 初始化时整页未激活，按 JournalWidgets.Scroll 创建的 Content / Viewport / Scroll 取组件。
                var scroll=body.parent.parent.GetComponent<ScrollRect>();
                if(scroll==null || scroll.content!=body || scroll.viewport!=body.parent || body.rect.height<=height)return;
                content=body;window=height;range=body.rect.height-height;
                marker=ReadingRail.Attach(scroll,height);
                if(scroll.name=="Chart")
                {
                    // 只收起触及上下边缘的短文字，画布、连线和大段说明保留滚动。
                    foreach(var entry in body.GetComponentsInChildren<Button>(true))
                    {
                        if(entry.GetComponent<JournalIndexRow>()==null)entry.gameObject.AddComponent<JournalIndexRow>();
                        var hit=entry.gameObject.AddComponent<ChartPointerTarget>();
                        hit.Caption=entry.transform.Find("Caption") as RectTransform;
                        hit.Viewport=scroll.viewport;
                    }
                    foreach(var label in body.GetComponentsInChildren<Text>(true))
                    {
                        var row=label.rectTransform;
                        float h=row.rect.height;
                        if(h>height*.35f || row.GetComponent<CanvasGroup>()!=null)continue;
                        float top=-body.InverseTransformPoint(row.TransformPoint(new Vector3(0,row.rect.yMax))).y;
                        rows.Add((row,top,h));
                    }
                }
                else for(int i=0;i<body.childCount;i++)
                {
                    var row=(RectTransform)body.GetChild(i);
                    var button=row.GetComponent<Button>();
                    if(button!=null && row.GetComponent<JournalIndexRow>()==null)
                        row.gameObject.AddComponent<JournalIndexRow>();
                    if(row.rect.height>Math.Min(144,height*.35f) ||
                        (button==null && row.GetComponent<Text>()==null && row.GetComponent<InputField>()==null && row.GetComponent<TMPro.TMP_Text>()==null) ||
                        row.GetComponent<CanvasGroup>()!=null)continue;
                    rows.Add((row,-row.anchoredPosition.y,row.rect.height));
                }
                LateUpdate();
            }
            // 见闻定位与页面重建可在同帧发生。ScrollRect.Rebuild 会更新上次位置，未必触发 onValueChanged。
            private void LateUpdate()
            {
                if(content==null || marker==null)return;
                float offset=Mathf.Clamp(content.anchoredPosition.y,0,range);
                if(offset==lastOffset)return;
                lastOffset=offset;
                marker.anchoredPosition=new Vector2(0,-(window-marker.rect.height)*offset/range);
                foreach(var entry in rows)
                {
                    var row=entry.row;
                    float top=entry.top-offset,bottom=top+entry.height;
                    bool cut=(top<-.5f && bottom>0) || (top<window && bottom>window+.5f);
                    if(!edges.TryGetValue(row,out var group))
                    {
                        if(!cut)continue;
                        group=row.gameObject.AddComponent<CanvasGroup>();
                        edges.Add(row,group);
                    }
                    // 切边时不可误点。保留键盘与手柄移焦，JournalIndexRow 将该行完整卷入。
                    if(group.blocksRaycasts==cut){group.alpha=cut?0:1;group.blocksRaycasts=!cut;}
                }
            }
        }

        private void DrawIndex(bool keepScroll=false,bool revealSelected=false)
        {
            if(disposed || SyncChart())return;
            PositionCategories();
            if(SinglePage){++indexGeneration;Clear(index);return;}
            var previous=keepScroll?index.GetComponentInChildren<ScrollRect>():null;
            float offset=previous!=null?previous.content.anchoredPosition.y:0;
            var focused=inputSystem.currentSelectedGameObject;
            var focusKey=previous!=null && focused!=null && focused.transform.IsChildOf(previous.content)
                ?focused.GetComponent<JournalIndexRow>()?.Key:null;
            var token=++indexGeneration;Clear(index);
            var content=widgets.Scroll(index,"Events",new JournalBox(0,0,index.rect.width,index.rect.height),index.rect.height);float y=0;
            if(characterPicker)DrawCharacters(content,ref y,token);
            else if(model.ShowRouteIndex && !yearPicker)DrawRouteIndex(content,ref y,token,revealSelected,ref offset);
            else if(yearPicker)
            {
                JournalTypography.Set(count,"选择年份");
                AddYear(0);foreach(var year in model.Years)AddYear(year);
                void AddYear(int year)
                {
                    TextAction(content,"YearOption",ref y,year==0?"全部年份":"第"+year+"年",()=>
                        Guard(()=>{if(token==indexGeneration)ApplyFilter(model.Query,year,model.CriticalOnly);}));
                }
            }
            else
            {
                var visible=model.Visible;var pending=model.Character?.Pending==true;
                JournalTypography.Set(count,PersonIndex?model.Character.Name+(model.ReadingMode?" · 见闻":" · 因缘"):model.ReadingMode?visible.Length+"个相关事件":pending?"此线尚待收录":visible.Length+(model.RomanceMode?"段相关故事":"个大事件"));
                if(visible.Length==0)widgets.Paragraph(content,ref y,"Empty",pending?"尚未收录":"未寻得相应篇章",24);
                foreach(var entry in visible)
                {
                    var selected=entry;
                    if(revealSelected && selected==model.Selected)offset=y;
                    var registry=Xunji.Product.MenuEntryRegistry.Current;
                    bool hasRoute=model.RoutesAvailable && registry.RoutesFor(entry.Id).Any(id=>model.Routes.Find(id,model.Catalog.Build)!=null);
                    var unavailable=!hasRoute && !model.ReadingMode && (entry.Id==model.SelectedId?model.SelectedEntryUnavailableReason:registry.UnavailableReason(entry.Id))!=null;
                    IndexEntry(content,"Event",entry.Id,ref y,entry.Title,BeaconDetailText.Calendar(entry.TimeLabel),unavailable?"只可查阅":"",
                        model.Selected==entry,()=>Guard(()=>
                    {if(token==indexGeneration && !returnReview && model.Select(selected.Id)){yearPicker=false;DrawIndex(keepScroll:true);DrawDetails(focusDetailId:model.SingleSearchDetailId);}}));
                    foreach(var hit in model.SearchDetails(entry))
                    {
                        var row=TextAction(content,"SearchDetail",ref y,hit.Title,()=>Guard(()=>
                        {
                            if(token!=indexGeneration || returnReview || !model.SelectSearchDetail(entry.Id,hit.Id))return;
                            DrawIndex(keepScroll:true);
                            DrawDetails(focusDetailId:hit.Id);
                        }),inset:22);
                        row.gameObject.AddComponent<JournalIndexRow>().Key="detail:"+hit.Id;
                        row.interactable=model.Draft==null && !model.ConditionsOpen && !returnReview;
                    }
                    RowSeparator(content,"Event",y);y+=10;
                }
            }
            Fit(content,index.rect.height,y);
            if(keepScroll || revealSelected)content.anchoredPosition=new Vector2(0,Mathf.Clamp(offset,0,content.rect.height-index.rect.height));
            if(InkOverviewEnabled && content.rect.height>index.rect.height)content.gameObject.AddComponent<BookScroll>().Bind(content,index.rect.height);
            if(focusKey!=null)
            {
                var restored=content.GetComponentsInChildren<JournalIndexRow>().FirstOrDefault(row=>row.Key==focusKey);
                if(restored!=null && restored.GetComponent<Button>().IsInteractable())inputSystem.SetSelectedGameObject(restored.gameObject);
            }
        }
        private void IndexEntry(RectTransform content,string name,string key,ref float y,string title,string date,string hint,bool current,Action click)
        {
            float width=content.rect.width;
            var button=widgets.Button(content,name,new JournalBox(0,y,width,64),title,click);
            var rect=(RectTransform)button.transform;
            var caption=Caption(button);
            var secondary=(Text)widgets.Label(rect,"When",new JournalBox(0,0,width,28),date,24);
            float textWidth=width-2*BeaconPageGeometry.IndexTextInset;
            float Measure(string value)=>secondary.cachedTextGeneratorForLayout.GetPreferredWidth(value,
                secondary.GetGenerationSettings(Vector2.zero))/secondary.pixelsPerUnit;
            JournalTypography.Set(secondary,BeaconPageGeometry.IndexDate(date,hint,textWidth,Measure));
            secondary.color=Color.Lerp(palette.Text,palette.Muted,.72f);
            var row=BeaconPageGeometry.IndexEntry(width,JournalTypography.PreferredHeight(caption,textWidth),
                JournalTypography.PreferredHeight(secondary,textWidth));
            Place(caption.transform,row.Title);Place(secondary.transform,row.When);
            rect.sizeDelta=new Vector2(width,row.Height);
            ((RectTransform)rect.Find("Ink")).sizeDelta=new Vector2(width,row.InkHeight);
            button.gameObject.AddComponent<JournalIndexRow>().Key=key;
            button.interactable=model.Draft==null && !returnReview;
            var fx=button.GetComponent<JournalButtonFx>();
            fx.SetCurrent(current);
            y+=row.Height+4;
        }
        private readonly Stack<(float IndexY,float DetailsY,int Row,string Name,string Label,string DetailId,string RouteId)> pagePositions=
            new Stack<(float,float,int,string,string,string,string)>();

        private Button PageLink(RectTransform content,string name,ref float y,string label,int token,Func<bool> open,
            string focusDetailId=null,float trailingSpace=0)
        {
            Button button=null;
            button=TextAction(content,name,ref y,label,()=>Guard(()=>
            {
                if(token!=detailGeneration || returnReview)return;
                FollowLink(button,label,open,focusDetailId);
            }),trailingSpace);
            if(InkOverviewEnabled && name!="EventRoute")
            {
                var rect=(RectTransform)button.transform;
                Block(rect,"PageLinkMark",new JournalBox(0,12,5,rect.rect.height-24),Cinnabar);
            }
            return button;
        }
        private void FollowLink(Button button,string label,Func<bool> open,string focusDetailId)
        {
            bool firstPage=!model.CanReturnToPage;
            var indexY=index.GetComponentInChildren<ScrollRect>()?.content.anchoredPosition.y??0;
            var detailsY=details.GetComponentInChildren<ScrollRect>().content.anchoredPosition.y;
            if(!open())return;
            if(firstPage)pagePositions.Clear();
            var identity=button.GetComponent<DetailRouteIdentity>();
            pagePositions.Push((indexY,detailsY,button.transform.GetSiblingIndex(),button.name,label,identity?.DetailId,identity?.RouteId));
            RefreshBrowser(focusDetailId,revealSelected:true);
            FocusBrowser();
        }
        private void RestorePagePosition()
        {
            if(pagePositions.Count==0){RefreshBrowser(revealSelected:true);return;}
            var source=pagePositions.Pop();
            RefreshBrowser();
            var focus=details.GetComponentsInChildren<Button>().Where(b=>b.name==source.Name && ((Text)Caption(b)).text==source.Label)
                .Where(b=>source.DetailId==null || b.GetComponent<DetailRouteIdentity>() is DetailRouteIdentity id && id.DetailId==source.DetailId && id.RouteId==source.RouteId)
                .OrderBy(b=>Math.Abs(b.transform.GetSiblingIndex()-source.Row)).FirstOrDefault();
            if(focus!=null)inputSystem.SetSelectedGameObject(focus.gameObject);
            else if(OnChapter)FocusChapter();
            if(!SinglePage)RestoreOffset(index,source.IndexY);
            RestoreOffset(details,source.DetailsY);

            void RestoreOffset(RectTransform panel,float offset)
            {
                var scroll=panel.GetComponentInChildren<ScrollRect>();
                scroll.StopMovement();
                scroll.content.anchoredPosition=new Vector2(0,Mathf.Clamp(offset,0,Mathf.Max(0,scroll.content.rect.height-panel.rect.height)));
            }
        }
        private Button TextAction(RectTransform parent,string name,ref float y,string text,Action click,float trailingSpace=0,float inset=0)
        {
            float width=parent.rect.width-inset;
            var button=widgets.Button(parent,name,new JournalBox(inset,y,width,64),text,click);
            var label=Caption(button);float textWidth=width-30-trailingSpace;
            var height=Math.Max(60,JournalTypography.PreferredHeight(label,textWidth)+22);
            ((RectTransform)button.transform).sizeDelta=new Vector2(width,height);
            ((RectTransform)button.transform.Find("Ink")).sizeDelta=new Vector2(width,height);
            label.rectTransform.sizeDelta=new Vector2(textWidth,height-8);RowSeparator(parent,name,y+height+3);y+=height+12;return button;
        }
        private static void Fit(RectTransform content,float viewport,float height)
        {content.sizeDelta=new Vector2(content.sizeDelta.x,Math.Max(viewport,height));}
        private void DrawDetails(bool keepScroll=false,string focusDetailId=null)
        {
            if(disposed)return;if(SyncChart()){RefreshToolbar();return;}
            if(OnPersonLeaf){DrawPersonLeaf();return;}
            if(OnChapter)
            {
                if(focusDetailId!=null)chapterTab=ChapterTab.Parts;
                DrawChapterLeaf(keepScroll);
                return;
            }
            var previous=details.GetComponentInChildren<ScrollRect>();
            float offset=keepScroll && previous!=null?previous.content.anchoredPosition.y:0;
            var drafting=model.Draft?.Mode==Xunji.Product.EntryMode.NewRole;
            string group=keepScroll && drafting && inputSystem.currentSelectedGameObject?.name=="Group"
                ?inputSystem.currentSelectedGameObject.GetComponent<JournalIndexRow>()?.Key:null;
            var plate=InkOverviewEnabled && !returnReview && (CoverBond || model.Draft?.Mode==Xunji.Product.EntryMode.CurrentWorld && executionState!=null)
                ?DeparturePlate.Prepare(details,model,Landscapes,Landscape):null;
            ++detailGeneration;
            if(plate==null)Clear(details);
            else
            {
                // 展开、采用和切回时复用右幅，避免立绘反复加载或从头入场。
                for(int i=details.childCount-1;i>=0;i--)
                {
                    var child=details.GetChild(i).gameObject;
                    if(child==plate.gameObject || !child.activeSelf)continue;
                    child.SetActive(false);UnityEngine.Object.Destroy(child);
                }
            }
            pageNotice=inlineRoleIssue=null;branchDetailTop=-1;branchRouteTop=-1;
            var content=widgets.Scroll(details,"Body",new JournalBox(0,0,plate?.TextWidth??details.rect.width,details.rect.height),details.rect.height);float y=0;
            if(returnReview)DrawExecutionReview(content,ref y,detailGeneration);
            else if(model.Draft!=null)DrawDraft(content,ref y);
            else if(model.ConditionsOpen)DrawConditions(content,ref y);
            else if(CoverBond)
            {
                var branch=model.SelectedBranchContext;
                DeparturePanel.Review(widgets,content,ref y,DeparturePanel.Target(model),branch.EntryTitle,branch.LandingNote,true);
                widgets.Paragraph(content,ref y,"BranchChapter",model.Selected.Title,26);
                widgets.Paragraph(content,ref y,"BranchDate",BeaconDetailText.Calendar(model.Selected.TimeLabel),24);
                PageNotice("");
            }
            else if(model.RouteMode)DrawRoute(content,ref y);
            else DrawEvent(content,ref y,focusDetailId);
            if(!keepScroll && model.Draft==null && !model.ConditionsOpen && branchDetailTop>=0)
                offset=focusDetailId!=null?Math.Max(0,branchDetailTop-12):Math.Max(0,branchDetailTop+80-details.rect.height);
            if(!keepScroll && focusDetailId==null && branchRouteTop>=0)offset=Math.Max(0,branchRouteTop-120);
            RefreshToolbar();
            FitReadingSheet(content,y);
            Fit(content,details.rect.height,y);content.anchoredPosition=new Vector2(0,Math.Max(0,Math.Min(offset,content.rect.height-details.rect.height)));
            if(InkOverviewEnabled && content.rect.height>details.rect.height)content.gameObject.AddComponent<BookScroll>().Bind(content,details.rect.height);
            if(drafting && !PopupOpen)
            {
                // 确认页先落在“返回修改”，避免连续确认直接建档。折叠属性后回到原组。
                Button focus=null;
                foreach(var action in content.GetComponentsInChildren<Button>())
                {
                    var row=action.GetComponent<JournalIndexRow>()??action.gameObject.AddComponent<JournalIndexRow>();
                    if(action.name=="Revise" || action.name=="Difficulty" ||
                        action.name=="Group" && group!=null && row.Key==group)focus=action;
                }
                if(focus!=null)inputSystem.SetSelectedGameObject(focus.gameObject);
            }
            if(model.Draft?.Mode==Xunji.Product.EntryMode.CurrentWorld && executionState!=null && !returnReview && !PopupOpen)
            {
                // 旧列表和前情按钮已被重绘。移交焦点时不触发提交，也不能让搜索框继续收字。
                if(search!=null && search.isFocused)search.DeactivateInputField();
                Button next=null;
                foreach(var key in new[]{"AdjustRomance","PreserveRomance","ConfirmExecution","TogglePremise"})
                {
                    var action=content.Find(key)?.GetComponent<Button>();
                    if(action==null || !action.isActiveAndEnabled || !action.IsInteractable())continue;
                    if(action.GetComponent<JournalIndexRow>()==null)action.gameObject.AddComponent<JournalIndexRow>().Key=key;
                    if(next==null || key=="ConfirmExecution" && model.BranchPremise!=null)next=action;
                }
                if(next==null)next=back;
                if(next!=null && next.isActiveAndEnabled)inputSystem.SetSelectedGameObject(next.gameObject);
            }
        }
        private void DrawEvent(RectTransform content,ref float y,string focusDetailId)
        {
            if(DrawPendingCharacter(content,ref y))return;
            DrawBranchChoices(content,ref y);
            var entry=model.Selected;
            if(entry==null)
            {
                widgets.Paragraph(content,ref y,"NoSelection","未寻得相应篇章",36,true);
                TextAction(content,"ClearFilter",ref y,"清除搜索与筛选",()=>Guard(()=>{search.SetTextWithoutNotify("");ApplyFilter("",0,false);}));
                PageNotice("");return;
            }
            if(InkOverviewEnabled && Landscapes.TryGetValue(entry.Id,out var scene))
            {
                float width=content.rect.width, artWidth=width*.34f, height=146;
                var banner=JournalWidgets.Box(content,"StoryLandscape",new JournalBox(width-artWidth,y,artWidth,height));
                Landscape(banner.gameObject.AddComponent<NativePortraitLoader>(),banner,scene,artWidth,height);
                Text(content,"Title",new JournalBox(0,y,width-artWidth-24,78),entry.Title,43,Ink,true,TextAnchor.MiddleLeft);
                Text(content,"Time",new JournalBox(0,y+80,width-artWidth-24,68),BeaconDetailText.Calendar(entry.TimeLabel)+" · "+entry.Place,26,InkSoft,false);
                y+=height+20;
            }
            else
            {
                widgets.Paragraph(content,ref y,"Title",entry.Title,36,true);
                widgets.Paragraph(content,ref y,"Time",BeaconDetailText.Calendar(entry.TimeLabel)+" · "+entry.Place,24);
            }
            if(entry.Importance!="normal")widgets.Paragraph(content,ref y,"Importance",entry.Importance=="ending"?"关乎结局":"紧要关头",24,true);
            widgets.Paragraph(content,ref y,"Summary",entry.Summary,26);
            if(model.ReadingMode)
            {
                widgets.Paragraph(content,ref y,"ReadingTitle",model.Character.Name+"见闻",28,true);
                var generation=detailGeneration;
                foreach(var item in model.ReadingsFor(model.CharacterId))
                {
                    if(item.EventId!=entry.Id)continue;
                    var caption=item.Title.Length>0?item.Title:entry.Details.First(d=>d.Id==item.DetailId).Title;
                    PageLink(content,"Reading_"+item.Id,ref y,caption,generation,()=>model.LocateReading(item.Id),item.DetailId);
                    if(model.ShowSpoilers)
                    {
                        if(item.Premise.Length>0)widgets.Paragraph(content,ref y,"ReadingPremise",item.Premise,24);
                        foreach(var line in item.Speech)widgets.Paragraph(content,ref y,"Speech",line,24);
                    }
                }
                return;
            }
            DrawRomanceLinks(content,ref y);
            var routes=model.SelectedEventRoutes;
            if(routes.Length<2 || model.SelectedBranchContext!=null)
                widgets.Paragraph(content,ref y,"Landing",model.SelectedBranchContext?.EntryTitle??entry.Landing,24);
            var token=detailGeneration;
            if(model.SelectedBranchContext==null)foreach(var route in routes)
            {
                if(!model.RomanceMode && branchRouteTop<0 && model.IsBranchRoute(route))branchRouteTop=y;
                var id=route.Id;
                var caption=route.Title;
                if(route.Via.Length>0 && System.Array.Exists(routes,other=>other.Id!=id && other.Title==route.Title))
                    caption+="（经「"+route.ViaTitle+"」）";
                var row=PageLink(content,"EventRoute",ref y,caption,token,()=>model.OpenEventRoute(id),trailingSpace:32);
                var rect=(RectTransform)row.transform;
                float x=rect.rect.width-30, mid=rect.rect.height*.5f;
                Block(rect,"ArrowTop",new JournalBox(x,mid-9,14,3),InkSoft).localRotation=Quaternion.Euler(0,0,-35);
                Block(rect,"ArrowBottom",new JournalBox(x,mid+7,14,3),InkSoft).localRotation=Quaternion.Euler(0,0,35);
            }
            var unavailable=model.SelectedEntryUnavailableReason;
            if(unavailable!=null && !model.HasEventRouteChoices)widgets.Paragraph(content,ref y,"Unavailable",unavailable,24,true);
            if(model.ShowSpoilers && entry.Impact.Length>0)widgets.Paragraph(content,ref y,"Impact",entry.Impact,24);
            DrawGroupedDetails(content,ref y,focusDetailId);
            PageNotice("");
        }
    }
}
