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
        // 只记人物与篇内位置。另选起点时重查目录，不沿用旧存档的执行委托。
        private sealed class PersonLeaf
        {
            internal string Person,Chapter,Branch,Detail;
            internal bool Reading,AtStart,Preview,FromChapter;
        }
        private PersonLeaf personLeaf;
        private bool OnPersonLeaf=>personLeaf!=null && !personLeaf.AtStart && !model.ConditionsOpen &&
            model.Draft==null && !returnReview && !model.ChartOpen;

        private void PreparePersonLeaf(StoryJournal book,string person,bool fromChapter=false)
        {
            personLeaf=null;
            // 有独立前情的节点仍直达核对页。从篇章翻阅见闻时只给本人的原文。
            if(!InkOverviewEnabled || book==null || model.SelectedBranchContext!=null)return;
            var first=book.PersonScenes(model,person,model.SelectedId,model.SelectedBranch?.Id).FirstOrDefault();
            if(first==null)return;
            personLeaf=new PersonLeaf{Person=person,Chapter=model.SelectedId,Branch=model.SelectedBranch?.Id,Detail=first.Item.Detail.Id};
            if(chapterKey==null)model.ForgetPageHistory();
        }

        private bool RestorePersonLeaf()
        {
            var leaf=personLeaf;
            var book=JournalSource?.Invoke();
            if(leaf==null || book==null || !book.OpenCharacterChapter(model,leaf.Person,leaf.Chapter,leaf.Branch))return false;
            model.ForgetPageHistory();
            leaf.AtStart=leaf.Preview=leaf.Reading=false;
            RefreshBrowser();
            FocusPersonLeaf();
            return true;
        }

        private bool BackPersonLeaf()
        {
            if(personLeaf.AtStart)return RestorePersonLeaf();
            if(!personLeaf.Reading)
            {
                if(!personLeaf.FromChapter)return false;
                if(!model.Browse(false) || !model.Select(chapterKey))return false;
                model.ForgetPageHistory();
                string actor=personLeaf.Person;
                personLeaf=null;
                RefreshBrowser();
                var prior=details.GetComponentsInChildren<Button>().FirstOrDefault(b=>b.name=="RelatedCharacter" &&
                    ((Text)Caption(b)).text==model.Catalog.Romance.Characters.First(c=>c.Id==actor).Name);
                if(prior!=null)inputSystem.SetSelectedGameObject(prior.gameObject);
                else FocusChapter();
                return true;
            }
            personLeaf.Reading=false;
            DrawDetails();
            FocusPersonLeaf("PersonText");
            return true;
        }

        private void FocusPersonLeaf(string preferred="PersonLoad")
        {
            var actions=details.GetComponentsInChildren<Button>().Where(b=>b.IsInteractable()).ToArray();
            var target=actions.FirstOrDefault(b=>b.name==preferred)??actions.FirstOrDefault(b=>b.name=="PersonLoad")
                ??actions.FirstOrDefault(b=>b.name=="PersonStart")
                ??actions.FirstOrDefault(b=>b.name=="PersonText")??actions.FirstOrDefault(b=>b.name=="PersonNext")??actions.FirstOrDefault()??back;
            inputSystem.SetSelectedGameObject(target.gameObject);
        }

        private void LeafToolbar()
        {
            currentEntry.gameObject.SetActive(false);
            newEntry.gameObject.SetActive(false);
            spoilersButton.gameObject.SetActive(false);
            conditionsButton.gameObject.SetActive(false);
            overviewReturn?.gameObject.SetActive(false);
            notice.gameObject.SetActive(false);
            root.Find("Heading").gameObject.SetActive(false);
            root.Find("Close").gameObject.SetActive(false);
            root.Find("Location")?.gameObject.SetActive(false);
            back.gameObject.SetActive(true);
            JournalTypography.Set(Caption(back),personLeaf.Reading?"返回片段":personLeaf.FromChapter?(chapterKey=="kongtong-study"?"回到留学":"返回本篇"):returnBook==null?"返回人物":"返回人物志");
        }

        // 只选本段实际展示过、且资源地址可直接核对的神情。多人同场须同时匹配人物和脚本。
        private static readonly Dictionary<string,string> PagePoses=new Dictionary<string,string>(StringComparer.Ordinal)
        {
            {"ch1_2_3","Sister/nervous1"},
            {"ch1_2_4","Girl1_瑞杏/laugh1"},
            {"ch5_2_1","Sister/nervous1"},
            {"ch4_6_6","Sister/nervous2"},
            {"ch4_7_4_1","Girl4_龍湘/laugh1"},
            {"S0017_03","Girl4_龍湘/angry3"},
            {"S0014_01_03","Girl6_小蘭/gloomy2"},
            {"S0014_01_06","Girl6_小蘭/laugh1"},
            {"S2310_01","Girl5_小梅/laugh1"},
            {"section_01_free_03_01","Girl7_小竹/nervous1"},
            {"S2910_01","Girl7_小竹/angry1"},
            {"S2910_02","Girl7_小竹/nervous3"},
            {"S2901_01","Girl7_小竹/shy"},
            {"ch3_2_2_1","Girl5_小梅/nervous1"},
            {"S0207_01","Girl2_葉雲裳/angry1"},
            {"S0208_02_03","Girl2_葉雲裳/angry2"},
            {"S0208_03","Girl2_葉雲裳/nervous2"},
            {"S2504_01","Girl6_小蘭/gloomy2"},
            {"S2504_02_04","Girl6_小蘭/laugh1"},
            {"ch7_3_2_6","Girl8_小菊/nervous1"},
        };

        private void DrawPersonLeaf()
        {
            var leaf=personLeaf;
            var book=JournalSource?.Invoke();
            var rows=book?.PersonScenes(model,leaf.Person,leaf.Chapter,null);
            var here=rows?.FirstOrDefault(m=>m.Item.Detail.Id==leaf.Detail);
            if(here==null)
            {
                personLeaf=null;
                RefreshBrowser();
                return;
            }
            int gen=++detailGeneration;
            int index=rows.TakeWhile(m=>m!=here).Count();
            var item=here.Item;
            var detail=item.Detail;
            var chapter=item.Chapter;
            var actor=here.Character;
            bool hidden=here.Matches(JournalFilter.NotExperienced);
            float w=ArticleWidth,h=590;
            Clear(details);
            RefreshToolbar();
            LeafFrame(w,h,chapter.Title,((Text)Caption(back)).text,back);
            var body=JournalWidgets.Box(details,"PersonLeaf",new JournalBox(0,0,w,h));
            float art=w*.44f,top=116,pictureHeight=350,rx=art+44,rw=w-rx;
            var image=Block(body,"PersonArt",new JournalBox(0,top,art,pictureHeight),InkSoft);
            image.gameObject.AddComponent<RectMask2D>();
            var loader=image.gameObject.AddComponent<NativePortraitLoader>();
            var scene=StorySceneIndex.Find(detail.Script);
            if(scene==null)Landscapes.TryGetValue(chapter.Id,out scene);
            if(scene!=null)Landscape(loader,image,scene,art,pictureHeight);
            if(RomanceFolder.TryGetValue(actor.Id,out var folder))
            {
                string pose=PagePoses.TryGetValue(detail.Script,out var choice) && choice.StartsWith(folder+"/",StringComparison.Ordinal)?choice:folder;
                // 右上角留下经历签，左下避开名章。收近小师妹和梅竹，龙湘持剑时多留一侧。
                float width=actor.Id=="girl4"?.90f:.84f;
                float center=actor.Id=="girl4"?.47f:actor.Id=="girl6"?.51f:.55f;
                Portrait(image,pose,new JournalBox(art*(center-width*.5f),0,art*width,pictureHeight),true,thumbnail:loader);
            }
            if(hidden)Block(image,"Mist",new JournalBox(0,0,art,pictureHeight),new Color(.74f,.8f,.79f,.29f));
            var stamp=Block(image,"NameSeal",new JournalBox(12,pictureHeight-72,152,60),Cinnabar);
            Text(stamp,"Actor",new JournalBox(0,0,152,60),actor.Name,29,InkPaper,true,TextAnchor.MiddleCenter);
            string state=hidden?"未经历":here.Matches(JournalFilter.Experienced)?"已经历":"";
            if(state.Length>0)
            {
                var mark=Block(image,"History",new JournalBox(art-148,12,136,54),new Color(.12f,.1f,.08f,.83f));
                Text(mark,"Label",new JournalBox(0,0,136,54),state,25,InkPaper,false,TextAnchor.MiddleCenter);
            }
            Border(image,true);
            bool Valid()=>personLeaf==leaf && OnPersonLeaf && gen==detailGeneration && ShelfValid() && body!=null && body.gameObject.activeInHierarchy;
            Button ActionKey(string name,JournalBox box,string label,Action click)
            {
                var button=widgets.Button(body,name,box,label,()=>Guard(()=>{if(Valid())click();}));
                DeparturePanel.Align((RectTransform)button.transform);
                bool main=name=="PersonLoad" || name=="PersonStart" && (EmptyLibrary || model.AllowedEntryMode!=EntryMode.NewRole);
                JournalActionInk.Leaf(button,main,!main);
                return button;
            }
            void Turn(int n)
            {
                leaf.Detail=rows[n].Item.Detail.Id;
                leaf.Reading=false;
                DrawDetails();
                FocusPersonLeaf(n>index?"PersonNext":"PersonPrev");
            }
            if(rows.Count>1)
            {
                if(index>0)ActionKey("PersonPrev",new JournalBox(0,h-68,188,68),"← 上一段",()=>Turn(index-1));
                Text(body,"Position",new JournalBox(188,h-68,art-376,68),(index+1)+" / "+rows.Count,27,InkSoft,false,TextAnchor.MiddleCenter);
                if(index+1<rows.Count)ActionKey("PersonNext",new JournalBox(art-188,h-68,188,68),"下一段 →",()=>Turn(index+1));
            }
            var lines=here.Reading?.Speech.ToArray()??model.Catalog.Romance.ForEvent(chapter.Id,actor.Id).SelectMany(l=>l.Evidence)
                .Where(e=>e.Detail==detail).GroupBy(e=>e.TextKey).Select(g=>g.First().DisplayText).ToArray();
            if(leaf.Reading)
            {
                var text=widgets.Scroll(body,"PersonOriginal",new JournalBox(rx,top,rw,pictureHeight),pictureHeight);
                float line=0;
                widgets.Paragraph(text,ref line,"SceneTitle",here.Reading?.Title??detail.Title,33,true);
                if(!string.IsNullOrEmpty(here.Reading?.Premise))widgets.Paragraph(text,ref line,"Premise",here.Reading.Premise,26);
                if(here.Reading==null)foreach(var s in detail.OptionParagraphs)widgets.Paragraph(text,ref line,"Option",s,26);
                foreach(var s in lines)widgets.Paragraph(text,ref line,"Line",s,26);
                Fit(text,pictureHeight,line);
                if(line>pictureHeight)text.gameObject.AddComponent<BookScroll>().Bind(text,pictureHeight);
                return;
            }
            var paths=book.ScenePaths(here);
            bool title=here.Reading==null && model.AllowedEntryMode==EntryMode.NewRole && (EmptyLibrary || OpenTitleSlots!=null);
            bool single=title && paths.Count==1;
            float area=single || paths.Count==0 && here.Reading==null?pictureHeight-76:pictureHeight-Math.Min(2,paths.Count)*82;
            var info=widgets.Scroll(body,"PersonInfo",new JournalBox(rx,top,rw,area),area);
            float offset=0;
            // 篇首时日不能当作后来每一段的日期。阶段任务也不等同于实际发生日期。
            var when=JourneyLabels.Section(item);
            if(string.IsNullOrEmpty(when) || detail==chapter.Details[0])when=BeaconDetailText.Calendar(chapter.TimeLabel);
            if(detail.Id=="marriage-guests")when="三年五月上旬";
            widgets.Paragraph(info,ref offset,"When",when,26);
            info.Find("When").GetComponent<Graphic>().color=Cinnabar;
            widgets.Paragraph(info,ref offset,"SceneTitle",here.Reading?.Title??detail.DisplayTitle(here.Matches(JournalFilter.Experienced)),36,true);
            var note=BeaconDetailText.CurrentNote(detail,false,Lodging,Farewell,Visit,CampusForge,Journey);
            if(detail.Id=="marriage-talk")note="代掌门提起小师妹的亲事。话到嘴边，说不说？";
            if(detail.Id=="marriage-guests")note="各派陆续登门，都是为小师妹的亲事而来。";
            if(here.Reading!=null)note=actor.Name+"见闻  ·  "+item.BrowseTitle;
            if(!string.IsNullOrEmpty(note))widgets.Paragraph(info,ref offset,"Note",note,25);
            if(here.Reading==null && item.Location!=JournalLocation.None)
                widgets.Paragraph(info,ref offset,"LocalCondition","亲往"+item.DeparturePlace,26,true);
            if(single)
            {
                var start=paths[0].Title;
                if(start.StartsWith(chapter.Title+" · ",StringComparison.Ordinal))start=start.Substring(chapter.Title.Length+3);
                widgets.Paragraph(info,ref offset,"StartingPoint","起点  ·  "+start,26,true);
                info.Find("StartingPoint").GetComponent<Graphic>().color=Cinnabar;
            }
            // 最后一段没有下文，去掉段间空隙，免得只有几行字也出现滚轴。
            offset=Math.Max(0,offset-16);
            Fit(info,area,offset);
            if(offset>area)info.gameObject.AddComponent<BookScroll>().Bind(info,area);
            if(title && !EmptyLibrary)ActionKey("PersonLoad",new JournalBox(w-286,h-68,286,68),"读取存档  →",OpenTitleSlots);
            for(int i=0;i<paths.Count;i++)
            {
                var path=paths[i];
                var label=path.Caption(model,paths,true);
                if(single)
                {
                    ActionKey("PersonStart",new JournalBox(EmptyLibrary?w-286:w-520,h-68,EmptyLibrary?286:208,68),"新建人物",()=>EnterPersonScene(leaf,path));
                    continue;
                }
                string caption=title?"新建人物，"+label:label+"  →";
                var go=ActionKey("PersonStart",new JournalBox(rx,top+area+i*82+6,rw,76),caption,()=>EnterPersonScene(leaf,path));
                ((Text)Caption(go)).fontSize=Math.Min(30,Math.Max(23,(int)((rw-24)/caption.Length)));
            }
            if(paths.Count==0 && here.Reading==null)
                ActionKey("PersonChapter",new JournalBox(rx,top+pictureHeight-76,rw,76),item.Location==JournalLocation.None?"查看本篇来路  →":"查看本篇前情  →",()=>EnterPersonScene(leaf,null));
            bool textAvailable=lines.Length>0 || detail.OptionParagraphs.Count>0;
            if(textAvailable || here.Reading==null && !here.Matches(JournalFilter.Experienced) && detail.DisplayTitle(false)!=detail.Title)
                ActionKey("PersonText",here.Reading!=null?new JournalBox(w-312,h-68,312,68):single?new JournalBox(rx,top+area+6,284,66):new JournalBox(w-300-(title?314:0),h-68,300,68),textAvailable?"看原文（剧透）":"看原题（剧透）",()=>
                {
                    leaf.Reading=true;
                    DrawDetails();
                    inputSystem.SetSelectedGameObject(back.gameObject);
                });
        }

        private void EnterPersonScene(PersonLeaf leaf,JournalPath requested)
        {
            var fresh=JournalSource?.Invoke();
            var now=fresh?.PersonScenes(model,leaf.Person,leaf.Chapter,null).FirstOrDefault(m=>m.Item.Detail.Id==leaf.Detail);
            if(now==null)return;
            if(requested==null)
            {
                if(!fresh.Locate(model,now.Item))return;
            }
            else
            {
                var path=fresh.ScenePaths(now).FirstOrDefault(p=>p.Id==requested.Id && p.Kind==requested.Kind);
                if(path==null || !fresh.SelectPath(model,path))return;
            }
            model.ForgetPageHistory();
            leaf.AtStart=true;
            RefreshBrowser(requested==null?leaf.Detail:null,true);
            if(requested!=null)
            {
                if(currentEntry.isActiveAndEnabled && currentEntry.IsInteractable())OpenCurrentAction();
                else if(newEntry.isActiveAndEnabled && newEntry.IsInteractable())OpenDraft(EntryMode.NewRole);
                leaf.Preview=model.Draft!=null;
            }
            if(model.Draft==null)FocusBrowser();
        }
    }
}
