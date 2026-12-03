using UnityEngine;

namespace Escape.Net
{
    /// <summary>
    /// 关卡中的一个事件（例如"进入公司""没穿工装"）。事件按 LevelContext 里的列表顺序依次进行，
    /// 由主机调用 Complete 进入下一个。两台电脑上的 GameEvent 都会收到 Begin / End 等回调。
    ///
    /// 失败或调试跳转时，场景会重新加载并从当前事件开始：排在前面的事件会直接套用"已完成"状态
    /// （ApplyCompletedState），保证世界状态和正常玩到这里一致。
    ///
    /// 编排：开始时、完成后各一串步骤（等几秒 → 开门 / 关门 / 显示 / 隐藏 / 触发），完成后再等 Delay After 秒
    /// 才开始下一个事件。事件进行中的编排用 StepTrigger。复杂的事件逻辑继承本类重写回调。
    /// </summary>
    public class GameEvent : MonoBehaviour
    {
        [Tooltip("事件唯一标识，代码里用它判断当前是哪个事件")]
        [SerializeField] string m_Id = "event";

        [Tooltip("显示用名称（调试界面）")]
        [SerializeField] string m_Title = "Event";

        [Header("出生点（可选）")]
        [Tooltip("从本事件开始（包括失败重开）时 A 的位置。留空则沿用 LevelContext 的出生点")]
        [SerializeField] Transform m_SpawnA;
        [Tooltip("从本事件开始（包括失败重开）时 B 的位置。留空则沿用 LevelContext 的出生点")]
        [SerializeField] Transform m_SpawnB;

        [Header("任务（事件开始时设置，留空表示没有任务）")]
        [TextArea(1, 3)] [SerializeField] string m_TaskA = "";
        [TextArea(1, 3)] [SerializeField] string m_TaskB = "";

        [Header("穿着（勾选后，事件开始时设置两人的穿着；-1 = 没穿工装）")]
        [SerializeField] bool m_SetOutfits;
        [SerializeField] int m_OutfitA = NetPlayer.NoOutfit;
        [SerializeField] int m_OutfitB = NetPlayer.NoOutfit;

        [Header("面板（勾选 = 本事件中这个角色的四键面板没电，不能发也看不到对方的信号）")]
        [SerializeField] bool m_PanelOffA;
        [SerializeField] bool m_PanelOffB;

        [Tooltip("只在本事件进行中启用的物体（触发区、提示物等）")]
        [SerializeField] GameObject[] m_ActiveDuring = new GameObject[0];

        [Header("编排（每一步：等几秒，再开门 / 关门 / 显示 / 隐藏 / 触发）")]
        [Tooltip("事件开始后依次执行")]
        [SerializeField] EventStep[] m_OnBegin = new EventStep[0];
        [Tooltip("事件完成后依次执行")]
        [SerializeField] EventStep[] m_OnComplete = new EventStep[0];
        [Tooltip("完成后等几秒再开始下一个事件（最后一个事件则是结束本关前等待）")]
        [SerializeField] float m_DelayAfter;

        Coroutine m_BeginRoutine;

        public string Id => m_Id;
        public string Title => m_Title;
        public float DelayAfter => m_DelayAfter;
        /// <summary>在 LevelContext 事件列表中的序号（由 LevelContext 设置）。</summary>
        public int Index { get; internal set; } = -1;
        /// <summary>本机上是否正在进行。</summary>
        public bool IsRunning { get; private set; }

        protected bool IsServer => GameSession.Instance != null && GameSession.Instance.IsServer;

        public Transform GetSpawn(PlayerRole role) => role == PlayerRole.A ? m_SpawnA : m_SpawnB;

        /// <summary>任意一方调用：报告本事件完成。只有在本事件正在进行时才生效。</summary>
        public void Complete()
        {
            if (GameSession.Instance != null) GameSession.Instance.RequestCompleteEvent(Index);
        }

        // ───── 由 LevelContext 调用 ─────

        /// <summary>场景加载后，对尚未开始的事件调用：把"进行中"的物体先关掉。</summary>
        internal void ResetToPending()
        {
            IsRunning = false;
            SetAll(m_ActiveDuring, false);
        }

        /// <summary>从后面的事件开始时，对前面的事件调用：快进补上两串步骤，直接套用完成后的状态。</summary>
        internal void ApplyCompletedState()
        {
            IsRunning = false;
            SetAll(m_ActiveDuring, false);
            EventStep.RunInstant(m_OnBegin);
            EventStep.RunInstant(m_OnComplete);
            OnAppliedCompleted();
        }

        internal void Begin()
        {
            IsRunning = true;
            SetAll(m_ActiveDuring, true);
            if (IsServer && TaskBoard.Instance != null) TaskBoard.Instance.SetBoth(m_TaskA, m_TaskB);
            if (IsServer && m_SetOutfits)
            {
                var a = NetPlayer.FindByRole(PlayerRole.A);
                var b = NetPlayer.FindByRole(PlayerRole.B);
                if (a != null) a.ServerSetOutfit(m_OutfitA);
                if (b != null) b.ServerSetOutfit(m_OutfitB);
            }
            ApplyPanelPower();
            m_BeginRoutine = StartCoroutine(EventStep.Run(m_OnBegin));
            OnBegin();
        }

        internal void End()
        {
            if (!IsRunning) return;
            IsRunning = false;
            if (m_BeginRoutine != null) StopCoroutine(m_BeginRoutine);
            m_BeginRoutine = null;
            SetAll(m_ActiveDuring, false);
            StartCoroutine(EventStep.Run(m_OnComplete));
            if ((m_PanelOffA || m_PanelOffB) && CommPanel.Instance != null) CommPanel.Instance.SetLocalEnabled(true);
            OnEnd();
        }

        void OnEnable() => GameSession.LocalRoleChanged += OnLocalRoleChanged;
        void OnDisable() => GameSession.LocalRoleChanged -= OnLocalRoleChanged;

        void OnLocalRoleChanged(PlayerRole role)
        {
            if (IsRunning) ApplyPanelPower();
        }

        /// <summary>按本机角色设置本机面板有没有电（两台电脑各自执行）。</summary>
        void ApplyPanelPower()
        {
            if (!m_PanelOffA && !m_PanelOffB) return;
            var s = GameSession.Instance;
            if (s == null || CommPanel.Instance == null) return;
            var off = s.LocalRole == PlayerRole.A ? m_PanelOffA : m_PanelOffB;
            CommPanel.Instance.SetLocalEnabled(!off);
        }

        // ───── 子类可重写（两台电脑都会调用；只在主机上执行的逻辑用 IsServer 判断） ─────

        /// <summary>事件开始。</summary>
        protected virtual void OnBegin() { }

        /// <summary>事件正常完成。</summary>
        protected virtual void OnEnd() { }

        /// <summary>从后面的事件开始时，本事件被直接视为已完成。</summary>
        protected virtual void OnAppliedCompleted() { }

        static void SetAll(GameObject[] objects, bool active)
        {
            if (objects == null) return;
            foreach (var go in objects)
                if (go != null) go.SetActive(active);
        }
    }
}
