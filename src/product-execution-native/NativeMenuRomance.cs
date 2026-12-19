using System;
using System.Linq;
using Mortal.Core;
using UnityEngine.SceneManagement;
using Xunji.Execution;
using Xunji.Product;
namespace Xunji.ExecutionNative
{
    public sealed partial class NativeMenuExecutionAdapter:IRomancePremiseExecution
    {
        private sealed class PremiseLease
        {
            internal RomancePremiseOffer Offer;
            internal GameSave World;
            internal long Generation;
            internal int Scene;
        }
        private PremiseLease premisePreview,premiseArmed;
        public RomancePremiseOffer PreviewRomancePremise(string branchId,string selected)
        {
            var context=RomanceEntryContextRegistry.Current.Find(branchId,build);
            if(context!=null && context.EventId==selected)return PreviewBranch(context);
            if(branchId!=RomancePremiseChange.BranchId || selected!="sister-marriage")return RomancePremiseOffer.Unavailable("该节点的前情尚未核定");
            if(connection.Phase!=ExecutionPhase.Idle || connection.ContinuationActive || NativeExecutionConnection.HandoffArmed)
                return RomancePremiseOffer.Unavailable("当前正在交接，不能修改前情");
            premisePreview=null;
            try
            {
                NativeRomancePremise.RequirePreviewSource();var stat=NativeRomancePremise.Verify(connection.RomanceCatalog);
                var generation=connection.WorldGeneration;var scene=SceneManager.GetActiveScene().handle;
                var world=NativeWorld.Capture();var attachments=NativeAttachments.Capture();
                var change=new RomancePremiseChange(stat.Value);
                change.ApplyWorld(world);change.ApplyAttachments(attachments);
                ValueGraph.RequireEqual(world,NativeWorld.Capture());
                if(generation!=connection.WorldGeneration || scene!=SceneManager.GetActiveScene().handle)throw new MenuExecutionRejectedException("原来的情形已变，请重新核对前情。");
                var offer=RomancePremiseOffer.Create(Guid.NewGuid(),branchId,selected,stat.Value,0,NativeRomancePremise.DisplayName(stat.Value),NativeRomancePremise.DisplayName(0));
                premisePreview=new PremiseLease{Offer=offer,World=world,Generation=generation,Scene=scene};return offer;
            }
            catch(Exception error){return PreviewFailure(error,branchId,selected);}
        }
        private static RomancePremiseOffer PreviewFailure(Exception error,string branchId,string selected)
        {
            MenuExecutionFeedback.Report(text=>UnityEngine.Debug.LogError(text),"前情预览失败："+branchId+"/"+selected,error);
            var reason=error is MenuExecutionRejectedException && !string.IsNullOrEmpty(error.Message)?error.Message:"这段前情暂时无法核对。";
            return RomancePremiseOffer.Unavailable(reason);
        }
        public void ArmRomancePremise(RomancePremiseOffer preview)
        {
            var lease=premisePreview;
            if(lease==null || !ReferenceEquals(lease.Offer,preview) || !preview.Available || preview.AfterValue!=0)
                throw new MenuExecutionRejectedException("前情预览已失效，请重新核对");
            RequirePremiseWorld(lease);NativeRomancePremise.RequirePreviewSource();
            ArmHandoff(preview.EventId,false);premiseArmed=lease;
        }
        private void RequirePremiseWorld(PremiseLease lease)
        {
            if(lease.Generation!=connection.WorldGeneration || lease.Scene!=SceneManager.GetActiveScene().handle)
                throw new MenuExecutionRejectedException("原版已切换世界，旧前情不能提交");
            ValueGraph.RequireEqual(lease.World,NativeWorld.Capture());
        }
        private RomancePremiseChange ConsumeRomancePremise(string selected)
        {
            var lease=premiseArmed;if(lease==null)return null;
            premiseArmed=null;premisePreview=null;
            if(lease.Offer.EventId!=selected || sourceTicket!=null)throw new InvalidOperationException("感情前情交接入口不同");
            RequirePremiseWorld(lease);NativeRomancePremise.Verify(connection.RomanceCatalog);
            return new RomancePremiseChange(lease.Offer.BeforeValue);
        }
        private string RomanceHandoffIssue=>premiseArmed!=null && (premiseArmed.Generation!=connection.WorldGeneration || premiseArmed.Scene!=SceneManager.GetActiveScene().handle)?"原版已切换世界，前情调整已取消":null;
        private void ClearRomancePremise(){premisePreview=null;premiseArmed=null;ClearBranch();}
    }
}
