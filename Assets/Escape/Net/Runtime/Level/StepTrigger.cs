using UnityEngine;

namespace Escape.Net
{
    /// <summary>
    /// 步骤触发器：事件进行中，到某个时机执行一串步骤（例如 B 走进储藏室 → 门在身后关上）。
    /// 触发方式见 LevelTrigger。不管在哪台电脑上触发，都由主机统一下令，两台电脑一起执行。
    /// 同一次关卡加载中只执行一次。
    /// </summary>
    public class StepTrigger : LevelTrigger
    {
        const string k_Channel = "steps";

        [SerializeField] EventStep[] m_Steps = new EventStep[0];

        string m_Key;
        bool m_Done;

        // 两台电脑场景相同，用层级路径当作唯一标识
        string Key
        {
            get
            {
                if (m_Key != null) return m_Key;
                var t = transform;
                m_Key = t.name;
                while ((t = t.parent) != null) m_Key = t.name + "/" + m_Key;
                return m_Key;
            }
        }

        protected override void OnEnable()
        {
            base.OnEnable();
            GameSession.ServerMessageReceived += OnServerReceived;
            GameSession.MessageFromServer += OnServerMessage;
        }

        protected override void OnDisable()
        {
            base.OnDisable();
            GameSession.ServerMessageReceived -= OnServerReceived;
            GameSession.MessageFromServer -= OnServerMessage;
        }

        protected override void OnFire()
        {
            if (!m_Done && GameSession.Instance != null) GameSession.Instance.SendToServer(k_Channel, Key);
        }

        void OnServerReceived(string channel, string payload, ulong sender)
        {
            var s = GameSession.Instance;
            if (channel == k_Channel && payload == Key && !m_Done && s != null && s.IsPlaying)
                s.Broadcast(k_Channel, Key);
        }

        void OnServerMessage(string channel, string payload)
        {
            if (channel != k_Channel || payload != Key || m_Done) return;
            m_Done = true;
            StartCoroutine(EventStep.Run(m_Steps));
        }
    }
}
