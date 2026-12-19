using System;
using System.IO;
namespace Xunji.Execution
{
    // 原版后继只观察，不替它调用结算、选项、SetNextScript 或脚本重播。
    public sealed class ExecutionSession<TWorld,TAttachment> where TWorld:class where TAttachment:class
    {
        private readonly IExecutionPort<TWorld,TAttachment> port;
        private FrozenOrigin<TWorld,TAttachment> origin;
        private IWriteScope writes;
        private EntryTarget target;
        private Guid session;private long generation;
        public ExecutionPhase Phase {get;private set;}=ExecutionPhase.Idle;
        public string Status {get;private set;}="尚未进入事件";
        public string LastNativeScene {get;private set;}="";
        public bool Protected=>writes?.Protected==true;
        public ExecutionTicket Ticket=>new ExecutionTicket(session,generation);
        public ExecutionSession(IExecutionPort<TWorld,TAttachment> adapter){port=adapter??throw new ArgumentNullException(nameof(adapter));}
        public bool Current(ExecutionTicket ticket)=>ticket!=null && ticket.Session==session && ticket.Generation==generation && origin!=null;
        public ExecutionTicket Begin(EntryTarget requested)
        {
            if(Phase!=ExecutionPhase.Idle)throw new InvalidOperationException("已有体验或恢复未完成");
            Phase=ExecutionPhase.Preparing;
            try
            {
                port.ValidateEntry(requested);var captured=port.CaptureOrigin();
                var load=captured.TargetCopy(requested);var attachments=captured.TargetAttachmentCopy(requested);
                var protection=port.ProtectWrites();
                // ProtectWrites 必须原子取得保护，抛错时自行清理尚未提交的补丁。
                writes=protection;
                if(writes==null || !writes.Protected)throw new InvalidDataException("写入保护未建立");
                origin=captured;target=requested;session=Guid.NewGuid();generation++;
                Phase=ExecutionPhase.LoadingTarget;Status="正在以当前人物和世界进入事件";
                port.Load(load,attachments,Ticket,false);return Ticket;
            }
            catch(Exception error)
            {
                if(origin==null)
                {
                    try{writes?.VerifyUnchanged();writes?.Release();writes=null;Phase=ExecutionPhase.Idle;}
                    catch{Phase=ExecutionPhase.RecoveryRequired;}
                    Status="进入前检查失败："+error.Message;
                }
                else Fail(error);
                throw;
            }
        }
        // 必须在目标第一条剧情指令之前调用；验证后由原版继续执行。
        public bool BeforeTargetScript(ExecutionTicket ticket,string script)
        {
            if(!Current(ticket) || Phase!=ExecutionPhase.LoadingTarget)return false;
            try
            {
                if(script!=target.Script)throw new InvalidDataException("目标脚本身份变化");
                RequireProtection();port.VerifyTarget(origin.TargetCopy(target),origin.TargetAttachmentCopy(target));
                Phase=ExecutionPhase.FollowingNative;Status="事件已接入，选择和后继由原版继续";return true;
            }
            catch(Exception error){Fail(error);return false;}
        }
        public void NativeSceneObserved(ExecutionTicket ticket,string scene)
        {
            if(!Current(ticket) || Phase!=ExecutionPhase.FollowingNative)return;
            try{RequireProtection();LastNativeScene=scene??"";Status="原版后继："+LastNativeScene;}
            catch(Exception error){Fail(error);}
        }
        public ExecutionTicket Return()
        {
            if(origin==null || !(Phase==ExecutionPhase.FollowingNative || Phase==ExecutionPhase.RecoveryRequired))throw new InvalidOperationException("当前没有可返回来源");
            if(!port.CanReturn)throw new InvalidOperationException("请等待原版操作和过场完成；不强行中断结算");
            try
            {
                RequireProtection();generation++;Phase=ExecutionPhase.Returning;Status="正在返回原路线，核对完整状态";
                port.Load(origin.WorldCopy(),origin.AttachmentCopy(),Ticket,true);return Ticket;
            }
            catch(Exception error){Fail(error);throw;}
        }
        public bool ReturnReady(ExecutionTicket ticket)
        {
            if(!Current(ticket) || Phase!=ExecutionPhase.Returning)return false;
            try
            {
                RequireProtection();port.VerifyReturn(origin.WorldCopy(),origin.AttachmentCopy());writes.VerifyUnchanged();
                writes.Release();writes=null;origin=null;target=null;generation++;Phase=ExecutionPhase.Idle;
                Status="已核对并返回原路线";return true;
            }
            catch(Exception error){Fail(error);return false;}
        }
        // 一去不回（v0.38）：目标首脚本已核对、原版接手后，核对全局未被污染再释放保护、丢弃来源，回到空闲。
        public void Release(ExecutionTicket ticket)
        {
            if(!Current(ticket) || Phase!=ExecutionPhase.FollowingNative)throw new InvalidOperationException("目标尚未核对，不能交还原版");
            try
            {
                RequireProtection();writes.VerifyUnchanged();writes.Release();writes=null;origin=null;target=null;generation++;
                Phase=ExecutionPhase.Idle;Status="已交还原版，之后照原版继续";
            }
            catch(Exception error){Fail(error);throw;}
        }
        public void Timeout(ExecutionTicket ticket)
        {if(Current(ticket) && (Phase==ExecutionPhase.LoadingTarget || Phase==ExecutionPhase.Returning))Fail(new TimeoutException("加载超时，来源与保护继续保留"));}
        public void NativeFailed(ExecutionTicket ticket,Exception error)
        {if(Current(ticket) && error!=null)Fail(error);}
        // 文件读取/解析成功后、实际换世界之前调用；失败的读档尝试不能提前撤保护。
        public bool BeforeExternalLoad()
        {
            if(origin==null && writes==null)return false;
            generation++;
            try{writes?.VerifyUnchanged();origin=null;target=null;Phase=ExecutionPhase.ExternalLoading;Status="主动读档中，旧回调已失效，写入保护暂留";return true;}
            catch(Exception error){Fail(error);throw;}
        }
        // 保留来源的核对宿主仍以 Invalidated 收尾。玩家读档连同回想记录都成功后，
        // 只开放下一次新请求，上一趟的来源和回调不会重新生效。
        public void ExternalLoadFinished(Exception error=null)=>ExternalLoadFinished(error,false);
        public void ExternalLoadFinished(Exception error,bool allowNext)
        {
            if(Phase!=ExecutionPhase.ExternalLoading)return;
            if(error!=null){Fail(error);return;}
            try
            {
                writes?.VerifyUnchanged();writes?.Release();
                if(Protected)throw new InvalidOperationException("旧存档保护仍在。");
                writes=null;LastNativeScene="";
                Phase=allowNext?ExecutionPhase.Idle:ExecutionPhase.Invalidated;
                Status="主动读档完成，旧体验已失效";
            }
            catch(Exception failure){Fail(failure);throw;}
        }
        // 已退出原场景，玩家在稳定的标题页重新选槽。只核销尚未接通的旧目标。
        // 正在读档或保护异常时不能把标题当成成功的读档。
        public void DiscardAtTitle()
        {
            if(Phase!=ExecutionPhase.LoadingTarget && Phase!=ExecutionPhase.RecoveryRequired)
                throw new InvalidOperationException("尚不能放下这一局。");
            generation++;
            try
            {
                RequireProtection();writes.VerifyUnchanged();writes.Release();
                if(Protected)throw new InvalidOperationException("旧存档保护仍在。");
                origin=null;target=null;writes=null;LastNativeScene="";Phase=ExecutionPhase.Idle;
                Status="已回标题，旧请求作废。";
            }
            catch(Exception error){Fail(error);throw;}
        }
        private void RequireProtection(){if(!Protected)throw new InvalidOperationException("会话写入保护丢失");}
        private void Fail(Exception error){Phase=ExecutionPhase.RecoveryRequired;Status="恢复待处理："+error.Message;}
    }
}
