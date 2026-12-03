using UnityEngine;

namespace Escape.Net
{
    /// <summary>
    /// 无缝传送区（非欧跳转）：本机玩家走进本物体的 Trigger 后，被移到 Destination 处，
    /// 相对位置和朝向保持不变——相对本物体在哪、朝哪，到了 Destination 就相对它在哪、朝哪。
    /// 适合放在黑暗里，玩家察觉不到；另一方（例如在监控里）会看到人瞬间换了位置。
    /// </summary>
    [RequireComponent(typeof(Collider))]
    public class SeamlessTeleport : MonoBehaviour
    {
        [Tooltip("目的地。玩家相对本物体的位置 / 朝向，会原样套到它上面")]
        [SerializeField] Transform m_Destination;
        [Tooltip("在哪个事件中有效（留空表示不限）")]
        [SerializeField] GameEvent m_Event;
        [SerializeField] RoleFilter m_Role = RoleFilter.Any;

        // 刚被传送过来的那一帧不再触发，避免目的地也在传送区里时来回弹
        static int s_LastTeleportFrame = -10;

        void OnTriggerEnter(Collider other)
        {
            if (m_Destination == null || Time.frameCount - s_LastTeleportFrame < 2) return;
            var player = other.GetComponentInParent<NetPlayer>();
            var s = GameSession.Instance;
            if (player == null || player != NetPlayer.Local || s == null || !s.IsPlaying) return;
            if (!m_Role.Allows(s.LocalRole)) return;
            if (m_Event != null && !m_Event.IsRunning) return;

            // 只看位置和水平朝向，不受触发区缩放影响
            var deltaYaw = Mathf.DeltaAngle(transform.eulerAngles.y, m_Destination.eulerAngles.y);
            var offset = player.transform.position - transform.position;
            var position = m_Destination.position + Quaternion.Euler(0f, deltaYaw, 0f) * offset;

            s_LastTeleportFrame = Time.frameCount;
            player.SeamlessTeleport(position, deltaYaw);
        }

        void OnDrawGizmos()
        {
            if (m_Destination == null) return;
            Gizmos.color = new Color(0.7f, 0.3f, 1f);
            Gizmos.DrawLine(transform.position, m_Destination.position);
            Gizmos.DrawWireSphere(m_Destination.position, 0.3f);
        }
    }
}
