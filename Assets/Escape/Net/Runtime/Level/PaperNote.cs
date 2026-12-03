using UnityEngine;
using UnityEngine.InputSystem;

namespace Escape.Net
{
    /// <summary>
    /// 白纸：看着它按 E 查看，再按 E 或 Esc 关闭。内容先空着（引子，后续填具体内容）。
    /// 需要一个非 Trigger 的 Collider。
    /// </summary>
    public class PaperNote : Interactable
    {
        [TextArea(2, 8)] [SerializeField] string m_Content = "";
        [Tooltip("只在这个事件进行中可用（留空表示不限）")]
        [SerializeField] GameEvent m_Event;
        [Tooltip("第一次查看时触发（可留空），例如看完通知后更新任务")]
        [SerializeField] LevelTrigger m_OnRead;

        bool m_Open;
        bool m_Read;
        int m_OpenedFrame;

        void Reset()
        {
            m_Prompt = "Read";
        }

        public override bool CanInteract(out string reason)
        {
            if (!base.CanInteract(out reason)) return false;
            if (m_Event != null && !m_Event.IsRunning)
            {
                reason = "";
                return false;
            }
            return true;
        }

        public override void Interact()
        {
            if (m_Open) return;
            m_Open = true;
            m_OpenedFrame = Time.frameCount;
            FirstPersonController.InputBlockers++;
            if (!m_Read)
            {
                m_Read = true;
                if (m_OnRead != null) m_OnRead.Fire();
            }
        }

        void Close()
        {
            if (!m_Open) return;
            m_Open = false;
            FirstPersonController.InputBlockers--;
        }

        void OnDisable() => Close();

        void Update()
        {
            if (!m_Open) return;
            var s = GameSession.Instance;
            if (s == null || !s.IsPlaying || (m_Event != null && !m_Event.IsRunning))
            {
                Close();
                return;
            }
            var kb = Keyboard.current;
            if (kb == null || Time.frameCount == m_OpenedFrame) return;
            if (kb.eKey.wasPressedThisFrame || kb.escapeKey.wasPressedThisFrame) Close();
        }

        void OnGUI()
        {
            if (!m_Open) return;
            if (IntertitlePlayer.Instance != null && IntertitlePlayer.Instance.IsPlaying) return;
            NetGui.Begin();

            var text = string.IsNullOrEmpty(m_Content) ? "" : m_Content;
            var content = new GUIContent(text);
            const float width = 520f;
            var height = Mathf.Max(72f, NetGui.Box.CalcHeight(content, width) + 16f);
            GUI.Box(new Rect((Screen.width - width) / 2f, (Screen.height - height) / 2f, width, height), content, NetGui.Box);
        }
    }
}
