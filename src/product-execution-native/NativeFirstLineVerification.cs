using System;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using Fungus;
using Mortal.Story;
using UnityEngine;
using Xunji.Execution;
using Xunji.Product;
namespace Xunji.ExecutionNative
{
    internal sealed partial class NativeFirstLineRoundtrip
    {
        private void VerifyResource(LuaManager lua,string script,string eventId)
        {
            if(!NativeSourceObserver.Owns(lua) || lua.ScriptName!=script)throw new InvalidOperationException("当前原文拥有者或脚本不符");
            var text=Resources.Load<TextAsset>(NativeFields.Get<string>(lua,"_scriptPrefix")+"/ChineseTraditional/"+script);
            if(text==null)throw new InvalidOperationException("原文资源不存在");
            using(var hash=SHA256.Create())
                if(!string.Equals(BitConverter.ToString(hash.ComputeHash(Encoding.UTF8.GetBytes(text.text))).Replace("-",""),catalog.Events.Single(e=>e.Id==eventId).EntryScriptHashes[script],StringComparison.OrdinalIgnoreCase))
                    throw new InvalidOperationException("原文摘要已变化");
        }
        public void VerifySourceReady()
        {
            var boundary=connection.Source;
            var rebuilt=routines.Require(boundary.Cursor);
            if(!Origin.ObjectsRetired || boundary.Kind!=(ChoiceMode?SourceBoundaryKind.ChoiceWait:SourceBoundaryKind.DialogueWait) || boundary.Cursor.Script!=SourceScript || boundary.Cursor.TextKey!=SourceText ||
                boundary.Cursor.LuaOwnerId==Origin.Boundary.Cursor.LuaOwnerId || boundary.Cursor.SceneHandle==Origin.Boundary.Cursor.SceneHandle ||
                boundary.Cursor.Generation<=Origin.Boundary.Cursor.Generation || (!ChoiceMode && replayTextCount!=1) || ReferenceEquals(rebuilt.Environment.Interpreter,Origin.Interpreter))
                throw new InvalidOperationException("没有重建新的首句等待，或旧拥有者仍在");
            if(ChoiceMode)
            {
                var pending=choices.Require(boundary);
                if(!ChoiceReplay.Complete || Origin.Choice.Lease.Consumed || !Origin.Choice.Lease.Revoked || boundary.ChoiceOwnerId==Origin.Boundary.ChoiceOwnerId ||
                    !Origin.Choice.Keys.SequenceEqual(pending.Keys) || !pending.Keys.SequenceEqual(new[]{"O_5_2_1_001","O_5_2_1_002"}))
                    throw new InvalidOperationException("原选择回调/完整前缀或新选项未核对");
                RebuiltChoice=pending;
            }
            ValueGraph.RequireEqual(Origin.AtWait.WorldCopy(),NativeWorld.Capture());
            if(ChoiceMode)NativeChoiceFocus.Restore(Origin.Witness,boundary);
            ValueGraph.RequireEqual(Origin.Witness,NativeStoryWitness.Capture(boundary));
            var expected=Origin.AtWait.AttachmentCopy();
            // 重建舞台可能消费Unity随机。先核对全部其他附件，再恢复离开时的随机续点，不重复消费来源随机。
            SourceBeforeRandomRestore=NativeAttachments.Capture(false);
            ValueGraph.RequireEqual(expected,SourceBeforeRandomRestore,"UnityRandomJson");
            UnityEngine.Random.state=JsonUtility.FromJson<UnityEngine.Random.State>(expected.UnityRandomJson);
            NativeAttachments.Verify(expected,false);writes.VerifyUnchanged();
        }
    }
}
