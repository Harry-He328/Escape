using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Escape.Net
{
    /// <summary>
    /// 监控台：看着它按 E 进入监控画面，Esc 退出。只在本机显示。
    ///   Tab            切换摄像头
    ///   A / D 或 ← / → 按住左右转动当前摄像头
    ///   R / G          按住亮红灯 / 绿灯，松开熄灭
    /// 摄像头的转动和灯光两台电脑同步（见 SecurityCamera）。
    /// 【占位】画面用 OnGUI 绘制，正式界面之后再做。
    /// </summary>
    public class MonitorConsole : Interactable
    {
        [Tooltip("只在这个事件进行中可用（留空表示不限）")]
        [SerializeField] GameEvent m_Event;
        [Tooltip("能看的摄像头，Tab 按这个顺序切换")]
        [SerializeField] List<SecurityCamera> m_Cameras = new List<SecurityCamera>();

        bool m_Open;
        int m_OpenedFrame;
        int m_Index;
        SecurityCamera m_Viewing;
        RenderTexture m_Feed;

        public bool IsOpen => m_Open;
        public SecurityCamera Current => m_Viewing;

        void Reset()
        {
            m_Prompt = "View cameras";
            m_AllowedRole = RoleFilter.OnlyA;
        }

        public override bool CanInteract(out string reason)
        {
            if (!base.CanInteract(out reason)) return false;
            if (m_Event != null && !m_Event.IsRunning)
            {
                reason = "";
                return false;
            }
            if (m_Cameras.Count == 0)
            {
                reason = "No cameras connected";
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
            View(Mathf.Clamp(m_Index, 0, m_Cameras.Count - 1));
        }

        void Close()
        {
            if (!m_Open) return;
            m_Open = false;
            StopViewing();
            FirstPersonController.InputBlockers--;
        }

        void OnDisable() => Close();

        void View(int index)
        {
            StopViewing();
            if (m_Cameras.Count == 0) return;
            m_Index = (index % m_Cameras.Count + m_Cameras.Count) % m_Cameras.Count;
            m_Viewing = m_Cameras[m_Index];
            if (m_Viewing == null) return;
            m_Viewing.SetLocalControl(true);
            m_Feed = m_Viewing.BeginView();
        }

        void StopViewing()
        {
            if (m_Viewing != null)
            {
                m_Viewing.SetLocalControl(false);
                m_Viewing.EndView();
            }
            m_Viewing = null;
            m_Feed = null;
        }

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

            // 字幕卡播放时不响应操作，并熄灭灯
            if (IntertitlePlayer.Instance != null && IntertitlePlayer.Instance.IsPlaying)
            {
                if (m_Viewing != null) m_Viewing.SetLamps(false, false);
                return;
            }

            if (kb.escapeKey.wasPressedThisFrame)
            {
                Close();
                return;
            }

            if (kb.tabKey.wasPressedThisFrame && m_Cameras.Count > 1) View(m_Index + 1);
            if (m_Viewing == null) return;

            var dir = 0f;
            if (kb.digit1Key.isPressed) dir -= 1f;
            if (kb.digit2Key.isPressed) dir += 1f;
            m_Viewing.Turn(dir, Time.deltaTime);
            m_Viewing.SetLamps(kb.digit3Key.isPressed, kb.digit4Key.isPressed);
        }

        void OnGUI()
        {
            if (!m_Open) return;
            if (IntertitlePlayer.Instance != null && IntertitlePlayer.Instance.IsPlaying) return;
            NetGui.Begin();

            var w = Screen.width * 0.8f;
            var h = w * 9f / 16f;
            if (h > Screen.height * 0.8f)
            {
                h = Screen.height * 0.8f;
                w = h * 16f / 9f;
            }
            var rect = new Rect((Screen.width - w) / 2f, (Screen.height - h) / 2f - 20f, w, h);

            if (m_Feed != null) GUI.DrawTexture(rect, m_Feed, ScaleMode.ScaleToFit, false);
            else GUI.Box(rect, "NO SIGNAL", NetGui.Box);

            if (m_Viewing != null)
            {
                var lamps = (m_Viewing.Red ? "   [RED]" : "") + (m_Viewing.Green ? "   [GREEN]" : "");
                var header = $"{m_Index + 1}/{m_Cameras.Count}  {m_Viewing.Label}{lamps}";
                GUI.Label(new Rect(rect.x + 12f, rect.y + 8f, rect.width - 24f, 30f), header, NetGui.Box);
            }

            GUI.Label(new Rect(rect.x, rect.yMax + 8f, rect.width, 30f),
                "Tab: switch camera   1/2: turn   Hold 3: red / 4: green   Esc: exit", NetGui.Center);
        }
    }
}
