using System;
using System.Linq;
using Fungus;
using UnityEngine.EventSystems;
using Xunji.Product;
namespace Xunji.ExecutionNative
{
    // 只重建已核对原选项的焦点，不点击、不提交答案、不改原旗标或可用性。
    internal static class NativeChoiceFocus
    {
        internal static void Restore(StoryWaitWitness expected,SourceBoundarySnapshot boundary)
        {
            if(boundary.Kind!=SourceBoundaryKind.ChoiceWait || expected.Options.Length!=2 || expected.SelectedOption< -1 || expected.SelectedOption>=2)
                throw new InvalidOperationException("原选择焦点材料不属于有限合同");
            var menu=MenuDialog.ActiveMenuDialog;var input=EventSystem.current;
            if(menu==null || input==null || !input.isActiveAndEnabled || menu.gameObject.scene.handle!=boundary.Cursor.SceneHandle)
                throw new InvalidOperationException("原选择焦点没有当前拥有者");
            var buttons=menu.CachedButtons.Where(b=>b!=null && b.gameObject.activeInHierarchy).ToArray();
            if(buttons.Length!=2 || !buttons.Select(b=>{var text=new TextAdapter();text.InitFromGameObject(b.gameObject,true);return text.Text;}).SequenceEqual(expected.Options.Select(o=>o.Key)))
                throw new InvalidOperationException("新选项与原焦点材料不符");
            if(expected.SelectedOption>=0)
            {
                var button=buttons[expected.SelectedOption];if(!button.IsInteractable())throw new InvalidOperationException("原焦点选项当前不可用");
                if(input.currentSelectedGameObject!=button.gameObject)input.SetSelectedGameObject(button.gameObject);
            }
            else if(buttons.Any(b=>b.gameObject==input.currentSelectedGameObject))input.SetSelectedGameObject(null);
        }
    }
}
