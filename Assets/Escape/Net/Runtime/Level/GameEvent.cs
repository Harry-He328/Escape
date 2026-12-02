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
    /// 简单的状态切换直接在 Inspector 里拖物体；复杂的事件逻辑继承本类重写回调。
    /// </summary>
    public class GameEvent : MonoBehaviour
    {
        [Tooltip("事件唯一标识，代码里用它判断当前是哪个事件")]
        [SerializeField] string m_Id = "event";

        [Tooltip("显示用名称（调试界面）")]
        [SerializeField] string m_Title = "事件";

        [Header("出生点（可选）")]
        [Tooltip("从本事件开始（包括失败重开）时 A 的位置。留空则沿用 LevelContext 的出生点")]
        [SerializeField] Transform m_SpawnA;
        [Tooltip("从本事件开始（包括失败重开）时 B 的位置。留空则沿用 LevelContext 的出生点")]
        [SerializeField] Transform m_SpawnB;

        [Header("任务（事件开始时设置，留空表示没有任务）")]
        [TextArea(1, 3)] [SerializeField] string m_TaskA = "";
        [TextArea(1, 3)] [SerializeField] string m_TaskB = "";

        [Header("状态切换")]
        [Tooltip("只在本事件进行中启用的物体（触发区、提示物等）")]
        [SerializeField] GameObject[] m_ActiveDuring = new GameObject[0];
        [Tooltip("本事件完成后启用的物体")]
        [SerializeField] GameObject[] m_EnableAfter = new GameObject[0];
        [Tooltip("本事件完成后隐藏的物体（例如已经打开的门）")]
        [SerializeField] GameObject[] m_DisableAfter = new GameObject[0];

        public string Id => m_Id;
        public string Title => m_Title;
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

        /// <summary>从后面的事件开始时，对前面的事件调用：直接套用完成后的状态。</summary>
        internal void ApplyCompletedState()
        {
            IsRunning = false;
            SetAll(m_ActiveDuring, false);
            SetAll(m_EnableAfter, true);
            SetAll(m_DisableAfter, false);
            OnAppliedCompleted();
        }

        internal void Begin()
        {
            IsRunning = true;
            SetAll(m_ActiveDuring, true);
            if (IsServer && TaskBoard.Instance != null) TaskBoard.Instance.SetBoth(m_TaskA, m_TaskB);
            OnBegin();
        }

        internal void End()
        {
            if (!IsRunning) return;
            IsRunning = false;
            SetAll(m_ActiveDuring, false);
            SetAll(m_EnableAfter, true);
            SetAll(m_DisableAfter, false);
            OnEnd();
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
