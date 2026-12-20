using System.Linq;
using MortalStoryMap.NativeJournal;
using UnityEngine;
using Xunji.Product;
namespace Xunji.ProductNative
{
    public sealed partial class NativeBeaconPage
    {
        public ForgeVisit CampusForge {private get;set;}
        public TangmenLodging Lodging {private get;set;}
        public KongtongFarewell Farewell {private get;set;}
        public JianglingJourney Journey {private get;set;}
        public KongtongVisit Visit {private get;set;}
        // 梗概只属于当前片段。每次重绘先收起，只有当次点击能请求展开。
        private string openSynopsis,requestedSynopsis;
        private static string SynopsisLabel(bool open)=>open?"收起梗概":"看梗概（剧透）";

        private void ToggleSynopsis(string id)
        {
            requestedSynopsis=openSynopsis==id?null:id;
            DrawDetails(true);
            var focus=details.GetComponentsInChildren<UnityEngine.UI.Button>().FirstOrDefault(b=>
                b.name=="SynopsisToggle" && b.GetComponent<JournalIndexRow>()?.Key==id);
            if(focus!=null)inputSystem.SetSelectedGameObject(focus.gameObject);
        }

        private void DrawSynopsis(RectTransform content,ref float y,int token,string id,StorySynopsis story)
        {
            if(story==null)return;
            bool shown=openSynopsis==id;
            var toggle=TextAction(content,"SynopsisToggle",ref y,SynopsisLabel(shown),()=>Guard(()=>
            {
                if(token==detailGeneration && content!=null && content.gameObject.activeInHierarchy)ToggleSynopsis(id);
            }));
            toggle.gameObject.AddComponent<JournalIndexRow>().Key=id;
            widgets.Paragraph(content,ref y,shown?"SceneSynopsis":"SceneBrief",story.Text(shown),ReadingSize(26));
        }

        private void DrawGroupedDetails(RectTransform content,ref float y,string focusDetailId)
        {
            var primary=model.PrimaryDetails;var other=model.OtherDetails;var token=detailGeneration;
            widgets.Paragraph(content,ref y,"DetailsHeading",model.RomanceMode?"本线要事 · "+primary.Length+"项":"故事细目",28,true);
            foreach(var detail in primary)
            {
                if(detail.Id==focusDetailId)branchDetailTop=y;
                DrawOneDetail(content,ref y,detail,token);
            }
            if(other.Length==0 || (InkOverviewEnabled && model.RomanceMode))return;
            TextAction(content,"OtherDetails",ref y,(model.OtherDetailsOpen?"－ ":"＋ ")+"其他故事细目（"+other.Length+"）",()=>Guard(()=>
            {if(token==detailGeneration && model.ToggleOtherDetails())DrawDetails(true);}));
            if(model.OtherDetailsOpen)foreach(var detail in other)DrawOneDetail(content,ref y,detail,token);
        }
        private void DrawOneDetail(RectTransform content,ref float y,BeaconDetail detail,int token)
        {
            if(branchDetailTop<0 && model.SelectedBranch?.IncludesDetail(model.Selected.Id,detail.Id)==true)branchDetailTop=y;
            var links=EventLinks().Where(l=>l.CanShowName(model.ShowSpoilers,detail)).ToArray();
            var readings=model.RomanceMode?System.Array.Empty<PendingReading>():model.ReadingsAt(model.Selected.Id,detail.Id);
            var timing=BeaconDetailText.Timing(detail.TimingNote);
            var note=BeaconDetailText.DepartureHint(detail,model.ShowSpoilers,Lodging,Farewell,Visit,CampusForge,Journey);
            var routes=model.RoutesToDetail(detail);
            var branches=links.Length==0?System.Array.Empty<RomanceEntryContext>():model.BranchesToDetail(detail);
            var detailAction=TextAction(content,"Detail",ref y,(model.Expanded(detail.Id)?"－ ":"＋ ")+model.DetailTitle(detail)+(!model.RomanceMode && model.SelectedBranch==null && links.Length>0?" · 感情线":""),()=>Guard(()=>
            {if(token==detailGeneration && model.ToggleDetail(detail.Id))DrawDetails(true);}));
            detailAction.gameObject.AddComponent<JournalIndexRow>().Key="detail:"+detail.Id;
            if(!model.Expanded(detail.Id))return;
            DrawSynopsis(content,ref y,token,detail.Id,detail.Synopsis);
            foreach(var entry in branches)
            {
                string caption="从「"+entry.EntryTitle+"」起";
                if(entry.BranchId=="mei-confession-vows")caption+=" · 小梅";
                if(entry.BranchId=="zhu-relationship-vows")caption+=" · 小竹";
                var row=PageLink(content,"DetailBranch",ref y,caption,token,
                    ()=>model.OpenDetailBranch(detail,entry.BranchId),detail.BranchLeadDetail??detail.Id);
                var identity=row.gameObject.AddComponent<DetailRouteIdentity>();
                identity.DetailId=detail.Id;identity.RouteId=entry.BranchId;
            }
            foreach(var route in routes)
            {
                string caption="从「"+route.Title+"」起";
                if(detail.Id=="tangmen-study-temple" && detail.PreparationRoute!=null)
                    caption=route.Id==detail.PreparationRoute?"从离家那日选住处":"从破庙交手起";
                else if(routes.Length>1)caption+=" · "+model.Routes.ViaCaption(route);
                var row=PageLink(content,"DetailRoute",ref y,caption,token,()=>model.OpenEventRoute(route.Id,detail));
                var identity=row.gameObject.AddComponent<DetailRouteIdentity>();
                identity.DetailId=detail.Id;identity.RouteId=route.Id;
            }
            if(detail.Id=="snow-turning-point")
            {
                float top=y;
                bool beside=content.rect.width>=700;
                float width=beside?content.rect.width*.50f:content.rect.width;
                float height=width*9/16;
                var copy=beside?JournalWidgets.Box(content,"TransmissionText",new JournalBox(0,top,content.rect.width-width-28,height)):content;
                float textY=beside?0:y;
                if(timing.Length>0)widgets.Paragraph(copy,ref textY,"Timing",timing,24);
                if(note.Length>0)widgets.Paragraph(copy,ref textY,"Note",note,24);
                DrawStoryScene(content,new JournalBox(beside?content.rect.width-width:0,beside?top:textY,width,height),detail.Script);
                y=(beside?top+Mathf.Max(height,textY):textY+height)+12;
            }
            else
            {
                if(detail.Kind=="同期独立支线")widgets.Paragraph(content,ref y,"Kind",detail.Kind,24);
                if(timing.Length>0)widgets.Paragraph(content,ref y,"Timing",timing,24);
                if(note.Length>0)widgets.Paragraph(content,ref y,"Note",note,24);
            }
            DrawRomanceEvidence(content,ref y,detail,links);
            foreach(var reading in readings)
            {
                var who=model.Catalog.Romance.Characters.First(c=>c.Id==reading.CharacterId);
                var title=reading.Title.Length==0 || reading.Title==detail.Title?who.Name:who.Name+" · "+reading.Title;
                widgets.Paragraph(content,ref y,"ReadingTitle",title,24,true);
                DrawSynopsis(content,ref y,token,reading.Id,reading.Synopsis);
            }
        }
    }
}
