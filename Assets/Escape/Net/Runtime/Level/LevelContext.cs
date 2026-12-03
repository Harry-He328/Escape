using System;
using System.Collections.Generic;
using UnityEngine;

namespace Escape.Net
{
    /// <summary>
    /// 每个关卡场景必须有且只有一个。告诉联网层：A、B 的出生点在哪，出口一开始是否上锁。
    /// 一关可以有多组出生点（阶段），用于关卡中途交换角色后把两人放到新位置。
    /// </summary>
    public class LevelContext : MonoBehaviour
    {
        [Serializable]
        public class SpawnPhase
        {
            [Tooltip("备注，例如 \"开局\" / \"换角色后\"")]
            public string note = "Start";
            public Transform spawnA;
            public Transform spawnB;
        }

        public static LevelContext Current { get; private set; }

        [SerializeField] List<SpawnPhase> m_SpawnPhases = new List<SpawnPhase>();

        [Tooltip("勾选后出口一开始是锁住的，需要关卡逻辑在主机上调用 ExitSync.Instance.ServerSetLocked(false) 解锁")]
        [SerializeField] bool m_ExitLockedAtStart;

        [Tooltip("本关的事件，按顺序进行。最后一个事件完成后本关结束")]
        [SerializeField] List<GameEvent> m_Events = new List<GameEvent>();

        public bool ExitLockedAtStart => m_ExitLockedAtStart;
        public int SpawnPhaseCount => m_SpawnPhases.Count;
        public int EventCount => m_Events.Count;

        /// <summary>本机上当前正在进行的事件（没有则为 null）。</summary>
        public GameEvent CurrentEvent { get; private set; }

        public GameEvent GetEvent(int index) =>
            index >= 0 && index < m_Events.Count ? m_Events[index] : null;

        void Awake()
        {
            Current = this;
            for (var i = 0; i < m_Events.Count; i++)
                if (m_Events[i] != null) m_Events[i].Index = i;
        }

        void OnEnable()
        {
            GameSession.LevelStarted += OnLevelStarted;
            GameSession.EventStarted += OnEventStarted;
            GameSession.EventCompleted += OnEventCompleted;
        }

        void OnDisable()
        {
            GameSession.LevelStarted -= OnLevelStarted;
            GameSession.EventStarted -= OnEventStarted;
            GameSession.EventCompleted -= OnEventCompleted;
        }

        void OnDestroy()
        {
            if (Current == this) Current = null;
        }

        /// <summary>
        /// 出生点：当前事件指定了出生点就用事件的，否则用出生点阶段。
        /// </summary>
        public Transform GetSpawn(PlayerRole role, int phase, int eventIndex)
        {
            var ev = GetEvent(eventIndex);
            var fromEvent = ev != null ? ev.GetSpawn(role) : null;
            return fromEvent != null ? fromEvent : GetSpawn(role, phase);
        }

        public Transform GetSpawn(PlayerRole role, int phase)
        {
            if (m_SpawnPhases.Count == 0) return null;
            var p = m_SpawnPhases[Mathf.Clamp(phase, 0, m_SpawnPhases.Count - 1)];
            return role == PlayerRole.A ? p.spawnA : p.spawnB;
        }

        // ───── 事件推进（两台电脑各自执行） ─────

        void OnLevelStarted(LevelEntry level)
        {
            var session = GameSession.Instance;
            var start = session != null ? session.EventIndex : 0;

            for (var i = 0; i < m_Events.Count; i++)
            {
                var ev = m_Events[i];
                if (ev == null) continue;
                if (i < start) ev.ApplyCompletedState();
                else ev.ResetToPending();
            }

            CurrentEvent = null;
            BeginEvent(start);
        }

        void OnEventCompleted(int index)
        {
            if (CurrentEvent != null) CurrentEvent.End();
            CurrentEvent = null;
        }

        void OnEventStarted(int index)
        {
            if (CurrentEvent != null) CurrentEvent.End();
            CurrentEvent = null;
            BeginEvent(index);
        }

        void BeginEvent(int index)
        {
            var ev = GetEvent(index);
            if (ev == null) return;
            CurrentEvent = ev;
            Debug.Log($"[Escape.Net] 事件开始：{index + 1}/{m_Events.Count} {ev.Title}");
            ev.Begin();
        }

        /// <summary>打开本场景中所有 id 匹配的门（由 GameSession 在两台电脑上调用）。</summary>
        public void OpenDoor(string doorId)
        {
            foreach (var root in gameObject.scene.GetRootGameObjects())
            {
                foreach (var door in root.GetComponentsInChildren<NetDoor>(true))
                {
                    if (door.DoorId == doorId) door.Open();
                }
            }
        }

        void OnDrawGizmos()
        {
            foreach (var p in m_SpawnPhases)
            {
                DrawSpawn(p.spawnA, new Color(0.2f, 0.6f, 1f));
                DrawSpawn(p.spawnB, new Color(1f, 0.5f, 0.2f));
            }
        }

        static void DrawSpawn(Transform t, Color c)
        {
            if (t == null) return;
            Gizmos.color = c;
            Gizmos.DrawWireSphere(t.position + Vector3.up, 0.5f);
            Gizmos.DrawLine(t.position + Vector3.up, t.position + Vector3.up + t.forward);
        }
    }
}
