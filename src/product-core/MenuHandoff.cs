using System;
namespace Xunji.Product
{
    public enum MenuHandoffStep { Waiting,ResumeMenu,Execute,Cancelled }
    // 菜单交接只消费一次；状态机不调用原版按钮、捕获世界或操作时间。
    public sealed class MenuHandoff
    {
        private readonly MenuPageContext owner;
        private readonly int frame;
        private readonly float deadline;
        private bool resumed;
        public readonly string EventId;public readonly bool Returning;
        public bool Finished {get;private set;}
        public string Issue {get;private set;}
        public MenuHandoff(MenuPageContext source,string id,bool returning,int releaseFrame,float now)
        {
            if(source==null || !source.CanBrowse || float.IsNaN(now) || float.IsInfinity(now))throw new ArgumentException("菜单还未就绪，请重新打开后再试。");
            owner=source;EventId=id;Returning=returning;frame=releaseFrame;deadline=now+3;
        }
        public MenuHandoffStep Step(MenuPageContext current,int currentFrame,float now,bool ready,string issue=null)
        {
            if(Finished)return MenuHandoffStep.Waiting;
            if(current==null || !owner.SameOwner(current) || current.SubpanelOpen || float.IsNaN(now) || float.IsInfinity(now) || now>deadline)
                return Cancel("菜单已经变了，这次先不动身。重新打开册页后再试。");
            if(currentFrame<=frame)return MenuHandoffStep.Waiting;
            if(!resumed)
            {
                if(!current.CanBrowse)return Cancel("原菜单还没准备好，这次先不动身。");
                resumed=true;return MenuHandoffStep.ResumeMenu;
            }
            // 原菜单已放开后执行端确认来源失效，不再空等期限。
            if(!ready)return issue!=null?Cancel(issue):MenuHandoffStep.Waiting;
            Finished=true;return MenuHandoffStep.Execute;
        }
        private MenuHandoffStep Cancel(string issue){Finished=true;Issue=issue;return MenuHandoffStep.Cancelled;}
    }
}
