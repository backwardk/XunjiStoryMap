using UnityEngine;
namespace Xunji.ProductNative
{
    public sealed partial class NativeBeaconPage
    {
        private bool branchPicker;
        private float branchDetailTop;
        private float branchRouteTop;
        private void DrawBranchChoices(RectTransform content,ref float y)
        {
            if(!model.RomanceMode || model.CharacterId.Length==0 || coverChapter && pagePositions.Count==0)return;
            var nodes=model.RomanceBranches;
            if(nodes.Length==0)
            {
                if(model.BranchIssue!=null)widgets.Paragraph(content,ref y,"BranchUnavailable","这段因缘暂不可查。",24);
                return;
            }
            var token=detailGeneration;
            TextAction(content,"BranchPicker",ref y,"要事 · "+(model.SelectedBranch?.Title??"全部"),()=>Guard(()=>
            {if(token!=detailGeneration || model.Draft!=null)return;branchPicker=!branchPicker;DrawDetails(true);}));
            if(!branchPicker)return;
            Add("","全部要事",ref y);
            foreach(var node in nodes)Add(node.Id,node.Title,ref y);
            void Add(string id,string title,ref float row)
            {
                var button=TextAction(content,"BranchOption",ref row,title,()=>Guard(()=>
                {
                    if(token!=detailGeneration || !model.SelectBranch(id))return;
                    branchPicker=false;DrawIndex();DrawDetails();
                }));
                button.GetComponent<MortalStoryMap.NativeJournal.JournalButtonFx>().SetCurrent((model.SelectedBranch?.Id??"")==id);
            }
        }
    }
}
