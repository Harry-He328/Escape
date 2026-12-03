using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Escape.Net
{
    /// <summary>
    /// 播放字幕卡。放在启动场景的界面里，整局常驻。
    ///
    /// 主机决定播放哪一组（同一次关卡加载只播一次、排队、不重叠），然后通知两台电脑同时播放；
    /// 两边按同样的规则计算时长，所以同时开始、同时结束。播放期间冻结玩家的移动、视角、交互和面板。
    /// 每台电脑按自己的角色显示 A 或 B 的文字。
    /// </summary>
    public class IntertitlePlayer : MonoBehaviour
    {
        public static IntertitlePlayer Instance { get; private set; }

        /// <summary>本机开始播放一组字幕卡（参数：id）。</summary>
        public static event Action<string> Started;
        /// <summary>本机播放完一组字幕卡（参数：id）。</summary>
        public static event Action<string> Finished;

        const string k_Channel = "intertitle";

        [Tooltip("全屏的字幕卡界面（黑底 + 卡片），播放时显示")]
        [SerializeField] GameObject m_Root;
        [SerializeField] UnityEngine.UI.Text m_Text;
        [Tooltip("开场演员表（勾选了 Play Cast Intro 的字幕卡组会先播放它）")]
        [SerializeField] CastIntro m_CastIntro;

        [Header("自动时长（单张卡 duration 为 0 时使用）")]
        [Tooltip("每个字符的阅读时间（秒）")]
        [SerializeField] float m_SecondsPerChar = 0.15f;
        [Tooltip("在字数时间之外额外停留的秒数")]
        [SerializeField] float m_BaseSeconds = 1.5f;
        [Tooltip("最短停留秒数")]
        [SerializeField] float m_MinSeconds = 2.5f;

        // 仅主机
        readonly Queue<string> m_Queue = new Queue<string>();
        readonly HashSet<string> m_PlayedThisLoad = new HashSet<string>();
        readonly HashSet<string> m_PlayedNoReplay = new HashSet<string>();
        float m_ServerBusyUntil;

        // 本机
        Coroutine m_Playing;
        string m_PlayingId;
        bool m_Frozen;

        public bool IsPlaying => m_Playing != null;

        void Awake()
        {
            Instance = this;
            if (m_Root != null) m_Root.SetActive(false);
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            SetFrozen(false);
        }

        void OnEnable()
        {
            GameSession.MessageFromServer += OnServerMessage;
            GameSession.ServerMessageReceived += OnServerReceived;
            GameSession.LevelStarted += OnLevelStarted;
            GameSession.LevelFailed += OnLevelFailed;
        }

        void OnDisable()
        {
            GameSession.MessageFromServer -= OnServerMessage;
            GameSession.ServerMessageReceived -= OnServerReceived;
            GameSession.LevelStarted -= OnLevelStarted;
            GameSession.LevelFailed -= OnLevelFailed;
            StopLocal();
        }

        // ───── 请求（任意一方） ─────

        /// <summary>请求播放某组字幕卡。主机直接处理；加入方转发给主机。</summary>
        public void Request(string id)
        {
            var s = GameSession.Instance;
            if (s == null || string.IsNullOrEmpty(id)) return;
            if (s.IsServer) ServerEnqueue(id);
            else s.SendToServer(k_Channel, id);
        }

        void OnServerReceived(string channel, string payload, ulong sender)
        {
            if (channel == k_Channel) ServerEnqueue(payload);
        }

        // ───── 主机：排队、去重 ─────

        void ServerEnqueue(string id)
        {
            var s = GameSession.Instance;
            if (s == null || !s.IsServer || !s.IsPlaying) return;
            if (m_PlayedThisLoad.Contains(id) || m_PlayedNoReplay.Contains(id) || m_Queue.Contains(id)) return;

            var title = Intertitle.Find(id);
            if (title == null)
            {
                Debug.LogWarning($"[Escape.Net] 找不到字幕卡 {id}");
                return;
            }

            m_PlayedThisLoad.Add(id);
            if (!title.ReplayOnRestart) m_PlayedNoReplay.Add(id);
            m_Queue.Enqueue(id);
        }

        void Update()
        {
            var s = GameSession.Instance;
            if (s == null || !s.IsServer || m_Queue.Count == 0) return;
            if (Time.unscaledTime < m_ServerBusyUntil) return;

            var id = m_Queue.Dequeue();
            var title = Intertitle.Find(id);
            if (title == null) return;
            // 多留一点间隔，保证两边上一组都已结束
            m_ServerBusyUntil = Time.unscaledTime + TotalDuration(title) + 0.3f;
            s.Broadcast(k_Channel, id);
        }

        void OnLevelStarted(LevelEntry level)
        {
            // 新的一次加载（含失败重开）：清空本次加载的播放记录和队列
            StopLocal();
            m_PlayedThisLoad.Clear();
            m_Queue.Clear();
            m_ServerBusyUntil = 0f;
        }

        void OnLevelFailed(LevelEntry level, string reason)
        {
            m_Queue.Clear();
            StopLocal();

            // 有人死亡：两人看死亡卡，播完由主机重开
            var s = GameSession.Instance;
            if (s == null || !s.FailVictim.HasValue) return;
            var victim = s.FailVictim.Value;
            var text = victim == s.LocalRole ? "YOU DIED." : (victim == PlayerRole.A ? "A DIED." : "B DIED.");
            m_Playing = StartCoroutine(DeathRoutine(text, s.Config.deathCardSeconds));
        }

        IEnumerator DeathRoutine(string text, float seconds)
        {
            SetFrozen(true);
            if (m_Root != null) m_Root.SetActive(true);
            if (m_Text != null) m_Text.text = text;
            yield return new WaitForSecondsRealtime(seconds);
            m_Playing = null;
            if (m_Root != null) m_Root.SetActive(false);
            SetFrozen(false);
        }

        // ───── 本机播放 ─────

        void OnServerMessage(string channel, string payload)
        {
            if (channel != k_Channel) return;
            var title = Intertitle.Find(payload);
            if (title == null) return;
            StopLocal();
            m_PlayingId = payload;
            m_Playing = StartCoroutine(PlayRoutine(title));
        }

        IEnumerator PlayRoutine(Intertitle title)
        {
            SetFrozen(true);
            if (m_Root != null) m_Root.SetActive(true);
            Started?.Invoke(m_PlayingId);

            if (title.PlayCastIntro && m_CastIntro != null)
            {
                if (m_Text != null) m_Text.text = "";
                yield return m_CastIntro.Play();
            }

            var role = GameSession.Instance != null ? GameSession.Instance.LocalRole : PlayerRole.A;
            foreach (var card in title.Cards)
            {
                if (m_Text != null) m_Text.text = TextFor(card, role);
                yield return new WaitForSecondsRealtime(CardDuration(card));
            }

            var id = m_PlayingId;
            m_Playing = null;
            m_PlayingId = null;
            if (m_Root != null) m_Root.SetActive(false);
            SetFrozen(false);
            Finished?.Invoke(id);
        }

        void StopLocal()
        {
            if (m_Playing != null) StopCoroutine(m_Playing);
            if (m_CastIntro != null) m_CastIntro.Stop();
            m_Playing = null;
            m_PlayingId = null;
            if (m_Root != null) m_Root.SetActive(false);
            SetFrozen(false);
        }

        // ───── 动态字幕卡（结局等运行时才确定的文字） ─────

        /// <summary>在本机播放一组动态字幕卡，每张给 A、B 不同的文字；播完调用 onDone。</summary>
        public void PlayDynamic((string a, string b)[] cards, Action onDone = null)
        {
            if (cards == null || cards.Length == 0) { onDone?.Invoke(); return; }
            StopLocal();
            m_Playing = StartCoroutine(PlayDynamicRoutine(cards, onDone));
        }

        IEnumerator PlayDynamicRoutine((string a, string b)[] cards, Action onDone)
        {
            SetFrozen(true);
            if (m_Root != null) m_Root.SetActive(true);

            var role = GameSession.Instance != null ? GameSession.Instance.LocalRole : PlayerRole.A;
            foreach (var card in cards)
            {
                var a = card.a ?? "";
                var b = card.b ?? "";
                if (m_Text != null) m_Text.text = role == PlayerRole.B && !string.IsNullOrEmpty(b) ? b : a;
                yield return new WaitForSecondsRealtime(CardDuration(a, b));
            }

            m_Playing = null;
            m_PlayingId = null;
            if (m_Root != null) m_Root.SetActive(false);
            SetFrozen(false);
            onDone?.Invoke();
        }

        /// <summary>动态卡时长：取 A、B 文字中较长的一句，保证两边同时结束。</summary>
        float CardDuration(string a, string b)
        {
            var chars = Mathf.Max(a?.Length ?? 0, b?.Length ?? 0);
            return Mathf.Max(m_MinSeconds, m_BaseSeconds + chars * m_SecondsPerChar);
        }

        void SetFrozen(bool frozen)
        {
            if (m_Frozen == frozen) return;
            m_Frozen = frozen;
            FirstPersonController.FreezeCount += frozen ? 1 : -1;
        }

        // ───── 时长 ─────

        static string TextFor(Intertitle.Card card, PlayerRole role)
        {
            if (role == PlayerRole.B && !string.IsNullOrEmpty(card.textB)) return card.textB;
            return card.textA;
        }

        /// <summary>单张卡的时长：两人文字中较长的那句决定，保证两边同时结束。</summary>
        float CardDuration(Intertitle.Card card)
        {
            if (card.duration > 0f) return card.duration;
            var a = card.textA ?? "";
            var b = string.IsNullOrEmpty(card.textB) ? a : card.textB;
            var chars = Mathf.Max(a.Length, b.Length);
            return Mathf.Max(m_MinSeconds, m_BaseSeconds + chars * m_SecondsPerChar);
        }

        float TotalDuration(Intertitle title)
        {
            var total = title.PlayCastIntro && m_CastIntro != null ? m_CastIntro.Duration : 0f;
            foreach (var card in title.Cards) total += CardDuration(card);
            return total;
        }
    }
}
