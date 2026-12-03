using UnityEngine;
using UnityEngine.InputSystem;

namespace Escape.Net
{
    /// <summary>
    /// 发光机关：看着它按住 E 点亮，松开熄灭，两台电脑同步（对方通常通过监控摄像头看到）。
    /// 长短完全由玩家自己决定，游戏不规定任何含义。需要一个非 Trigger 的 Collider。
    /// 亮时启用 Lit Objects、禁用 Unlit Objects（例如自发光的灯泡 / 点光源 和 熄灭状态的灯泡）。
    /// </summary>
    public class SignalLamp : Interactable
    {
        const string k_Channel = "lamp";

        [Tooltip("唯一标识，两台电脑靠它找到同一个机关")]
        [SerializeField] string m_Id = "lamp";
        [Tooltip("只在这个事件进行中可用（留空表示不限）")]
        [SerializeField] GameEvent m_Event;
        [SerializeField] GameObject[] m_LitObjects = new GameObject[0];
        [SerializeField] GameObject[] m_UnlitObjects = new GameObject[0];

        bool m_Lit;
        bool m_LocalHolding;

        public bool IsLit => m_Lit;

        void Reset()
        {
            m_Prompt = "Hold to light";
            m_AllowedRole = RoleFilter.OnlyB;
        }

        void Awake() => Apply();

        void OnEnable()
        {
            GameSession.MessageFromPartner += OnPartnerMessage;
        }

        void OnDisable()
        {
            GameSession.MessageFromPartner -= OnPartnerMessage;
            if (m_LocalHolding) Release();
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
            if (m_LocalHolding) return;
            m_LocalHolding = true;
            SetLit(true, true);
            LocalSignals.Raise(SignalSource.SignalLamp);
        }

        void Update()
        {
            if (!m_LocalHolding) return;
            var kb = Keyboard.current;
            var s = GameSession.Instance;
            var player = NetPlayer.Local;
            var keep = kb != null && kb.eKey.isPressed
                       && s != null && s.IsPlaying
                       && (m_Event == null || m_Event.IsRunning)
                       && player != null && player.CanAct
                       && !FirstPersonController.InputSuspended;
            if (!keep) Release();
        }

        void Release()
        {
            m_LocalHolding = false;
            SetLit(false, true);
        }

        void SetLit(bool lit, bool send)
        {
            if (m_Lit == lit) return;
            m_Lit = lit;
            Apply();
            var s = GameSession.Instance;
            if (send && s != null) s.SendToPartner(k_Channel, $"{m_Id}|{(lit ? 1 : 0)}");
        }

        void OnPartnerMessage(string channel, string payload)
        {
            if (channel != k_Channel || m_LocalHolding) return;
            var parts = payload.Split('|');
            if (parts.Length < 2 || parts[0] != m_Id) return;
            SetLit(parts[1] == "1", false);
        }

        void Apply()
        {
            foreach (var go in m_LitObjects)
                if (go != null && go.activeSelf != m_Lit) go.SetActive(m_Lit);
            foreach (var go in m_UnlitObjects)
                if (go != null && go.activeSelf == m_Lit) go.SetActive(!m_Lit);
        }
    }
}
