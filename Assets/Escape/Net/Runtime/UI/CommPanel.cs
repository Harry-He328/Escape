using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Escape.Net
{
    /// <summary>四键交流面板上的信号。</summary>
    public enum CommSignal
    {
        Left = 0,
        Right = 1,
        Red = 2,
        Green = 3,
    }

    /// <summary>
    /// 四键交流面板（左、右、红、绿）。本机按键后发给对方，对方面板上对应的按键亮起。
    /// 放在启动场景的界面里，整局常驻；只在关卡进行中显示。
    /// 外观（按钮、灯）在编辑器里搭，本组件只负责逻辑和亮灭。
    /// </summary>
    public class CommPanel : MonoBehaviour
    {
        public static CommPanel Instance { get; private set; }

        /// <summary>本机发出了一个信号。</summary>
        public static event Action<CommSignal> LocalSent;
        /// <summary>收到对方的信号（本机面板被禁用时不会触发）。</summary>
        public static event Action<CommSignal> PartnerReceived;

        const string k_Channel = "comm";
        const int k_Count = 4;

        [Tooltip("面板整体，只在关卡进行中显示")]
        [SerializeField] GameObject m_Root;

        [Tooltip("四个按钮，顺序：左、右、红、绿。本机按下时会短暂缩小")]
        [SerializeField] RectTransform[] m_Buttons = new RectTransform[k_Count];

        [Tooltip("四个按钮上的灯，顺序：左、右、红、绿。收到对方信号时亮起")]
        [SerializeField] GameObject[] m_PartnerLights = new GameObject[k_Count];

        [Tooltip("面板不可用（例如没电）时显示的遮罩，可留空")]
        [SerializeField] GameObject m_DisabledOverlay;

        [Tooltip("四个按键，顺序：左、右、红、绿")]
        [SerializeField] Key[] m_Keys = { Key.Digit1, Key.Digit2, Key.Digit3, Key.Digit4 };

        [Header("显示")]
        [Tooltip("对方信号亮灯时长（秒）")]
        [SerializeField] float m_PartnerLightDuration = 0.6f;
        [Tooltip("灯还亮着时又收到同一个信号，先熄灭这么久再亮，让连按能分辨出来（秒）")]
        [SerializeField] float m_RetriggerGap = 0.08f;
        [Tooltip("本机按下时按钮缩小的时长（秒）")]
        [SerializeField] float m_PressFeedbackDuration = 0.12f;
        [SerializeField] float m_PressedScale = 0.85f;

        readonly float[] m_LightStart = new float[k_Count];
        readonly float[] m_LightUntil = new float[k_Count];
        readonly float[] m_PressUntil = new float[k_Count];

        /// <summary>本机面板是否可用。不可用时既不能发送，也看不到对方的信号。</summary>
        public bool LocalEnabled { get; private set; } = true;

        void Awake() => Instance = this;

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        void OnEnable()
        {
            GameSession.MessageFromPartner += OnPartnerMessage;
            GameSession.LevelStarted += OnLevelStarted;
        }

        void OnDisable()
        {
            GameSession.MessageFromPartner -= OnPartnerMessage;
            GameSession.LevelStarted -= OnLevelStarted;
        }

        /// <summary>设置本机面板是否可用（例如某个事件里面板没电）。</summary>
        public void SetLocalEnabled(bool enabled)
        {
            LocalEnabled = enabled;
            if (!enabled) ClearLights();
        }

        /// <summary>发出一个信号（按键时自动调用，也可以由其他界面调用）。</summary>
        public void Send(CommSignal signal)
        {
            var session = GameSession.Instance;
            if (session == null || !LocalEnabled) return;
            session.SendToPartner(k_Channel, ((int)signal).ToString());
            m_PressUntil[(int)signal] = Time.unscaledTime + m_PressFeedbackDuration;
            LocalSent?.Invoke(signal);
            LocalSignals.Raise(SignalSource.Panel);
        }

        void OnLevelStarted(LevelEntry level)
        {
            // 每次进入/重开关卡都恢复为可用，由事件自己决定是否禁用
            LocalEnabled = true;
            ClearLights();
        }

        void OnPartnerMessage(string channel, string payload)
        {
            if (channel != k_Channel || !LocalEnabled) return;
            if (!int.TryParse(payload, out var i) || i < 0 || i >= k_Count) return;

            var now = Time.unscaledTime;
            var lit = now >= m_LightStart[i] && now < m_LightUntil[i];
            m_LightStart[i] = lit ? now + m_RetriggerGap : now;
            m_LightUntil[i] = m_LightStart[i] + m_PartnerLightDuration;
            PartnerReceived?.Invoke((CommSignal)i);
        }

        void ClearLights()
        {
            for (var i = 0; i < k_Count; i++)
            {
                m_LightStart[i] = 0f;
                m_LightUntil[i] = 0f;
                m_PressUntil[i] = 0f;
            }
        }

        void Update()
        {
            var session = GameSession.Instance;
            var visible = session != null && session.IsPlaying;
            if (m_Root != null && m_Root.activeSelf != visible) m_Root.SetActive(visible);
            if (!visible) return;

            if (m_DisabledOverlay != null && m_DisabledOverlay.activeSelf == LocalEnabled)
                m_DisabledOverlay.SetActive(!LocalEnabled);

            ReadInput();
            UpdateVisuals();
        }

        void ReadInput()
        {
            var player = NetPlayer.Local;
            var kb = Keyboard.current;
            if (!LocalEnabled || kb == null || player == null || !player.CanAct) return;
            if (FirstPersonController.InputSuspended) return;

            for (var i = 0; i < k_Count && i < m_Keys.Length; i++)
            {
                if (m_Keys[i] != Key.None && kb[m_Keys[i]].wasPressedThisFrame)
                    Send((CommSignal)i);
            }
        }

        void UpdateVisuals()
        {
            var now = Time.unscaledTime;
            for (var i = 0; i < k_Count; i++)
            {
                if (i < m_PartnerLights.Length && m_PartnerLights[i] != null)
                {
                    var lit = LocalEnabled && now >= m_LightStart[i] && now < m_LightUntil[i];
                    if (m_PartnerLights[i].activeSelf != lit) m_PartnerLights[i].SetActive(lit);
                }

                if (i < m_Buttons.Length && m_Buttons[i] != null)
                {
                    var scale = now < m_PressUntil[i] ? m_PressedScale : 1f;
                    m_Buttons[i].localScale = new Vector3(scale, scale, 1f);
                }
            }
        }
    }
}
