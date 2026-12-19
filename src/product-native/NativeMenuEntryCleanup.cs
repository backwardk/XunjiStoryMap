using MortalStoryMap;
using UnityEngine;
using UnityEngine.UI;
using Xunji.Product;
namespace Xunji.ProductNative
{
    public sealed partial class NativeMenuEntry
    {
        private readonly RetryableCleanup cleanup=new RetryableCleanup();
        private bool layoutPending;
        // 可重复调用：按钮和行距互不影响，失败的那项下次继续。
        public void Dispose()
        {
            disposed=true;
            if(!cleanup.Closed)
            {
                cleanup.Add("入口按钮",()=>{if(button!=null){button.onClick.RemoveAllListeners();button.gameObject.SetActive(false);UnityEngine.Object.Destroy(button.gameObject);}});
                cleanup.Add("菜单行距",RestoreSpacing);
                cleanup.Add("菜单方向",DisconnectRow);
            }
            cleanup.Dispose();
        }
        // 写回和重建布局分开记：写回后 MayRestore 不再成立，重试不能靠它判断。行距已被外部改动时不写回。
        private void RestoreSpacing()
        {
            if(changedSpacing)
            {
                if(rowGroup!=null && MenuRowFit.MayRestore(rowGroup.spacing,ownedSpacing)){rowGroup.spacing=baselineSpacing;layoutPending=true;}
                changedSpacing=false;
            }
            if(!layoutPending)return;
            LayoutRebuilder.MarkLayoutForRebuild(parent);layoutPending=false;
        }
    }
}
