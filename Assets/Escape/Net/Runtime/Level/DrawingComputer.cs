using UnityEngine;

namespace Escape.Net
{
    /// <summary>
    /// 场景里能打开画板的电脑：看着它按 E 打开画板（DrawingBoard）。需要一个非 Trigger 的 Collider。
    /// 可限定角色；如果指定了事件，只在该事件进行中可用。
    /// </summary>
    public class DrawingComputer : Interactable
    {
        [Tooltip("只在这个事件进行中可用（留空表示不限）")]
        [SerializeField] GameEvent m_Event;
        [Tooltip("画板旁显示的参考说明（占位）")]
        [TextArea(1, 4)] [SerializeField] string m_Reference = "";

        void Reset()
        {
            m_Prompt = "Open sketchpad";
            m_AllowedRole = RoleFilter.OnlyB;
        }

        public override bool CanInteract(out string reason)
        {
            if (!base.CanInteract(out reason)) return false;
            if (m_Event != null && !m_Event.IsRunning)
            {
                reason = "";
                return false;
            }
            if (DrawingBoard.Instance == null)
            {
                reason = "";
                return false;
            }
            return true;
        }

        public override void Interact()
        {
            if (DrawingBoard.Instance != null) DrawingBoard.Instance.Open(m_Reference);
        }
    }
}
