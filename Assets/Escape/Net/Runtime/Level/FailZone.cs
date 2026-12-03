using UnityEngine;

namespace Escape.Net
{
    /// <summary>失败区域：本机玩家进入后报告失败，两人一起重开当前关。需要勾选 Is Trigger 的 Collider。</summary>
    [RequireComponent(typeof(Collider))]
    public class FailZone : MonoBehaviour
    {
        [SerializeField] string m_Reason = "Stepped into a fail zone";
        [SerializeField] RoleFilter m_AffectsRole = RoleFilter.Any;

        int m_ReportedForLoad = -1;

        void OnTriggerEnter(Collider other)
        {
            var player = other.GetComponentInParent<NetPlayer>();
            if (player == null || !player.IsOwner) return;

            var session = GameSession.Instance;
            if (session == null || !session.IsPlaying) return;
            if (!m_AffectsRole.Allows(session.LocalRole)) return;
            if (m_ReportedForLoad == session.LoadCounter) return;

            m_ReportedForLoad = session.LoadCounter;
            session.RequestFail(m_Reason, session.LocalRole);
        }
    }
}
