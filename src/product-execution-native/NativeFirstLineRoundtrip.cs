using System;
using System.Linq;
using Fungus;
using Mortal.Core;
using Mortal.Story;
using UnityEngine;
using Xunji.Execution;
using Xunji.Product;
namespace Xunji.ExecutionNative
{
    internal sealed partial class NativeFirstLineRoundtrip:IContinuationPort
    {
        private readonly NativeExecutionConnection connection;private readonly NativeOwnedRoutines routines;
        private readonly BeaconCatalog catalog;private NativeWriteScope writes;
        private readonly NativeChoiceCallbacks choices;internal readonly bool ChoiceMode;
        internal NativeChoiceReplay ChoiceReplay {get;private set;}
        internal NativeChoiceOwner[] TargetChoices {get;private set;}=Array.Empty<NativeChoiceOwner>();
        internal NativeChoiceOwner RebuiltChoice {get;private set;}
        private GameSave targetWorld;private RuntimeAttachment targetAttachments;private LuaEnvironment targetEnvironment;
        private float deadline,stableSince;private bool replayTextScope;private int replayTextCount;
        private readonly int thread=System.Threading.Thread.CurrentThread.ManagedThreadId;
        internal readonly ContinuationSession Session;
        internal NativeFirstLineOrigin Origin {get;private set;}
        internal bool TargetVerified {get;private set;}
        internal bool SourceVerified {get;private set;}
        internal GameSave TargetAtFirstInstruction {get;private set;}
        internal RuntimeAttachment AttachmentsAtFirstInstruction {get;private set;}
        internal GlobalSnapshot GlobalAtFirstInstruction {get;private set;}
        internal RuntimeAttachment SourceBeforeRandomRestore {get;private set;}
        internal int LoadCount {get;private set;}
        internal NativeRoutineOwner[] ObserveTargetOwners()=>routines.ForEnvironment(targetEnvironment);
        internal NativeChoiceOwner[] ObserveTargetChoices()=>choices.ForEnvironment(targetEnvironment);
        internal bool OwnedLoad {get;private set;}
        internal NativeRoutineOwner[] TargetOwners {get;private set;}=Array.Empty<NativeRoutineOwner>();
        internal bool Active=>Session.Active;
        internal bool LoadingScene=>Session.Phase==ContinuationPhase.LoadingTarget || Session.Phase==ContinuationPhase.LoadingSource;
        public bool Protected=>writes?.Protected==true;
        public string TargetScript=>"ch2_2_1";
        public string SourceScript=>FirstLineContract.Script;
        internal string SourceText=>ChoiceMode?PendingChoiceContract.TextKey:FirstLineContract.TextKey;
        public bool CanReturn=>NativeExecutionPort.StableFree();
        internal NativeFirstLineRoundtrip(NativeExecutionConnection current,NativeOwnedRoutines observed,BeaconCatalog identity,NativeChoiceCallbacks callbacks,bool choice=false)
        {connection=current;routines=observed;catalog=identity;choices=callbacks;ChoiceMode=choice;Session=new ContinuationSession(this);}
        public void Prepare()
        {
            NativeFirstLineIdentity.Verify();
            MenuEntryRegistry.Current.Require(catalog,"nangong-birthday",TargetScript);
            var boundary=connection.Source;
            Origin=new NativeFirstLineOrigin(connection,routines.Require(boundary.Cursor),ChoiceMode?choices:null);
            if(ChoiceMode)ChoiceReplay=new NativeChoiceReplay(Origin.Trace,Origin.BeforeScript.GlobalCopy());
            targetWorld=Origin.AtWait.WorldCopy();targetWorld.CurrentScene="Story";targetWorld.CurrentStoryScript=targetWorld.StartStoryScript=TargetScript;
            ValueGraph.RequireEqual(Origin.AtWait.WorldCopy(),targetWorld,"CurrentScene","CurrentStoryScript","StartStoryScript");
            targetAttachments=Origin.AtWait.AttachmentCopy();
            writes=new NativeWriteScope();ValueGraph.RequireEqual(Origin.AtWait.GlobalCopy(),NativeWriteScope.Capture());
        }
        public void AbortPreparation(){writes?.Release();writes=null;}
        public void LoadTarget()
        {
            if(!Origin.Boundary.SameWaitingPoint(connection.Source))throw new InvalidOperationException("提交前原句已推进");
            routines.RevokeEnvironment(Origin.Owner);choices.RevokeEnvironment(Origin.Owner.Environment);Load(targetWorld,targetAttachments);
        }
        public void VerifyTarget()
        {
            if(!Origin.Owner.Lease.Revoked || !Origin.ObjectsRetired)throw new InvalidOperationException("目标首指令前旧Lua/对白/写字拥有者尚未退出");
            var lua=NativeFields.Existing<LuaManager>();VerifyResource(lua,TargetScript,"nangong-birthday");
            NativeAttachments.Restore(targetAttachments,false);
            TargetAtFirstInstruction=NativeWorld.Capture();AttachmentsAtFirstInstruction=NativeAttachments.Capture(false);GlobalAtFirstInstruction=NativeWriteScope.Capture();
            ValueGraph.RequireEqual(targetWorld,TargetAtFirstInstruction);NativeAttachments.Verify(targetAttachments,false);writes.VerifyUnchanged();
            targetEnvironment=NativeFields.Get<LuaEnvironment>(lua,"_luaEnvironment");TargetVerified=true;
        }
        public void LoadSource()
        {
            TargetOwners=routines.ForEnvironment(targetEnvironment);
            foreach(var owner in TargetOwners)owner.Lease.Revoke();
            TargetChoices=choices.ForEnvironment(targetEnvironment);choices.RevokeEnvironment(targetEnvironment);
            // CL-015：从首脚本前封存重建来源会把回想退回出发前，覆盖原版在目标里新增的记录；该回滚合同未核，记录有变化即拒绝本路径。
            if(ValueGraph.Difference(Origin.BeforeScript.AttachmentCopy().StoryLog,NativeStoryLog.Capture())!=null)throw new InvalidOperationException("回想记录已由原版更新，来源重建回滚未核定，拒绝");
            replayTextCount=0;stableSince=0;Load(Origin.BeforeScript.WorldCopy(),Origin.BeforeScript.AttachmentCopy());
        }
        public void VerifyBeforeSource()
        {
            if(targetEnvironment!=null || !Origin.ObjectsRetired || TargetOwners.Any(o=>!o.Lease.Revoked))throw new InvalidOperationException("来源重建前目标旧环境仍在执行");
            var lua=NativeFields.Existing<LuaManager>();VerifyResource(lua,SourceScript,"sister-marriage");
            NativeAttachments.Restore(Origin.BeforeScript.AttachmentCopy(),false);
            ValueGraph.RequireEqual(Origin.BeforeScript.WorldCopy(),NativeWorld.Capture());NativeAttachments.Verify(Origin.BeforeScript.AttachmentCopy(),false);writes.VerifyUnchanged();
            ValueGraph.RequireEqual(Origin.BeforeCheckpoints,NativeCheckpointWitness.Capture());
            ChoiceReplay?.Start(lua);
        }
        private void Load(GameSave world,RuntimeAttachment attachment)
        {
            deadline=Time.unscaledTime+90;OwnedLoad=true;LoadCount++;
            try{NativeWorld.Load(world);NativeAttachments.Restore(attachment,false);NativeFields.Existing<SceneController>().LoadCurrentScene();}
            finally{OwnedLoad=false;}
        }
        internal bool BeforeScript(LuaManager lua)
        {
            if(Session.Phase==ContinuationPhase.FollowingTarget)return true;
            return Session.BeforeScript(Session.Generation,lua.ScriptName);
        }
        internal void Tick()
        {
            if(!Active)return;
            if((LoadingScene || Session.Phase==ContinuationPhase.WaitingSource) && Time.unscaledTime>deadline){Session.Timeout(Session.Generation);return;}
            if(Session.Phase!=ContinuationPhase.WaitingSource)return;
            var boundary=connection.Source;
            try{ChoiceReplay?.Tick(boundary);}catch(Exception error){RevokeForExternalLoad();Session.Fail(error);return;}
            if(boundary.Kind!=(ChoiceMode?SourceBoundaryKind.ChoiceWait:SourceBoundaryKind.DialogueWait) || boundary.Cursor.Script!=SourceScript || boundary.Cursor.TextKey!=SourceText){stableSince=0;return;}
            if(stableSince==0){stableSince=Time.unscaledTime;return;}
            if(Time.unscaledTime-stableSince>=.8f)Session.SourceReady(Session.Generation);
        }
        public void Commit(){writes.Release();writes=null;SourceVerified=true;}
        public void RevokeForExternalLoad(){routines.RevokeAllOwned();choices.RevokeAll();Origin?.Owner.Lease.Revoke();}
        public void ReleaseForExternalLoad(){writes?.Release();writes=null;}
        // v0.38 一去不回：旧现场已撤销、目标已核对；释放保护并丢掉封存的来源，之后不再重建。
        public void ReleaseToNative()
        {
            writes.VerifyUnchanged();writes.Release();writes=null;
            Origin=null;ChoiceReplay=null;targetWorld=null;targetAttachments=null;
        }
    }
}
