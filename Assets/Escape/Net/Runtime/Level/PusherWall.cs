using UnityEngine;

namespace Escape.Net
{
    /// <summary>
    /// 会动的致死物体：开错门后从身后推过来的墙、穿错工装后压下来的天花板等。
    /// 平时禁用；启用（Push，或编排步骤里的"显示"）后从原位在 Duration 秒内匀速平移 Travel，
    /// 两台电脑同时开始。碰到本机玩家就判定这名玩家死亡（死亡字幕卡后重开）。
    /// 需要一个勾选 Is Trigger 的 Collider，略厚于墙面；会自动加 Kinematic Rigidbody，保证玩家站着不动也能碰到。
    /// </summary>
    [RequireComponent(typeof(Collider))]
    public class PusherWall : MonoBehaviour
    {
        [Tooltip("整段移动的位移（世界坐标）")]
        [SerializeField] Vector3 m_Travel = new Vector3(8f, 0f, 0f);
        [Tooltip("走完整段需要的秒数")]
        [SerializeField] float m_Duration = 3f;
        [SerializeField] string m_Reason = "Pushed in by the wall";

        Vector3 m_Start;
        float m_Progress = -1f;
        bool m_Reported;

        /// <summary>开始移动（两台电脑都调用）。等同于启用本物体。</summary>
        public void Push() => gameObject.SetActive(true);

        void OnEnable()
        {
            if (m_Progress >= 0f) return;
            m_Start = transform.position;
            m_Progress = 0f;
            var body = GetComponent<Rigidbody>();
            if (body == null) body = gameObject.AddComponent<Rigidbody>();
            body.isKinematic = true;
        }

        void Update()
        {
            if (m_Progress < 0f || m_Progress >= 1f) return;
            m_Progress = m_Duration > 0f ? Mathf.Min(1f, m_Progress + Time.deltaTime / m_Duration) : 1f;
            transform.position = m_Start + m_Travel * m_Progress;
        }

        void OnTriggerEnter(Collider other) => Check(other);
        void OnTriggerStay(Collider other) => Check(other);

        void Check(Collider other)
        {
            if (m_Reported || m_Progress < 0f) return;
            var player = other.GetComponentInParent<NetPlayer>();
            var s = GameSession.Instance;
            if (player == null || player != NetPlayer.Local || s == null || !s.IsPlaying) return;
            m_Reported = true;
            s.RequestFail(m_Reason, s.LocalRole);
        }

        void OnDrawGizmosSelected()
        {
            Gizmos.color = Color.red;
            Gizmos.DrawLine(transform.position, transform.position + m_Travel);
        }
    }
}
