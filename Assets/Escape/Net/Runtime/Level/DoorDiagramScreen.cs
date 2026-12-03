using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Escape.Net
{
    /// <summary>
    /// A 的电脑：看着它按 E 打开示意图，再按 E 或 Esc 关闭。只显示在本机。
    /// 【占位】示意图具体画什么还没定，目前按层列出每扇门的描述并标出正确的门；正确答案随门组同步（含随机）。
    /// </summary>
    public class DoorDiagramScreen : Interactable
    {
        [Tooltip("要显示的门组，按顺序列出")]
        [SerializeField] List<PortalDoorGroup> m_Groups = new List<PortalDoorGroup>();
        [Tooltip("每个门组的标题，和 Groups 一一对应")]
        [SerializeField] List<string> m_GroupTitles = new List<string>();

        bool m_Open;
        int m_OpenedFrame;

        void Reset()
        {
            m_Prompt = "View computer";
            m_AllowedRole = RoleFilter.OnlyA;
        }

        public override void Interact()
        {
            if (m_Open) return;
            m_Open = true;
            m_OpenedFrame = Time.frameCount;
            FirstPersonController.InputBlockers++;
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
            if (s == null || !s.IsPlaying)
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

            var sb = new StringBuilder("DOOR CHART\n\n");
            for (var g = 0; g < m_Groups.Count; g++)
            {
                var group = m_Groups[g];
                if (group == null) continue;
                var title = g < m_GroupTitles.Count && !string.IsNullOrEmpty(m_GroupTitles[g])
                    ? m_GroupTitles[g] : group.Id;
                sb.Append(title).Append('\n');
                for (var i = 0; i < group.Doors.Count; i++)
                {
                    var door = group.Doors[i];
                    sb.Append("  ").Append(i + 1).Append(". ").Append(door != null ? door.Label : "?");
                    if (i == group.CorrectIndex) sb.Append("    (CORRECT)");
                    sb.Append('\n');
                }
                sb.Append('\n');
            }
            sb.Append("Press E or Esc to close");

            var content = new GUIContent(sb.ToString());
            const float width = 520f;
            var height = NetGui.Box.CalcHeight(content, width) + 16f;
            GUI.Box(new Rect((Screen.width - width) / 2f, (Screen.height - height) / 2f, width, height), content, NetGui.Box);
        }
    }
}
