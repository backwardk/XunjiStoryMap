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
            var visibleRelation=links.Any(l=>model.ShowSpoilers || !IsCurrentCharacter(l) && l.Character.Id!=model.SelectedBranch?.CharacterId);
            var readings=model.RomanceMode?System.Array.Empty<PendingReading>():model.ReadingsAt(model.Selected.Id,detail.Id);
            var timing=BeaconDetailText.Timing(detail.TimingNote);
            var note=BeaconDetailText.CurrentNote(detail,model.ShowSpoilers,Lodging,Farewell,Visit,CampusForge,Journey);
            var routes=model.RoutesToDetail(detail);
            var branches=links.Length==0?System.Array.Empty<RomanceEntryContext>():model.BranchesToDetail(detail);
            if(!visibleRelation && readings.Length==0 && routes.Length==0 && branches.Length==0 && timing.Length==0 && note.Length==0 && !(model.ShowSpoilers && detail.Options.Count>0))
            {
                widgets.Paragraph(content,ref y,"DetailTitle",model.DetailTitle(detail),24);
                return;
            }
            var detailAction=TextAction(content,"Detail",ref y,(model.Expanded(detail.Id)?"－ ":"＋ ")+model.DetailTitle(detail)+(!model.RomanceMode && model.SelectedBranch==null && links.Length>0?" · 感情线":""),()=>Guard(()=>
            {if(token==detailGeneration && model.ToggleDetail(detail.Id))DrawDetails(true);}));
            detailAction.gameObject.AddComponent<JournalIndexRow>().Key="detail:"+detail.Id;
            if(!model.Expanded(detail.Id))return;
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
                if(!model.ShowSpoilers)continue;
                if(reading.Premise.Length>0)widgets.Paragraph(content,ref y,"ReadingPremise",reading.Premise,24);
                foreach(var line in reading.Speech)widgets.Paragraph(content,ref y,"Speech",line,24);
            }
            if(!model.ShowSpoilers)return;
            if(detail.Options.Count>0)widgets.Paragraph(content,ref y,"OptionHeading","原文选项",24);
            foreach(var paragraph in detail.OptionParagraphs)widgets.Paragraph(content,ref y,"Option",paragraph,24);
        }
    }
}
