using System;
using Mortal.Core;
using UnityEngine.SceneManagement;
using Xunji.Execution;
using Xunji.Product;
using System.Linq;
namespace Xunji.ExecutionNative
{
    public sealed partial class NativeMenuExecutionAdapter:IRomanceBranchExecution
    {
        private sealed class BranchLease
        {
            internal RomanceEntryContext Context;internal RomancePremiseOffer Offer;
            internal GameSave World;internal long Generation;internal int Scene;
        }
        private BranchLease branchPreview,branchArmed;
        // 展开册页时只读已有记录。缺项或同名多项都不能当作零。
        private static int ExistingBranchFlag(string name)
        {
            var missions=NativeFields.Existing<MissionManagerData>();
            var flags=missions?.FlagsCollection?.Where(c=>c!=null && c.List!=null).SelectMany(c=>c.List)
                .Where(f=>f!=null && f.name==name).Distinct().Take(2).ToArray();
            return flags?.Length==1?flags[0].State:-1;
        }
        public MenuExecutionState InspectRomanceBranch(string branchId,string selected,string scene,bool preserving)
        {
            var context=NativeRomanceContext.Find(connection.RomanceCatalog,branchId);
            var state=Inspect(selected,scene);
            if(context.EventId!=selected)return new MenuExecutionState(state.Active,false,false,"请重新选一次事件。",state.Stage,state.EventId);
            // 标题页已有本局要求或更具体的拒绝原因，交给册页按档库状态显示。
            if(scene=="Title" && !state.CanEnter)return state;
            if(scene!="Free")return new MenuExecutionState(state.Active,false,false,"回到自由行动后可进入这段前情。",state.Stage,state.EventId);
            var allowed=MenuExecutionPolicy.IndependentBranch(selected,scene,state,context);
            if(allowed.CanEnter && RomanceBranchPayload.VowConflict(branchId,ExistingBranchFlag) is string conflict)
                return new MenuExecutionState(state.Active,false,false,conflict,state.Stage,state.EventId);
            if(allowed.CanEnter && context.BranchId=="ye-valley-journey" &&
                (ExistingBranchFlag("E12000")!=1 || ExistingBranchFlag("E14000")!=0))
                return new MenuExecutionState(state.Active,false,false,"云裳须仍在唐门。",state.Stage,state.EventId);
            if(allowed.CanEnter && preserving && context.PreserveIssue(ExistingBranchFlag) is string issue)
                return new MenuExecutionState(state.Active,false,false,issue,state.Stage,state.EventId);
            return allowed;
        }
        private BranchLease CaptureBranch(RomanceEntryContext context)
        {
            if(connection.Phase!=ExecutionPhase.Idle || connection.ContinuationActive || NativeExecutionConnection.HandoffArmed)
                throw new MenuExecutionRejectedException("当前正在交接，先别另选分支");
            NativeRomancePremise.RequirePreviewSource();NativeRomancePremise.VerifySourceFiles();
            NativeRomanceContext.VerifyMechanicFiles(context);
            var lease=new BranchLease{Context=context,Generation=connection.WorldGeneration,Scene=SceneManager.GetActiveScene().handle,World=NativeWorld.Capture()};
            if(RomanceBranchPayload.VowConflict(context.BranchId,key=>RomanceBranchPayload.ReadFlag(lease.World,key)) is string conflict)
                throw new MenuExecutionRejectedException(conflict);
            if(context.BranchId=="ye-valley-journey" &&
                (RomanceBranchPayload.ReadFlag(lease.World,"E12000")!=1 || RomanceBranchPayload.ReadFlag(lease.World,"E14000")!=0))
                throw new MenuExecutionRejectedException("云裳须仍在唐门。");
            RequireBranchWorld(lease);return lease;
        }
        private RomancePremiseOffer PreviewBranch(RomanceEntryContext context)
        {
            branchPreview=null;
            if(!context.HasOptionalPremise)return RomancePremiseOffer.Unavailable("这段沿用当前前情，由原版交谈继续。");
            try
            {
                var lease=CaptureBranch(context);
                if(context.BranchId=="ye-valley-journey")
                {
                    int before=RomanceBranchPayload.ReadAffinity(lease.World,context.OptionalRelationshipKey);
                    if(before<context.OptionalRelationshipMinimum && RomanceBranchPayload.ReadFlag(lease.World,"M50024")==1)
                        return RomancePremiseOffer.Unavailable("离山的前情已成。");
                    int after=Math.Max(before,context.OptionalRelationshipMinimum);
                    if(NativeRomancePremise.YeAffinity().Value!=before)throw new InvalidOperationException("云裳好感已变，请重新核对");
                    lease.Offer=RomancePremiseOffer.Create(Guid.NewGuid(),context.BranchId,context.EventId,before,after,
                        before.ToString(),after.ToString(),"云裳好感");
                }
                else if(context.BranchId=="xiang-lantern-company")
                {
                    int before=RomanceBranchPayload.ReadFlag(lease.World,"M40014"),affinity=RomanceBranchPayload.ReadAffinity(lease.World);
                    NativeRomancePremise.VerifyXiangAffinity(affinity);
                    lease.Offer=RomancePremiseOffer.Create(Guid.NewGuid(),context.BranchId,context.EventId,before,1,
                        CompanionName(before),"龙湘","上元同行",affinity);
                }
                else if(context.BranchId=="lan-snow-confession")
                {
                    var stat=NativeRomancePremise.LoverStat();int before=RomancePremiseChange.ReadLover(lease.World);
                    if(before!=stat.Value)throw new InvalidOperationException("心上人记录与原版属性不同");
                    lease.Offer=RomancePremiseOffer.Create(Guid.NewGuid(),context.BranchId,context.EventId,before,5,
                        NativeRomancePremise.DisplayName(before),NativeRomancePremise.DisplayName(5));
                }
                else
                {
                    int before=RomanceBranchPayload.ReadFlag(lease.World);
                    lease.Offer=RomancePremiseOffer.Create(Guid.NewGuid(),context.BranchId,context.EventId,before,context.OptionalPremiseState,
                        FlagName(before),FlagName(context.OptionalPremiseState),"崆峒前情");
                }
                Payload(lease).ApplyWorld(lease.World);Payload(lease).ApplyAttachments(NativeAttachments.Capture());
                branchPreview=lease;return lease.Offer;
            }
            catch(Exception error){return PreviewFailure(error,context.BranchId,context.EventId);}
        }
        private static string FlagName(int value)=>value==0?"尚未分流":value==1?"虞小梅":value==2?"郁竹":"其他（"+value+"）";
        private static string CompanionName(int value)=>value==1?"龙湘":value==2?"福韫":value==0?"未定同行":"其他（"+value+"）";
        private static RomanceBranchPayload Payload(BranchLease lease)
        {
            if(lease.Offer==null)return new RomanceBranchPayload(lease.Context.BranchId);
            if(lease.Context.BranchId=="xiang-lantern-company")return RomanceBranchPayload.ForXiang(lease.Offer.BeforeValue,lease.Offer.AffinityBefore??throw new InvalidOperationException("缺少好感预览"));
            if(lease.Context.BranchId=="ye-valley-journey")
            {
                if(NativeRomancePremise.YeAffinity().Value!=lease.Offer.BeforeValue)throw new MenuExecutionRejectedException("云裳好感已变，请重新核对");
                return lease.Offer.ChangesWorld?RomanceBranchPayload.ForYeValley(lease.Offer.BeforeValue):new RomanceBranchPayload(lease.Context.BranchId);
            }
            if(lease.Context.BranchId=="lan-snow-confession")return RomanceBranchPayload.ForSnow(lease.Offer.BeforeValue);
            return new RomanceBranchPayload(lease.Context.BranchId,lease.Offer.BeforeValue);
        }
        public void ArmRomanceBranch(string branchId,string selected,RomancePremiseOffer adjustment)
        {
            var context=NativeRomanceContext.Find(connection.RomanceCatalog,branchId);
            if(context.EventId!=selected)throw new InvalidOperationException("独立分支关联不同");
            BranchLease lease;
            if(adjustment==null)
            {
                lease=CaptureBranch(context);
                var issue=context.PreserveIssue(key=>RomanceBranchPayload.ReadFlag(lease.World,key));
                if(issue!=null)throw new MenuExecutionRejectedException(issue);
            }
            else
            {
                lease=branchPreview;
                if(lease==null || !ReferenceEquals(lease.Offer,adjustment) || lease.Context!=context || !adjustment.Available ||
                    !context.AcceptsAdjustment(adjustment))
                    throw new MenuExecutionRejectedException("分支前情预览已失效");
                RequireBranchWorld(lease);NativeRomancePremise.RequirePreviewSource();
                if(lease.Offer.AffinityBefore.HasValue)NativeRomancePremise.VerifyXiangAffinity(lease.Offer.AffinityBefore.Value);
                Payload(lease).ApplyWorld(lease.World);Payload(lease).ApplyAttachments(NativeAttachments.Capture());
            }
            // 原来源武装保持共用；ArmHandoff会清旧票据，局部lease只在其成功后提交。
            ArmHandoff(selected,false);branchArmed=lease;
        }
        private void RequireBranchWorld(BranchLease lease)
        {
            if(lease.Generation!=connection.WorldGeneration || lease.Scene!=SceneManager.GetActiveScene().handle)
                throw new MenuExecutionRejectedException("原版已换世界，独立分支请求已取消");
            ValueGraph.RequireEqual(lease.World,NativeWorld.Capture());
        }
        private RomanceBranchPayload ConsumeRomanceBranch(string selected)
        {
            var lease=branchArmed;if(lease==null)return null;branchArmed=null;branchPreview=null;
            if(lease.Context.EventId!=selected || sourceTicket!=null)throw new InvalidOperationException("独立分支交接来源不同");
            RequireBranchWorld(lease);NativeRomancePremise.VerifySourceFiles();
            if(lease.Offer?.AffinityBefore.HasValue==true)NativeRomancePremise.VerifyXiangAffinity(lease.Offer.AffinityBefore.Value);
            var payload=Payload(lease);payload.ApplyAttachments(NativeAttachments.Capture());return payload;
        }
        private string BranchHandoffIssue=>branchArmed!=null && (branchArmed.Generation!=connection.WorldGeneration || branchArmed.Scene!=SceneManager.GetActiveScene().handle)?"原版已换世界，分支交接已取消。":null;
        private void ClearBranch(){branchPreview=null;branchArmed=null;}
    }
}
