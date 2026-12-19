using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using MortalStoryMap.NativeJournal;
using System.Collections.Generic;
using UnityEngine.EventSystems;
using UnityEngine.UI;
namespace Xunji.ProductNative
{
    internal sealed class BeaconLifetime:MonoBehaviour
    {
        internal NativeBeaconPage Owner;
        private int handledFrame=-1;
        private InputAction wheel;
        private int wheelFrame=-1;
        private Vector2 wheelDelta,wheelPoint;
        private void OnEnable()
        {
            // 观察当前原版菜单实际绑定的滚轮。不改绑定、不启停动作，也不读取桌面光标。
            var ui=EventSystem.current?.currentInputModule as InputSystemUIInputModule;
            wheel=ui?.scrollWheel?.action;
            if(wheel!=null)wheel.performed+=Wheel;
        }
        private void Wheel(InputAction.CallbackContext context)
        {
            if(!(context.control?.device is Mouse mouse) || mouse.leftButton.isPressed)return;
            var delta=context.ReadValue<Vector2>();
            if(delta.sqrMagnitude==0)return;
            wheelDelta=delta;
            wheelPoint=mouse.position.ReadValue();
            wheelFrame=Time.frameCount;
        }

        private void LateUpdate()
        {
            // 切回鼠标的第一格可能有动作而无 pointerEnter。等原版 EventSystem 处理完，
            // 只对该帧未收到滚轮、且真实第一命中仍属于本册的列表补投一次。
            if(wheelFrame!=Time.frameCount || JournalScroll.WheelFrame==wheelFrame || Owner==null ||
                wheel==null || !wheel.enabled || Cursor.lockState==CursorLockMode.Locked)return;
            var system=EventSystem.current;
            if(system==null || !(system.currentInputModule is InputSystemUIInputModule ui) ||
               !ui.isActiveAndEnabled || ui.scrollWheel?.action!=wheel)return;
            // Build 27412509 的 InputSystemUIInputModule.OnScrollCallback 使用相同系数。
            var data=new PointerEventData(system){position=wheelPoint,scrollDelta=wheelDelta*.05f};
            var hits=new List<RaycastResult>();
            system.RaycastAll(data,hits);
            if(hits.Count==0 || hits[0].gameObject==null || !hits[0].gameObject.transform.IsChildOf(transform))return;
            var target=ExecuteEvents.GetEventHandler<IScrollHandler>(hits[0].gameObject);
            var list=target==null?null:target.GetComponent<JournalScroll>();
            if(list==null || !list.isActiveAndEnabled || !list.transform.IsChildOf(transform))return;
            data.pointerCurrentRaycast=hits[0];
            list.OnScroll(data);
        }
        private void Update()
        {
            Owner?.CheckHost();
            if(Keyboard.current!=null && Keyboard.current.escapeKey.wasPressedThisFrame)Cancel();
        }
        internal void Cancel()
        {
            // 取消动作与 Esc 轮询可能同帧抵达，不能让第二次返回穿透到下一层。
            if(handledFrame==Time.frameCount || Owner==null)return;
            handledFrame=Time.frameCount;
            var selected=EventSystem.current?.currentSelectedGameObject;
            if(selected!=null && selected.transform.IsChildOf(transform) &&
               selected.TryGetComponent<InputField>(out var field) && field.isFocused && !Owner.PopupOpen)
            {field.DeactivateInputField();return;}
            Owner.Back();
        }
        private void OnDisable()
        {
            if(wheel!=null)wheel.performed-=Wheel;
            wheel=null;wheelFrame=-1;
            Owner?.Dispose();
        }
        private void OnDestroy()=>Owner?.Dispose();
    }

    // 只接本册页内当前控件的原版取消事件，不监听全局手柄按键。
    internal sealed class BeaconBackTarget:MonoBehaviour,ICancelHandler
    {
        public void OnCancel(BaseEventData data)
        {
            if(data.used || !isActiveAndEnabled || EventSystem.current?.currentSelectedGameObject!=gameObject)return;
            var lifetime=GetComponentInParent<BeaconLifetime>();
            if(lifetime==null || !lifetime.isActiveAndEnabled)return;
            data.Use();
            lifetime.Cancel();
        }
    }
}
