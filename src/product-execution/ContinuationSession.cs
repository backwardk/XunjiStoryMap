using System;
namespace Xunji.Execution
{
    public enum ContinuationPhase { Idle,LoadingTarget,FollowingTarget,LoadingSource,WaitingSource,Completed,ExternalLoading,Abandoned,RecoveryRequired,Released }
    public interface IContinuationPort
    {
        string TargetScript {get;}string SourceScript {get;}
        bool Protected {get;}bool CanReturn {get;}
        void Prepare();void AbortPreparation();void LoadTarget();void VerifyTarget();
        void LoadSource();void VerifyBeforeSource();void VerifySourceReady();void Commit();void RevokeForExternalLoad();void ReleaseForExternalLoad();
        // 一去不回：目标已核对后释放保护、丢弃来源材料，之后完全交给原版（v0.38）。
        void ReleaseToNative();
    }
    // Story有限续接独立协调，不扩展原Free合同。原版正常后继期间不发加载/答案。
    public sealed class ContinuationSession
    {
        private readonly IContinuationPort port;
        public ContinuationPhase Phase {get;private set;}
        public long Generation {get;private set;}
        public string Status {get;private set;}="来源续接尚未开始";
        public bool Active=>Phase!=ContinuationPhase.Idle && Phase!=ContinuationPhase.Completed && Phase!=ContinuationPhase.Abandoned && Phase!=ContinuationPhase.Released;
        public ContinuationSession(IContinuationPort value){port=value??throw new ArgumentNullException(nameof(value));}
        public void Begin()
        {
            if(Phase!=ContinuationPhase.Idle)throw new InvalidOperationException("不能重复开始来源续接");
            try{port.Prepare();RequireProtection();Generation++;Phase=ContinuationPhase.LoadingTarget;Status="正在交接到目标";port.LoadTarget();}
            catch(Exception error)
            {
                if(Phase==ContinuationPhase.Idle){try{port.AbortPreparation();}catch{Phase=ContinuationPhase.RecoveryRequired;}}
                else Phase=ContinuationPhase.RecoveryRequired;
                Status="来源交接未通过："+error.Message;throw;
            }
        }
        public bool BeforeScript(long generation,string script)
        {
            if(generation!=Generation || (Phase!=ContinuationPhase.LoadingTarget && Phase!=ContinuationPhase.LoadingSource))return false;
            try
            {
                RequireProtection();
                if(Phase==ContinuationPhase.LoadingTarget)
                {if(script!=port.TargetScript)throw new InvalidOperationException("目标首脚本身份不同");port.VerifyTarget();Phase=ContinuationPhase.FollowingTarget;Status="由原版继续目标选择与后继";}
                else
                {if(script!=port.SourceScript)throw new InvalidOperationException("来源重建脚本身份不同");port.VerifyBeforeSource();Phase=ContinuationPhase.WaitingSource;Status="正在重建并核对原等待";}
                return true;
            }
            catch(Exception error){Fail(error);return false;}
        }
        public void Return()
        {
            if(Phase!=ContinuationPhase.FollowingTarget || !port.CanReturn)throw new InvalidOperationException("目标尚未到原版稳定Free，不中断结算");
            try{RequireProtection();Generation++;Phase=ContinuationPhase.LoadingSource;Status="从封存起点重建原等待";port.LoadSource();}
            catch(Exception error){Fail(error);throw;}
        }
        public bool SourceReady(long generation)
        {
            if(generation!=Generation || Phase!=ContinuationPhase.WaitingSource)return false;
            try{RequireProtection();port.VerifySourceReady();port.Commit();Generation++;Phase=ContinuationPhase.Completed;Status="原等待与完整来源已核对";return true;}
            catch(Exception error){Fail(error);return false;}
        }
        // 只在目标已核对、原版接手后调用；之后不能再返回或重建来源。
        public void Release()
        {
            if(Phase!=ContinuationPhase.FollowingTarget)throw new InvalidOperationException("目标尚未核对，不能交还原版");
            try{RequireProtection();port.ReleaseToNative();Generation++;Phase=ContinuationPhase.Released;Status="已交还原版，之后照原版继续";}
            catch(Exception error){Fail(error);throw;}
        }
        public void Timeout(long generation)
        {if(generation==Generation && (Phase==ContinuationPhase.LoadingTarget || Phase==ContinuationPhase.LoadingSource || Phase==ContinuationPhase.WaitingSource))Fail(new TimeoutException("有限续接超时，来源与保护保留"));}
        public void Fail(Exception error){Phase=ContinuationPhase.RecoveryRequired;Status="来源恢复待处理："+error.Message;}
        public bool BeforeExternalLoad()
        {
            if(!Active)return false;Generation++;
            try{port.RevokeForExternalLoad();Phase=ContinuationPhase.ExternalLoading;Status="主动读档中，旧续接失效";return true;}
            catch(Exception error){Fail(error);throw;}
        }
        public void ExternalLoadFinished(Exception error)
        {
            if(Phase!=ContinuationPhase.ExternalLoading)return;
            if(error!=null){Fail(error);return;}
            try
            {
                port.ReleaseForExternalLoad();if(port.Protected)throw new InvalidOperationException("旧续接保护仍在。");
                Phase=ContinuationPhase.Abandoned;Status="已让原版读档接管，不覆盖新世界";
            }
            catch(Exception failure){Fail(failure);throw;}
        }
        public void DiscardAtTitle()
        {
            if(Phase!=ContinuationPhase.LoadingTarget && Phase!=ContinuationPhase.RecoveryRequired)
                throw new InvalidOperationException("尚不能放下这一局。");
            Generation++;
            try
            {
                RequireProtection();port.RevokeForExternalLoad();port.ReleaseForExternalLoad();
                if(port.Protected)throw new InvalidOperationException("旧续接保护仍在。");
                Phase=ContinuationPhase.Abandoned;Status="已回标题，旧续接作废。";
            }
            catch(Exception error){Fail(error);throw;}
        }
        private void RequireProtection(){if(!port.Protected)throw new InvalidOperationException("来源续接写入保护缺失");}
    }
}
