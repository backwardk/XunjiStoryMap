using System;
using Fungus;
using Mortal.Core;
using Mortal.Story;
using Xunji.Execution;
using Xunji.Product;
namespace Xunji.ExecutionNative
{
    internal sealed class NativeFirstLineOrigin
    {
        internal readonly PreScriptOrigin<GameSave,RuntimeAttachment,GlobalSnapshot> BeforeScript,AtWait;
        internal readonly StoryWaitWitness Witness;internal readonly SourceBoundarySnapshot Boundary;
        internal readonly SourceTraceSnapshot Trace;internal readonly NativeRoutineOwner Owner;
        internal readonly LuaManager Lua;internal readonly SayDialog Dialog;internal readonly Writer Writer;
        internal readonly object Interpreter;
        internal readonly NativeChoiceOwner Choice;
        internal readonly CheckpointCountWitness[] BeforeCheckpoints;
        internal NativeFirstLineOrigin(NativeExecutionConnection connection,NativeRoutineOwner owner,NativeChoiceCallbacks choices=null)
        {
            Boundary=connection.Source;Trace=connection.SourceTrace;
            if(choices==null?!FirstLineContract.Matches(Trace,Boundary):!PendingChoiceContract.Matches(Trace,Boundary))throw new InvalidOperationException("来源不属于有前置封存的有限首句/未答选择合同");
            if(choices!=null)Choice=choices.Require(Boundary);
            BeforeScript=connection.ReadSourceOrigin();Owner=owner;
            BeforeCheckpoints=connection.ReadSourceCheckpoints();
            var world=NativeWorld.Capture();var attachments=NativeAttachments.Capture(false);var global=NativeWriteScope.Capture();
            AtWait=new PreScriptOrigin<GameSave,RuntimeAttachment,GlobalSnapshot>(world,attachments,global);
            Witness=NativeStoryWitness.Capture(Boundary);
            if(Choice!=null)NativeCheckpointWitness.VerifyFinitePrefix(BeforeCheckpoints,Witness.Checkpoints);
            if(Witness.SaveAllowed || (Choice==null?!Witness.Waiting:Witness.Waiting || Witness.Writing) || Witness.StoryPaused || Witness.MenuOpen || Witness.Auto || Witness.Skip || Witness.TimeScale!=1 ||
                (Choice==null && Witness.PendingNextLine) || Witness.DialogClicked || Witness.WriterInput)
                throw new InvalidOperationException("首句输入/暂停/锁档不属于有限合同");
            // 首句前无世界玩法效果。起点和离开世界若不同，不能把未核清的初始化差异忽略掉。
            if(Choice==null)ValueGraph.RequireEqual(BeforeScript.WorldCopy(),world);else NativePendingWorld.VerifyPrefix(BeforeScript.WorldCopy(),world);
            AtWait.Verify(NativeWorld.Capture(),NativeAttachments.Capture(false),NativeWriteScope.Capture());
            if(!Boundary.SameWaitingPoint(connection.Source))throw new InvalidOperationException("封存期间来源已推进");
            Lua=NativeFields.Existing<LuaManager>();Dialog=SayDialog.ActiveSayDialog;Writer=Dialog.GetComponent<Writer>();Interpreter=owner.Environment.Interpreter;
        }
        internal bool ObjectsRetired=>Lua==null && Owner.Environment==null && Dialog==null && Writer==null && (Choice==null || Choice.Menu==null);
    }
}
