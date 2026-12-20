using System;
using System.Linq;
namespace Xunji.Product
{
    public sealed partial class BeaconBrowserModel
    {
        private readonly Func<PendingReadingRegistry> readingSource;
        private PendingReadingRegistry readings;private bool readingsRead;
        public string ReadingIssue {get;private set;}
        public PendingReading[] ReadingsFor(string characterId)
        {
            if(!Catalog.Romance.Characters.Any(c=>c.Id==characterId && c.Pending))return new PendingReading[0];
            if(!readingsRead)
            {
                readingsRead=true;
                try{var value=readingSource();value.ValidateCatalog(Catalog);readings=value;}
                catch(Exception error){ReadingIssue=error.Message;}
            }
            return readings==null?new PendingReading[0]:readings.ForCharacter(characterId);
        }
        public bool HasReadings(string characterId)=>ReadingsFor(characterId).Length>0;
        public PendingReading[] ReadingsAt(string eventId,string detailId)
        {
            return Catalog.Romance.Characters.Where(c=>c.Pending).SelectMany(c=>ReadingsFor(c.Id))
                .Where(r=>r.EventId==eventId && r.DetailId==detailId).ToArray();
        }
        public bool ReadingMode=>RomanceMode && Character?.Pending==true && HasReadings(CharacterId);
        private bool ReadingIncludes(string eventId)=>ReadingMode && ReadingsFor(CharacterId).Any(r=>r.EventId==eventId);
        private bool ReadingIncludesDetail(string detailId)=>ReadingMode && ReadingsFor(CharacterId).Any(r=>r.EventId==SelectedId && r.DetailId==detailId);
        private BeaconEvent[] VisibleReadingEvents()
        {
            var items=ReadingsFor(CharacterId);
            var terms=BeaconCatalog.QueryTerms(Query);
            return Catalog.Filter("",Year,CriticalOnly).Where(e=>items.Where(r=>r.EventId==e.Id).Any(r=>{
                string text=e.SearchTitle+" "+e.Place+" "+r.Title+" "+BrowseTitle(e.Details.First(d=>d.Id==r.DetailId));
                return terms.All(term=>Character.Matches(term) || text.IndexOf(term,StringComparison.OrdinalIgnoreCase)>=0);
            })).ToArray();
        }
        public bool LocateReading(string readingId)
        {
            if(Closed || Draft!=null || ConditionsOpen || !ReadingMode || Selected==null)return false;
            var item=ReadingsFor(CharacterId).FirstOrDefault(r=>r.Id==readingId && r.EventId==Selected.Id);
            if(item==null || !Browse(false,keepEventBranch:true))return false;
            expanded.Add(item.DetailId);
            return true;
        }
    }
}
