using UnityEngine;
using UnityEngine.InputSystem;

namespace Escape.Net
{
    /// <summary>
    /// 结局编排：事件 6 进行中，玩家可以自由走动、用面板交流；按 C 打开三选按钮（秘密提交、锁定不可改），
    /// Esc 收起。两人都提交后主机揭晓，各自按结果播放自己角色的心理活动字幕卡，最后完成事件 6。
    /// 选择值：0=杀老板，1=什么都不做，2=杀对方。
    /// </summary>
    public class EndingFlow : MonoBehaviour
    {
        const string k_Key = "ending";
        static readonly string[] k_ChoiceNames = { "Kill the boss", "Do nothing", "Kill your partner" };

        [Tooltip("本关的结局事件（E6_Ending）")]
        [SerializeField] GameEvent m_Event;

        bool m_ChoiceAvailable;
        bool m_ChoiceOpen;
        bool m_Submitted;
        bool m_Revealed;
        bool m_ResolveCalled;

        void OnEnable()
        {
            GameSession.LevelStarted += OnLevelStarted;
            GameSession.EventStarted += OnEventStarted;
            PrivateChoices.ServerSubmitted += OnServerSubmitted;
            PrivateChoices.Revealed += OnRevealed;
        }

        void OnDisable()
        {
            GameSession.LevelStarted -= OnLevelStarted;
            GameSession.EventStarted -= OnEventStarted;
            PrivateChoices.ServerSubmitted -= OnServerSubmitted;
            PrivateChoices.Revealed -= OnRevealed;
            m_ChoiceAvailable = false;
            SetChoiceOpen(false);
        }

        void Update()
        {
            if (!m_ChoiceAvailable || m_Submitted) return;
            var s = GameSession.Instance;
            var kb = Keyboard.current;
            if (s == null || !s.IsPlaying || kb == null) return;
            if (IntertitlePlayer.Instance != null && IntertitlePlayer.Instance.IsPlaying) return;

            if (m_ChoiceOpen)
            {
                if (kb.escapeKey.wasPressedThisFrame) SetChoiceOpen(false);
            }
            else if (kb.cKey.wasPressedThisFrame && !FirstPersonController.InputSuspended)
            {
                SetChoiceOpen(true);
            }
        }

        // 关卡加载（含 F6 直跳）时，当前事件不会发 EventStarted，需要从 LevelStarted 兜底
        void OnLevelStarted(LevelEntry level)
        {
            var s = GameSession.Instance;
            if (s != null) OnEventStarted(s.EventIndex);
        }

        void OnEventStarted(int index)
        {
            if (m_Event == null || m_Event.Index != index) return;
            m_Submitted = false;
            m_Revealed = false;
            m_ResolveCalled = false;
            m_ChoiceAvailable = true;
        }

        /// <summary>本机玩家点按钮：提交隐藏选择。</summary>
        public void Submit(int choice)
        {
            if (m_Submitted) return;
            var pc = PrivateChoices.Instance;
            if (pc == null) return;
            if (pc.Submit(k_Key, choice, true))
            {
                m_Submitted = true;
                SetChoiceOpen(false);
            }
        }

        // 主机：有玩家提交后，检查两人是否都提交，都提交则揭晓
        void OnServerSubmitted(ulong clientId, string key, int value)
        {
            if (key != k_Key || m_ResolveCalled) return;
            var pc = PrivateChoices.Instance;
            var s = GameSession.Instance;
            if (pc == null || s == null || !s.IsServer) return;
            if (pc.ServerHasBoth(k_Key))
            {
                m_ResolveCalled = true;
                pc.ServerReveal(k_Key);
            }
        }

        // 两台机器都会收到揭晓，各自算自己的结果并播放
        void OnRevealed(string key, int? a, int? b)
        {
            if (key != k_Key || m_Revealed) return;
            m_Revealed = true;
            m_ChoiceAvailable = false;
            SetChoiceOpen(false);

            var s = GameSession.Instance;
            var role = s != null ? s.LocalRole : PlayerRole.A;
            var av = a ?? 1;
            var bv = b ?? 1;
            var mine = role == PlayerRole.A ? av : bv;
            var theirs = role == PlayerRole.A ? bv : av;

            var cards = new (string, string)[]
            {
                (ChoiceCard(av, bv), ChoiceCard(bv, av)),
                (ResultCard(av, bv), ResultCard(bv, av)),
                ("THE END.", "THE END."),
            };

            var player = IntertitlePlayer.Instance;
            if (player != null) player.PlayDynamic(cards, () => m_Event?.Complete());
            else m_Event?.Complete();
        }

        void SetChoiceOpen(bool open)
        {
            if (m_ChoiceOpen == open) return;
            m_ChoiceOpen = open;
            FirstPersonController.InputBlockers += open ? 1 : -1;
        }

        static string ChoiceCard(int mine, int theirs) =>
            $"I chose: {k_ChoiceNames[mine]}. My partner chose: {k_ChoiceNames[theirs]}.";

        static string ResultCard(int mine, int theirs)
        {
            var o = Outcome(mine, theirs);
            if (!o.alive) return "I died.";
            return o.money > 0 ? $"I lived, and took home ${o.money * 10},000." : "I lived... but got nothing.";
        }

        /// <summary>结果矩阵：返回（是否活着，奖金/万）。</summary>
        static (bool alive, int money) Outcome(int mine, int theirs)
        {
            switch (mine)
            {
                case 0: // 杀老板
                    if (theirs == 0) return (true, 50);   // 都杀老板，平分
                    if (theirs == 1) return (false, 0);   // 对方不做，我被反杀
                    return (false, 0);                     // 对方杀我
                case 1: // 什么都不做
                    if (theirs == 0) return (true, 0);    // 对方杀老板，我无奖金
                    if (theirs == 1) return (true, 80);   // 都不做，隐藏结局
                    return (false, 0);                     // 对方杀我
                default: // 2 杀对方
                    if (theirs == 2) return (false, 0);   // 互杀
                    return (true, 30);                     // 对方杀老板或不做，我独吞 30 万
            }
        }

        void OnGUI()
        {
            if (!m_ChoiceAvailable && !m_ChoiceOpen) return;
            if (IntertitlePlayer.Instance != null && IntertitlePlayer.Instance.IsPlaying) return;
            var s = GameSession.Instance;
            if (s == null || !s.IsPlaying) return;
            NetGui.Begin();

            if (!m_ChoiceOpen)
            {
                // 未打开时只在屏幕下方给一行提示
                var hint = m_Submitted ? "Choice made. Waiting for your partner..." : "Press C to make your choice";
                GUI.Label(new Rect((Screen.width - 320f) / 2f, Screen.height - 140f, 320f, 32f), hint, NetGui.Center);
                return;
            }

            const float w = 220f;
            const float h = 46f;
            const float gap = 12f;
            var total = h * 3 + gap * 2;
            var x = (Screen.width - w) / 2f;
            var y = (Screen.height - total) / 2f;

            GUI.Label(new Rect(x, y - 42f, w, 32f), "Choose your action", NetGui.Center);
            for (var i = 0; i < k_ChoiceNames.Length; i++)
            {
                var index = i;
                if (GUI.Button(new Rect(x, y + i * (h + gap), w, h), k_ChoiceNames[i]))
                    Submit(index);
            }
        }
    }
}
