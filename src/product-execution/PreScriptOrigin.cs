using System;
namespace Xunji.Execution
{
    // 起点世界与离开时世界分开持有；该数据容器没有加载、推进或授予恢复许可的能力。
    public sealed class PreScriptOrigin<TWorld,TAttachment,TGlobal>
        where TWorld:class where TAttachment:class where TGlobal:class
    {
        private readonly TWorld world;private readonly TAttachment attachments;private readonly TGlobal global;
        public PreScriptOrigin(TWorld current,TAttachment runtime,TGlobal universe)
        {
            if(current==null || runtime==null || universe==null)throw new ArgumentException("首脚本前来源缺少数据层");
            world=ValueGraph.Copy(current);attachments=ValueGraph.Copy(runtime);global=ValueGraph.Copy(universe);
            Verify(current,runtime,universe);
        }
        public TWorld WorldCopy()=>ValueGraph.Copy(world);
        public TAttachment AttachmentCopy()=>ValueGraph.Copy(attachments);
        public TGlobal GlobalCopy()=>ValueGraph.Copy(global);
        public void Verify(TWorld current,TAttachment runtime,TGlobal universe)
        {ValueGraph.RequireEqual(world,current);ValueGraph.RequireEqual(attachments,runtime);ValueGraph.RequireEqual(global,universe);}
    }
}
