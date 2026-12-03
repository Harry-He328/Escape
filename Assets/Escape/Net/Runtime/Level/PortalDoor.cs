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

        [Header("外观（门组切换组合时使用，可留空）")]
        [Tooltip("门板上显示颜色的渲染器")]
        [SerializeField] Renderer m_Slab;
        [Tooltip("箭头的根物体：默认朝向为\"←\"（B 看过去的左边），切换方向时绕门的法线旋转")]
        [SerializeField] Transform m_Arrow;

        PortalDoorGroup m_Group;
        int m_Index;

        public string Label => m_Label;
        public int Index => m_Index;
        public bool IsOpen { get; private set; }

        void Reset()
        {
            m_Prompt = "Open";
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

        /// <summary>由门组调用：切换这扇门的颜色、箭头和示意图描述（两台电脑）。</summary>
        internal void ApplyLook(Material slab, Material arrowMaterial, PortalDoorGroup.ArrowDir arrow, string label)
        {
            m_Label = label;
            if (m_Slab != null && slab != null) m_Slab.sharedMaterial = slab;
            if (m_Arrow == null) return;

            var hasArrow = arrow != PortalDoorGroup.ArrowDir.None;
            m_Arrow.gameObject.SetActive(hasArrow);
            if (!hasArrow) return;

            float angle;
            switch (arrow)
            {
                case PortalDoorGroup.ArrowDir.Right: angle = 180f; break;
                case PortalDoorGroup.ArrowDir.Up: angle = -90f; break;
                case PortalDoorGroup.ArrowDir.Down: angle = 90f; break;
                default: angle = 0f; break;
            }
            m_Arrow.localRotation = Quaternion.Euler(angle, 0f, 0f);
            if (arrowMaterial != null)
                foreach (var r in m_Arrow.GetComponentsInChildren<Renderer>(true))
                    r.sharedMaterial = arrowMaterial;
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
