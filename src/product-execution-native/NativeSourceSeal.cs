using System;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using Mortal.Core;
using Mortal.Story;
using UnityEngine;
using UnityEngine.SceneManagement;
using Xunji.Execution;
using Xunji.Product;
namespace Xunji.ExecutionNative
{
    // 仅为有限来源留存前置材料；不持久化、不改变世界/原输入/全局写入政策。
    internal sealed class NativeSourceSeal
    {
        private readonly BeaconCatalog catalog;
        private readonly SourceTraceBuffer trace=new SourceTraceBuffer();
        private PreScriptOrigin<GameSave,RuntimeAttachment,GlobalSnapshot> origin;
        private CheckpointCountWitness[] checkpoints;
        internal NativeSourceSeal(BeaconCatalog value){catalog=value;}
        internal SourceTraceSnapshot Snapshot()=>trace.Snapshot();
        internal void Invalidate(string reason){origin=null;checkpoints=null;trace.Invalidate(reason);}
        internal void Begin(LuaManager manager,SourceCursor cursor)
        {
            Invalidate("当前脚本没有核定前置封存");
            try
            {
                if(cursor==null || cursor.Script!="ch5_2_1" || !NativeSourceObserver.Owns(manager))return;
                var expected=catalog.Events.Single(e=>e.Id=="sister-marriage").EntryScriptHashes[cursor.Script];
                var asset=Resources.Load<TextAsset>(NativeFields.Get<string>(manager,"_scriptPrefix")+"/ChineseTraditional/"+cursor.Script);
                if(asset==null)throw new InvalidOperationException("来源原文缺失");
                string digest;using(var sha=SHA256.Create())digest=BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(asset.text))).Replace("-","");
                if(!string.Equals(digest,expected,StringComparison.OrdinalIgnoreCase))throw new InvalidOperationException("来源原文摘要不同");
                var world=NativeWorld.Capture();
                if(world.CurrentScene!="Story" || world.CurrentStoryScript!=cursor.Script || world.StartStoryScript!=cursor.Script)
                    throw new InvalidOperationException("来源世界与首脚本身份不一致");
                var frozen=new PreScriptOrigin<GameSave,RuntimeAttachment,GlobalSnapshot>(world,NativeAttachments.Capture(false),NativeWriteScope.Capture());
                var counts=NativeCheckpointWitness.Capture();ValueGraph.RequireEqual(counts,NativeCheckpointWitness.Capture());
                frozen.Verify(NativeWorld.Capture(),NativeAttachments.Capture(false),NativeWriteScope.Capture());
                if(!NativeSourceObserver.Owns(manager) || manager.gameObject.scene.handle!=cursor.SceneHandle || manager.GetInstanceID()!=cursor.LuaOwnerId)
                    throw new InvalidOperationException("封存期间来源拥有者变化");
                trace.Begin(cursor,catalog.Build,digest);
                if(!trace.Snapshot().Sealed)throw new InvalidOperationException("起始身份未封存");
                origin=frozen;checkpoints=counts;
            }
            catch(Exception error){Invalidate("前置封存未通过："+error.GetType().Name+"："+error.Message);}
        }
        internal bool Matches(SourceCursor cursor)=>origin!=null && trace.Matches(cursor);
        internal void Record(SourceCursor cursor,string kind,string key,string result)
        {
            if(!Matches(cursor))return;
            if(!trace.Append(cursor,kind,key,result))origin=null;
        }
        internal PreScriptOrigin<GameSave,RuntimeAttachment,GlobalSnapshot> ReadOrigin(SourceCursor cursor)
        {
            var manager=NativeFields.Existing<LuaManager>();
            if(!Matches(cursor) || SceneManager.GetActiveScene().handle!=cursor.SceneHandle || !NativeSourceObserver.Owns(manager) ||
                manager.GetInstanceID()!=cursor.LuaOwnerId || manager.ScriptName!=cursor.Script)
                throw new InvalidOperationException("没有本场首脚本前封存");
            return origin;
        }
        internal CheckpointCountWitness[] ReadCheckpoints(SourceCursor cursor)
        {ReadOrigin(cursor);if(checkpoints==null)throw new InvalidOperationException("缺少首脚本前计数");return ValueGraph.Copy(checkpoints);}
    }
}
