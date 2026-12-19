using System;
using System.Linq;
namespace Xunji.Product
{
    public sealed partial class BeaconBrowserModel
    {
        private readonly Func<RomanceBranchRegistry> branchSource;
        private RomanceBranchRegistry branches;
        private bool branchesRead;
        private bool entriesRead;
        private RomanceEntryContextRegistry entries;
        public string BranchIssue {get;private set;}
        public RomanceBranch SelectedBranch {get;private set;}
        // 一份目录在同一册页中不变。先核定人物原文，再核对独立入口，失败时仍可浏览。
        private RomanceBranchRegistry ReadBranches()
        {
            if(!branchesRead)
            {
                branchesRead=true;
                try{var value=branchSource();value.ValidateCatalog(Catalog);branches=value;}
                catch(Exception error){BranchIssue=error.Message;}
            }
            return branches;
        }
        private RomanceEntryContextRegistry ReadEntries()
        {
            if(!entriesRead && ReadBranches()!=null)
            {
                entriesRead=true;
                try{var value=RomanceEntryContextRegistry.Current;value.ValidateCatalog(Catalog,branches);entries=value;}
                catch(Exception error){BranchIssue=error.Message;}
            }
            return entries;
        }
        // 目录中收录的扩展原文不等于从该事件起点能进入对应节点。
        public RomanceEntryContext SelectedBranchContext
        {
            get
            {
                if(SelectedBranch==null)return null;
                var context=ReadEntries()?.Find(SelectedBranch.Id,Catalog.Build);
                return context?.EventId==SelectedId?context:null;
            }
        }
        public string BranchEntryIssue=>Character?.Pending==true?"感情入口尚未核定。":SelectedBranch!=null && SelectedBranchContext==null &&
            string.IsNullOrEmpty(SelectedBranch.Targets.SingleOrDefault(t=>t.EventId==SelectedId)?.EntryScript)?
                (SelectedId=="tangmen-battle"?"从决战前夜动身。":"此处可查阅，分支入口尚未接通。"):null;
        public string SelectedEntryUnavailableReason=>SelectedBranchContext!=null?null:BranchEntryIssue??MenuEntryRegistry.Current.UnavailableReason(SelectedId);
        public RomancePremiseOffer BranchPremise {get;private set;}
        public bool SetBranchPremise(bool adjust,RomancePremiseOffer preview=null)
        {
            if(Closed || Draft==null || Draft.Mode!=EntryMode.CurrentWorld || SelectedBranch==null)return false;
            var context=SelectedBranchContext;
            if(adjust && context!=null && !context.AcceptsAdjustment(preview))return false;
            if(adjust && (preview==null || !preview.ChangesWorld || preview.BranchId!=SelectedBranch.Id || preview.EventId!=SelectedId))return false;
            BranchPremise=adjust?preview:null;return true;
        }
        public RomanceBranch[] RomanceBranches
        {
            get
            {
                if(!RomanceMode || CharacterId.Length==0 || Character==null || Character.Pending)return new RomanceBranch[0];
                return ReadBranches()==null?Array.Empty<RomanceBranch>():branches.Nodes.Where(n=>n.CharacterId==CharacterId).ToArray();
            }
        }
        // 反向定位到已有的独立前情。只沿同一章、同一人物的一层关联，不替玩家选人或应用前情。
        public RomanceEntryContext[] BranchesToDetail(BeaconDetail detail)
        {
            if(Closed || Draft!=null || ConditionsOpen || RouteMode || ChartOpen || ReadingMode ||
               AllowedEntryMode==EntryMode.NewRole || SelectedBranch!=null || Selected==null || detail==null ||
               !Selected.Details.Contains(detail) || Character?.Pending==true)
                return Array.Empty<RomanceEntryContext>();
            var links=Catalog.Romance.ForEvent(Selected.Id,CharacterId);
            if(links.Length==0 || ReadEntries()==null)return Array.Empty<RomanceEntryContext>();
            var lead=detail.BranchLeadDetail==null?detail:Selected.Details.Single(d=>d.Id==detail.BranchLeadDetail);
            return entries.Entries.Where(e=>e.EventId==Selected.Id &&
                branches.Nodes.Any(n=>n.Id==e.BranchId && n.IncludesDetail(Selected.Id,lead.Id)) &&
                links.Any(l=>l.Character.Id==e.CharacterId && l.CanShowName(ShowSpoilers,detail) && l.CanShowName(ShowSpoilers,lead)))
                .ToArray();
        }
        public bool OpenDetailBranch(BeaconDetail detail,string branchId)
        {
            if(detail==null || !Expanded(detail.Id) || !BranchesToDetail(detail).Any(e=>e.BranchId==branchId))return false;
            var node=branches.Nodes.Single(n=>n.Id==branchId);
            eventSource=new EventPage(this,detail);
            RomanceMode=false;CharacterId="";SelectedBranch=node;BranchPremise=null;
            Query="";Year=0;CriticalOnly=false;OtherDetailsOpen=false;expanded.Clear();
            FocusBranchDetails();
            return true;
        }
        public bool SelectBranch(string id)
        {
            if(Closed || Draft!=null || !RomanceMode || RouteMode || ConditionsOpen)return false;
            var node=string.IsNullOrEmpty(id)?null:RomanceBranches.SingleOrDefault(n=>n.Id==id);
            if(!string.IsNullOrEmpty(id) && node==null)return false;
            SelectedBranch=node;BranchPremise=null;OtherDetailsOpen=false;expanded.Clear();
            var visible=Visible;if(Selected==null || !visible.Contains(Selected))Selected=visible.FirstOrDefault();
            FocusBranchDetails();return true;
        }
        private void FocusBranchDetails()
        {
            if(SelectedBranch==null || Selected==null)return;
            foreach(var detail in Selected.Details.Where(d=>SelectedBranch.IncludesDetail(Selected.Id,d.Id)))expanded.Add(detail.Id);
        }
    }
}
