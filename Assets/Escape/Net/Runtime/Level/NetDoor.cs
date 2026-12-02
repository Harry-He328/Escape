using UnityEngine;
using UnityEngine.Events;

namespace Escape.Net
{
    /// <summary>
    /// 可由主机统一打开的门。出口门的 id 为 "exit"（两人对上出口按钮后自动打开）。
    /// 占位实现：打开时关闭碰撞和显示。正式表现可以挂在 onOpened 上，或继承后重写 Open。
    /// </summary>
    public class NetDoor : MonoBehaviour
    {
        [SerializeField] string m_DoorId = ExitSync.ExitDoorId;
        [SerializeField] bool m_HideWhenOpened = true;
        public UnityEvent onOpened;

        public string DoorId => m_DoorId;
        public bool IsOpen { get; private set; }

        public virtual void Open()
        {
            if (IsOpen) return;
            IsOpen = true;
            foreach (var c in GetComponentsInChildren<Collider>()) c.enabled = false;
            if (m_HideWhenOpened)
                foreach (var r in GetComponentsInChildren<Renderer>()) r.enabled = false;
            onOpened?.Invoke();
        }
    }
}
