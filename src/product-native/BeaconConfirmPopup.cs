using System;
using MortalStoryMap.NativeJournal;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Xunji.Product;
namespace Xunji.ProductNative
{
    // CL-008：进入前的确认改为弹出框（用户：要弹出提示框，不要在按钮上改字）。
    // 弹框挡住整页；「确定进入」在弹出后 ConfirmGate.MinGapSeconds 内不算数（防连点）；「取消」或 Esc（经 Back）关闭。
    // 外观沿用册页暗底规则：取到原版大窗精灵就用它，取不到用纯色底；字色随册页配色。
    public sealed partial class NativeBeaconPage
    {
        private const float PopupWidth=1000,PopupHeight=460;
        private RectTransform popup;private float popupOpenedAt;private int popupClosedFrame=-1;
        public bool PopupOpen=>popup!=null;
        private Button popupReturn;
        private void OpenEntryPopup(string title,string premiseLine,Button opener,Action confirmed,string target=null)
        {
            if(popup!=null || disposed)return;
            popup=JournalWidgets.Box(root,"EntryConfirmPopup",new JournalBox(0,0,layout.Width,layout.Height));
            // 回调只属于本次弹框；取消或确认后重开，旧委托不能确认/关闭新弹框。
            var owner=popup;
            popupReturn=opener;
            var blocker=popup.gameObject.AddComponent<Image>();blocker.color=new Color(0,0,0,.5f);blocker.raycastTarget=true;
            var x=(layout.Width-PopupWidth)/2;var y=(layout.Height-PopupHeight)/2;
            // 原版大窗精灵中部带透明度；必须先铺不透明底，不能让核对页文字透进警告框。
            var backing=JournalWidgets.Box(popup,"OpaqueBacking",new JournalBox(x,y,PopupWidth,PopupHeight)).gameObject.AddComponent<Image>();
            backing.color=palette.Dark?new Color(.10f,.09f,.075f,1):SurfaceFallback;backing.raycastTarget=true;
            var window=JournalWidgets.Box(popup,"Window",new JournalBox(x,y,PopupWidth,PopupHeight)).gameObject.AddComponent<Image>();window.raycastTarget=true;
            var frame=InkOverviewEnabled?null:skin[MenuSkinSpec.Frame];
            if(frame==null)window.color=InkOverviewEnabled?InkPaper:SurfaceFallback;else{window.sprite=frame;window.type=Image.Type.Sliced;window.color=Color.white;}
            var box=(RectTransform)window.transform;
            var buttonY=DeparturePanel.Layout(widgets,box,backing,layout.Height,PopupWidth,
                title,target,premiseLine,OneWayWarning,InkOverviewEnabled);
            var confirm=widgets.Button(box,"PopupConfirm",new JournalBox(PopupWidth/2-282,buttonY,258,72),"动身",()=>Guard(()=>
            {
                if(popup==null || popup!=owner || !ConfirmGate.SecondStepAccepted(popupOpenedAt,Time.unscaledTime))return;
                ClosePopup();confirmed();
            }));
            var cancel=widgets.Button(box,"PopupCancel",new JournalBox(PopupWidth/2+24,buttonY,258,72),"取消",()=>CancelEntryPopup(owner));
            // 走原EventSystem的取消事件，不依赖某一种键盘设备轮询；无论焦点在哪个按钮都可取消。
            // 遮罩拦住鼠标，方向导航也必须限制在弹框内。
            confirm.navigation=new Navigation{mode=Navigation.Mode.Explicit,selectOnRight=cancel};
            cancel.navigation=new Navigation{mode=Navigation.Mode.Explicit,selectOnLeft=confirm};
            Action cancelOwned=()=>{if(popup!=null && popup==owner && TakeBookInput())CancelEntryPopup(owner);};
            confirm.gameObject.AddComponent<BeaconPopupCancel>().Cancel=cancelOwned;
            cancel.gameObject.AddComponent<BeaconPopupCancel>().Cancel=cancelOwned;
            popup.SetAsLastSibling();popupOpenedAt=Time.unscaledTime;
            EventSystem.current?.SetSelectedGameObject(cancel.gameObject);
        }
        private void ClosePopup()
        {
            if(popup==null)return;
            var closing=popup;popup=null;popupReturn=null;popupClosedFrame=Time.frameCount;closing.gameObject.SetActive(false);UnityEngine.Object.Destroy(closing.gameObject);
        }
        private void CancelEntryPopup(RectTransform owner)=>Guard(()=>
        {
            if(popup==null || popup!=owner)return;
            var opener=popupReturn;
            ClosePopup();
            if(opener!=null && opener.isActiveAndEnabled && opener.IsInteractable() &&
               inputSystem!=null && EventSystem.current==inputSystem)
                inputSystem.SetSelectedGameObject(opener.gameObject);
        });
        private bool HandlePopupBack()
        {
            if(popup!=null){CancelEntryPopup(popup);return true;}
            // UI取消事件与Keyboard轮询可能在同一帧都到达；第二次不能穿透去取消核对页。
            return popupClosedFrame==Time.frameCount;
        }
    }
    internal sealed class BeaconPopupCancel:MonoBehaviour,ICancelHandler
    {
        internal Action Cancel;
        public void OnCancel(BaseEventData data){Cancel?.Invoke();data.Use();}
    }
}
