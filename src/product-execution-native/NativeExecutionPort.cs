using System;
using System.Collections.Generic;
using System.Linq;
using Mortal.Core;
using Mortal.Free;
using Xunji.Execution;
using Xunji.Product;
namespace Xunji.ExecutionNative
{
    internal sealed class NativeExecutionPort:IExecutionPort<GameSave,RuntimeAttachment>
    {
        private readonly BeaconCatalog catalog;
        internal ExecutionTicket PendingTicket {get;private set;}
        internal bool Returning {get;private set;}
        internal bool OwnedLoad {get;private set;}
        internal RuntimeAttachment PendingAttachments {get;private set;}
        // 最近一次出发时捕获的世界与存档栏位，只供写崩溃备份。
        internal GameSave OriginWorld {get;private set;}
        internal string OriginSlot {get;private set;}
        private EntryTarget pendingTarget;
        internal string PendingEventId=>pendingTarget?.EventId;
        internal string PendingBranchId=>pendingTarget?.RomanceBranch?.BranchId;
        internal Func<bool> IsNewCharacterOpening;
        internal Action<GameSave,RuntimeAttachment> ConfigureNewCharacter;
        internal FiniteStorySource ActivitySource;
        internal Func<bool> ActivityStillOpen;
        internal Action LeaveActivity;
        private bool EntryStillOpen()=>ActivityStillOpen?.Invoke()??IsNewCharacterOpening?.Invoke()??StableFree();
        internal NativeExecutionPort(BeaconCatalog source){catalog=source??throw new ArgumentNullException(nameof(source));}
        // CL-015R1：只有保留来源的受控测试连接设置；产品单向放行时为 null。
        internal NativeStoryLogWitness LogWitness;
        internal static bool StableFree()
        {
            try
            {
                var free=NativeFields.Existing<FreeManager>();var player=NativeFields.Existing<PlayerStatManagerData>();
                var scene=NativeFields.Existing<SceneController>();
                // CL-014：新版官方回想面板打开时不是稳定来源（不开册页交接、不签返回）。
                if(free.IsStoryLogOpen)return false;
                for(var i=0;i<UnityEngine.SceneManagement.SceneManager.sceneCount;i++)
                    if(UnityEngine.SceneManagement.SceneManager.GetSceneAt(i).name.StartsWith("Loading",StringComparison.Ordinal))return false;
                // 任务的开场词和提醒会保留在地图上供再次取用。原版用 IsProcessing 标记正在播放的对白。
                return player.CurrentScene=="Free" && free.isActiveAndEnabled && !free.IsProcessing && Convert.ToInt32(NativeFields.Get<object>(scene,"_status"))==4 &&
                    free.gameObject.scene.handle==UnityEngine.SceneManagement.SceneManager.GetActiveScene().handle &&
                    UnityEngine.Time.timeScale==1f && !NativeFields.Get<bool>(free,"_menuOpen") &&
                    !NativeFields.Get<bool>(free,"_statOpen") && !NativeFields.Get<bool>(free,"_saveOpen") &&
                    !NativeFields.Get<bool>(NativeFields.Existing<MissionManagerData>(),"_isTriggerSubMission");
            }
            catch{return false;}
        }
        // 死亡结局画面：原版已结束这一段且场景加载完毕；之后只能由我们整份换回来源。
        internal static bool StableDeathScene()=>Settled("GameOver");
        // 战役主角阵亡面板：不换场景，原版只给重新开始/回主选单；画面停稳后同样整份换回来源。
        internal static bool StableBattleDefeat()=>Settled("Battle") && NativeExecutionConnection.BattleDefeatShown();
        // 体验中回到了标题画面：标题本身不改世界，停稳后同样整份换回来源。
        internal static bool StableTitle()
        {
            try{return Settled("Title") && NativeFields.Existing<TitleManager>().isActiveAndEnabled;}
            catch{return false;}
        }
        private static bool Settled(string scene)
        {
            try
            {
                if(UnityEngine.SceneManagement.SceneManager.GetActiveScene().name!=scene)return false;
                for(var i=0;i<UnityEngine.SceneManagement.SceneManager.sceneCount;i++)
                    if(UnityEngine.SceneManagement.SceneManager.GetSceneAt(i).name.StartsWith("Loading",StringComparison.Ordinal))return false;
                return Convert.ToInt32(NativeFields.Get<object>(NativeFields.Existing<SceneController>(),"_status"))==4;
            }
            catch{return false;}
        }
        public void ValidateEntry(EntryTarget target)
        {
            if(target==null || target.Build!=catalog.Build || catalog.Release!=UnityEngine.Application.version)throw new InvalidOperationException("进入版本不符");
            if(IsNewCharacterOpening==null && NativeRouteJump.StudyIssue(target.EventId) is string studyIssue)
                throw new MenuExecutionRejectedException(studyIssue);
            if(target.RomanceBranch!=null)
            {
                var context=NativeRomanceContext.Find(catalog,target.RomanceBranch.BranchId);
                if(context.EventId!=target.EventId || context.PreludeScript!=target.Script)throw new InvalidOperationException("独立分支入口不同");
                NativeRomancePremise.VerifySourceFiles();
                NativeRomanceContext.VerifyMechanicFiles(context);
            }
            else if(RouteJumpRegistry.IsRoute(target.EventId))
                RouteJumpRegistry.Current.Require(target.Build,target.EventId,target.Script,target.Flags.Select(f=>new KeyValuePair<string,int>(f.Name,f.State)),NativeRouteJump.CurrentFlag,NativeRouteJump.CurrentAffinity,NativeRouteJump.CurrentSideMission,NativeRouteJump.DeadlineOpen,NativeRouteJump.CurrentDate,NativeRouteJump.OriginalStepOpen);
            else
            {
                if(target.Flags.Count>0)throw new InvalidOperationException("大事件入口不补旗标");
                MenuEntryRegistry.Current.Require(catalog,target.EventId,target.Script);
                // 独立感情分支从自己的前情脚本进入，不经过这里。
                if(IsNewCharacterOpening==null &&
                   MenuEntryRegistry.Current.DirectDateIssue(target.EventId,NativeRouteJump.CurrentDate) is string missed)
                    throw new MenuExecutionRejectedException(missed);
                var entry=catalog.Events.SingleOrDefault(e=>e.Id==target.EventId);
                if(entry==null || !entry.Scripts.Contains(target.Script,StringComparer.Ordinal))throw new InvalidOperationException("只能选大事件原生任务入口，不能把详情脚本当独立入口");
            }
            if(!EntryStillOpen())throw new InvalidOperationException("当前起点已改变");
            if(target.RomancePremise!=null)NativeRomancePremise.Verify(catalog);
            pendingTarget=target;
        }
        public FrozenOrigin<GameSave,RuntimeAttachment> CaptureOrigin()
        {
            if(!EntryStillOpen())throw new InvalidOperationException("来源在捕获前已变化");
            bool free=IsNewCharacterOpening==null && ActivityStillOpen==null;
            var world=NativeWorld.Capture();var attachments=NativeAttachments.Capture(free);
            ValueGraph.RequireEqual(world,NativeWorld.Capture());NativeAttachments.Verify(attachments,free);
            if(!EntryStillOpen())throw new InvalidOperationException("来源在捕获期间已变化");
            ConfigureNewCharacter?.Invoke(world,attachments);
            OriginWorld=ValueGraph.Copy(world);OriginSlot=attachments.Slot;
            // 见证计数从这份来源快照起算（同一同步调用内，捕获与清零之间无原版追加）。
            LogWitness?.Mark(attachments.StoryLog);
            var sourceKind=free?"FreeStable":IsNewCharacterOpening!=null?"NewCharacterOpening":
                ActivitySource.ToString();
            var origin=new FrozenOrigin<GameSave,RuntimeAttachment>(world,attachments,catalog.Build,sourceKind);
            return origin;
        }
        public IWriteScope ProtectWrites()=>new NativeWriteScope();
        public bool CanReturn=>StableFree() || StableDeathScene() || StableBattleDefeat() || StableTitle();
        public void Load(GameSave copy,RuntimeAttachment attachments,ExecutionTicket ticket,bool returning)
        {
            PendingTicket=ticket;Returning=returning;PendingAttachments=ValueGraph.Copy(attachments);
            OwnedLoad=true;
            try
            {
                LeaveActivity?.Invoke();
                NativeWorld.Load(copy);
                NativeAttachments.Restore(attachments,false);
                NativeFields.Existing<SceneController>().LoadCurrentScene();
            }
            finally{OwnedLoad=false;}
        }
        // 目标与返回附件的应用时点不同；只在目标首指令/返回Free初始化前应用一次。
        internal void ApplyBeforeTarget()=>NativeAttachments.Restore(PendingAttachments,false);
        internal void VerifyScriptResource(Mortal.Story.LuaManager manager,string script)
        {
            if(pendingTarget==null || script!=pendingTarget.Script)throw new InvalidOperationException("首脚本不是选定入口");
            if(pendingTarget.RomanceBranch!=null)
            {NativeRomanceContext.VerifyBeforeScript(NativeRomanceContext.Find(catalog,pendingTarget.RomanceBranch.BranchId),manager);return;}
            if(pendingTarget.RomancePremise!=null)NativeRomancePremise.VerifyLiveCondition(catalog);
            var path=NativeFields.Get<string>(manager,"_scriptPrefix")+"/ChineseTraditional/"+script;
            var asset=UnityEngine.Resources.Load<UnityEngine.TextAsset>(path);
            if(asset==null)throw new InvalidOperationException("原版入口脚本未找到");
            var expected=RouteJumpRegistry.IsRoute(pendingTarget.EventId)?RouteJumpRegistry.Current.Find(pendingTarget.EventId,catalog.Build).ScriptHash:
                catalog.Events.Single(e=>e.Id==pendingTarget.EventId).EntryScriptHashes[script];
            using(var sha=System.Security.Cryptography.SHA256.Create())
                if(!string.Equals(BitConverter.ToString(sha.ComputeHash(System.Text.Encoding.UTF8.GetBytes(asset.text))).Replace("-",""),expected,StringComparison.OrdinalIgnoreCase))throw new InvalidOperationException("实际入口脚本与核定原文不同");
        }
        internal void ApplyBeforeFreeStart()=>NativeAttachments.Restore(PendingAttachments,true);
        // CL-015：首指令前回想记录须与出发时逐项相等（取消/过期/拒绝路径不写回想）；期望世界的 StoryLogs 由期望记录按目标场景规则重算。
        public void VerifyTarget(GameSave expected,RuntimeAttachment attachments)
        {
            var projected=NativeStoryLog.Expect(expected,attachments.StoryLog);
            var actual=NativeWorld.Capture();
            ValueGraph.RequireEqual(projected,actual);
            NativeAttachments.Verify(attachments,false);
            // 使用刚核过的现场。进入剧情几秒后，原版可能已经改过属性或接了下一段。
        }
        public void VerifyReturn(GameSave expected,RuntimeAttachment attachments)
        {
            if(!StableFree())throw new InvalidOperationException("来源场景尚未稳定");
            // 返回时原剧情已交还原版：回想不回滚，只核出发前条目被按序保留。
            var log=NativeAttachments.VerifyHandBack(attachments,true,LogWitness?.Read(attachments.StoryLog));
            ValueGraph.RequireEqual(NativeStoryLog.Expect(expected,log),NativeWorld.Capture());
        }
        internal void ClearPending()
        {
            PendingTicket=null;PendingAttachments=null;pendingTarget=null;Returning=false;
            OriginWorld=null;OriginSlot=null;
        }
    }
}
