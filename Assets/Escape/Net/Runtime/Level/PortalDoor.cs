using UnityEngine;

namespace Escape.Net
{
    /// <summary>
    /// PortalDoorGroup 里的一扇门。看着门按 E 请求打开，由门组（主机）判定对错。
    /// 需要一个非 Trigger 的 Collider。打开时隐藏 Panel（门板），门后的空间由门组生成。
    /// </summary>
    public class PortalDoor : Interactable
    {
        [Tooltip("示意图上显示的描述，例如 \"红\"、\"黄 ↑\"")]
        [SerializeField] string m_Label = "";
        [Tooltip("门板：打开时隐藏（连同碰撞体）")]
        [SerializeField] GameObject m_Panel;

        PortalDoorGroup m_Group;
        int m_Index;

        public string Label => m_Label;
        public int Index => m_Index;
        public bool IsOpen { get; private set; }

        void Reset()
        {
            m_Prompt = "开门";
            m_AllowedRole = RoleFilter.OnlyB;
        }

        internal void Bind(PortalDoorGroup group, int index)
        {
            m_Group = group;
            m_Index = index;
        }

        public override bool CanInteract(out string reason)
        {
            if (!base.CanInteract(out reason)) return false;
            if (m_Group == null || m_Group.IsResolved)
            {
                reason = "";
                return false;
            }
            return true;
        }

        public override void Interact()
        {
            if (m_Group != null) m_Group.RequestOpen(m_Index);
        }

        /// <summary>由门组调用：播放打开（两台电脑）。</summary>
        internal void ShowOpen()
        {
            if (IsOpen) return;
            IsOpen = true;
            if (m_Panel != null) m_Panel.SetActive(false);
        }
    }
}
