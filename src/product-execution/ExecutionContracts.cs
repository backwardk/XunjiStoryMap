using System;
using System.Collections;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
namespace Xunji.Execution
{
    public enum ExecutionPhase { Idle,Preparing,LoadingTarget,FollowingNative,Returning,ExternalLoading,RecoveryRequired,Invalidated }
    public sealed class ExecutionTicket
    {
        public readonly Guid Session;public readonly long Generation;
        internal ExecutionTicket(Guid session,long generation){Session=session;Generation=generation;}
    }
    public sealed class FlagPreset
    {
        public readonly string Name;public readonly int State;
        public FlagPreset(string name,int state)
        {
            if(string.IsNullOrEmpty(name) || name.Length>128 || name.Any(c=>!(c>='a'&&c<='z'||c>='A'&&c<='Z'||c>='0'&&c<='9'||c=='_'||c=='-')))throw new ArgumentException("要补的旗标名无效");
            Name=name;State=state;
        }
    }
    public sealed class EntryTarget
    {
        public readonly string EventId,Script,Build;
        // 进入前补到体验副本上的旗标；返回时随整份来源世界一起换回。
        public readonly IReadOnlyList<FlagPreset> Flags;
        public readonly RomancePremiseChange RomancePremise;
        public readonly RomanceBranchPayload RomanceBranch;
        public EntryTarget(string eventId,string script,string build,IEnumerable<FlagPreset> flags=null,RomancePremiseChange romancePremise=null,RomanceBranchPayload romanceBranch=null)
        {
            if(string.IsNullOrWhiteSpace(eventId) || string.IsNullOrWhiteSpace(build) || string.IsNullOrEmpty(script) || script.Length>128 ||
                script.Any(c=>!(c>='a'&&c<='z'||c>='A'&&c<='Z'||c>='0'&&c<='9'||c=='_')))throw new ArgumentException("事件入口身份无效");
            var presets=(flags??Enumerable.Empty<FlagPreset>()).ToArray();
            if(presets.Length>64 || presets.Any(f=>f==null) || presets.Select(f=>f.Name).Distinct(StringComparer.Ordinal).Count()!=presets.Length)throw new ArgumentException("要补的旗标无效或重复");
            EventId=eventId;Script=script;Build=build;Flags=new ReadOnlyCollection<FlagPreset>(presets);
            RomancePremise=romancePremise;RomancePremise?.RequireTarget(this);
            RomanceBranch=romanceBranch;RomanceBranch?.RequireTarget(this);
        }
    }
    public sealed class FrozenOrigin<TWorld,TAttachment> where TWorld:class where TAttachment:class
    {
        private readonly TWorld world;private readonly TAttachment attachments;
        public readonly string Build,Continuation;
        public FrozenOrigin(TWorld current,TAttachment runtime,string build,string continuation)
        {
            if(current==null || runtime==null || string.IsNullOrEmpty(build) || (continuation!="FreeStable" && continuation!="NewCharacterOpening" && continuation!="KongtongActivity" && continuation!="FourthBrotherShop" && continuation!="TangmenRoom" && continuation!="JianglingActivity"))throw new InvalidDataException("四层来源合同不完整或来源粒度不支持");
            world=ValueGraph.Copy(current);attachments=ValueGraph.Copy(runtime);Build=build;Continuation=continuation;
            ValueGraph.RequireEqual(current,world);ValueGraph.RequireEqual(runtime,attachments);
        }
        public TWorld WorldCopy()=>ValueGraph.Copy(world);
        public TAttachment AttachmentCopy()=>ValueGraph.Copy(attachments);
        public TWorld TargetCopy(EntryTarget target)
        {
            var copy=TargetAnchorsAndFlags(target);
            if(target.RomancePremise!=null)copy=target.RomancePremise.ApplyWorld(copy);
            return target.RomanceBranch==null?copy:target.RomanceBranch.ApplyWorld(copy);
        }
        public TAttachment TargetAttachmentCopy(EntryTarget target)
        {
            if(target==null || target.Build!=Build)throw new InvalidDataException("目标和附件构建不同");
            var copy=AttachmentCopy();if(target.RomancePremise!=null)copy=target.RomancePremise.ApplyAttachments(copy);
            return target.RomanceBranch==null?copy:target.RomanceBranch.ApplyAttachments(copy);
        }
        private TWorld TargetAnchorsAndFlags(EntryTarget target)
        {
            if(target.Build!=Build)throw new InvalidDataException("目标和来源构建不同");
            var copy=WorldCopy();
            foreach(var name in new[]{"CurrentScene","CurrentStoryScript","StartStoryScript"})
            {
                var field=typeof(TWorld).GetField(name);
                if(field==null || field.FieldType!=typeof(string))throw new InvalidDataException("执行锚点失配："+name);
                field.SetValue(copy,name=="CurrentScene"?"Story":target.Script);
            }
            if(target.Flags.Count==0){ValueGraph.RequireEqual(world,copy,"CurrentScene","CurrentStoryScript","StartStoryScript");return copy;}
            var flags=FlagList(copy);
            foreach(var preset in target.Flags)
            {
                var found=flags.Cast<object>().Where(item=>FlagName(item)==preset.Name).ToArray();
                if(found.Length!=1)throw new InvalidDataException("要补的旗标在存档里找不到或不唯一："+preset.Name);
                found[0].GetType().GetField("State").SetValue(found[0],preset.State);
            }
            ValueGraph.RequireEqual(world,copy,"CurrentScene","CurrentStoryScript","StartStoryScript","EventFlags");
            RequireOnlyPresets(FlagList(world),flags,target.Flags);return copy;
        }
        // 旗标表只允许改登记的那几项的 State；顺序、名称、其他项和其他字段都必须和来源一样。
        private static IList FlagList(TWorld value)
        {
            var field=typeof(TWorld).GetField("EventFlags");
            if(field==null || !(field.GetValue(value) is IList list))throw new InvalidDataException("执行锚点失配：EventFlags");
            var item=field.FieldType.IsGenericType?field.FieldType.GetGenericArguments()[0]:null;
            if(item==null || item.GetField("Name")?.FieldType!=typeof(string) || item.GetField("State")?.FieldType!=typeof(int))throw new InvalidDataException("执行锚点失配：EventFlags 项");
            return list;
        }
        private static string FlagName(object item)=>(string)item?.GetType().GetField("Name").GetValue(item);
        private static void RequireOnlyPresets(IList before,IList after,IReadOnlyList<FlagPreset> presets)
        {
            if(before.Count!=after.Count)throw new InvalidDataException("状态不一致：$.EventFlags.Count");
            for(var i=0;i<before.Count;i++)
            {
                var diff=ValueGraph.Difference(before[i],after[i],"State");
                if(diff!=null)throw new InvalidDataException("状态不一致：$.EventFlags["+i+"]"+diff.Substring(1));
                var preset=presets.SingleOrDefault(p=>p.Name==FlagName(after[i]));
                var expected=preset!=null?preset.State:(int)before[i].GetType().GetField("State").GetValue(before[i]);
                if((int)after[i].GetType().GetField("State").GetValue(after[i])!=expected)throw new InvalidDataException("状态不一致：$.EventFlags["+i+"].State");
            }
        }
    }
    public interface IWriteScope
    {
        bool Protected {get;}
        // 成功恢复或主动读档前必须验证全局未被污染；不能只是 Dispose 后认为成功。
        void VerifyUnchanged();
        void Release();
    }
    public interface IExecutionPort<TWorld,TAttachment> where TWorld:class where TAttachment:class
    {
        void ValidateEntry(EntryTarget target);
        FrozenOrigin<TWorld,TAttachment> CaptureOrigin();
        IWriteScope ProtectWrites();
        void Load(TWorld copy,TAttachment attachments,ExecutionTicket ticket,bool returning);
        void VerifyTarget(TWorld expected,TAttachment attachments);
        bool CanReturn {get;}
        void VerifyReturn(TWorld expected,TAttachment attachments);
    }
}
