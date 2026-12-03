using UnityEngine;

namespace Escape.Net
{
    /// <summary>
    /// 房间门：只负责开、关和动画。什么时候开关由事件编排决定（GameEvent / StepTrigger 里的步骤）。
    ///
    /// 结构：本物体放在门洞中心，Z 轴朝向房间里面；Hinge 放在门轴一侧，门板和碰撞体挂在 Hinge 下面。
    /// 打开 = Hinge 绕 Y 轴转 Open Angle 度（-90 时门板转向本物体的 +Z，即往房间里开）。
    /// </summary>
    public class RoomDoor : MonoBehaviour
    {
        [Tooltip("门轴，开门时绕它的 Y 轴转动")]
        [SerializeField] Transform m_Hinge;
        [Tooltip("打开时转动的角度")]
        [SerializeField] float m_OpenAngle = -90f;
        [Tooltip("开 / 关门动画时长（秒）")]
        [SerializeField] float m_Duration = 1.2f;
        [Tooltip("关卡加载时门是开着的")]
        [SerializeField] bool m_StartOpen;

        Quaternion m_ClosedRotation;
        float m_Amount;   // 0 = 关，1 = 开
        float m_Target;

        public bool IsOpen => m_Target > 0.5f;

        void Awake()
        {
            if (m_Hinge == null) m_Hinge = transform;
            m_ClosedRotation = m_Hinge.localRotation;
            m_Target = m_Amount = m_StartOpen ? 1f : 0f;
            Apply();
        }

        /// <summary>开门 / 关门。instant 为 true 时直接到位，不播动画。</summary>
        public void SetOpen(bool open, bool instant = false)
        {
            m_Target = open ? 1f : 0f;
            if (instant)
            {
                m_Amount = m_Target;
                Apply();
            }
        }

        void Update()
        {
            if (Mathf.Approximately(m_Amount, m_Target)) return;
            var step = m_Duration > 0f ? Time.deltaTime / m_Duration : 1f;
            m_Amount = Mathf.MoveTowards(m_Amount, m_Target, step);
            Apply();
        }

        void Apply()
        {
            if (m_Hinge == null) return;
            var t = Mathf.SmoothStep(0f, 1f, m_Amount);
            m_Hinge.localRotation = m_ClosedRotation * Quaternion.Euler(0f, m_OpenAngle * t, 0f);
        }

        void OnDrawGizmosSelected()
        {
            // 画出门板打开后的方向，方便确认是往房间里开
            var hinge = m_Hinge != null ? m_Hinge : transform;
            Gizmos.color = Color.cyan;
            var dir = transform.rotation * Quaternion.Euler(0f, m_OpenAngle, 0f) * Vector3.right;
            Gizmos.DrawLine(hinge.position + Vector3.up, hinge.position + Vector3.up + dir);
        }
    }
}
