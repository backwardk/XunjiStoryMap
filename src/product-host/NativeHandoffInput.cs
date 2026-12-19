using System;
using System.Reflection;
using Mortal.Core;
using UnityEngine;
using UnityEngine.SceneManagement;
namespace Xunji.ProductHost
{
    // 只持有已确认交接的短时输入；不写原旗标、不点击原题，也不长期锁住新场景。
    // CL-004：Free 来源也持有；提交执行后继续持有到旧场景卸载（目标场景接管），最多 HoldSeconds，防止加载期间连点原版按钮/菜单/对白。
    internal sealed class NativeHandoffInput:IDisposable
    {
        private static NativeHandoffInput current;private static bool resuming;
        private static int releasedFrame=-1,releasedScene;
        private readonly int scene;private bool disposed,untilSceneChange;private float deadline;
        internal const float HoldSeconds=30;
        internal static bool Held
        {
            get
            {
                var held=current;if(held==null)return false;
                if(held.untilSceneChange && (SceneManager.GetActiveScene().handle!=held.scene || Time.unscaledTime>held.deadline)){held.Dispose();return false;}
                return true;
            }
        }
        // 执行已提交：不再由交接对象释放，改为旧场景卸载或超时自动放开。
        internal void HoldUntilSceneChange(){if(disposed)return;untilSceneChange=true;deadline=Time.unscaledTime+HoldSeconds;}
        internal static bool Blocks=>Held || Time.frameCount==releasedFrame && SceneManager.GetActiveScene().handle==releasedScene;
        internal NativeHandoffInput(){if(current!=null)throw new InvalidOperationException("已有剧情交接输入守卫");scene=SceneManager.GetActiveScene().handle;current=this;}
        internal static bool Allows(MethodBase method)=>resuming && method.DeclaringType==typeof(MenuPanel) && method.Name=="ContinueButtonClick";
        internal static void Resume(Action action){if(resuming)throw new InvalidOperationException("不能重复释放原菜单");resuming=true;try{action();}finally{resuming=false;}}
        public void Dispose(){if(disposed)return;disposed=true;if(current==this)current=null;releasedScene=scene;releasedFrame=Time.frameCount;}
    }
}
