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
            public string note = "开局";
            public Transform spawnA;
            public Transform spawnB;
        }

        public static LevelContext Current { get; private set; }

        [SerializeField] List<SpawnPhase> m_SpawnPhases = new List<SpawnPhase>();

        [Tooltip("勾选后出口一开始是锁住的，需要关卡逻辑在主机上调用 ExitSync.Instance.ServerSetLocked(false) 解锁")]
        [SerializeField] bool m_ExitLockedAtStart;

        public bool ExitLockedAtStart => m_ExitLockedAtStart;
        public int SpawnPhaseCount => m_SpawnPhases.Count;

        void Awake() => Current = this;

        void OnDestroy()
        {
            if (Current == this) Current = null;
        }

        public Transform GetSpawn(PlayerRole role, int phase)
        {
            if (m_SpawnPhases.Count == 0) return null;
            var p = m_SpawnPhases[Mathf.Clamp(phase, 0, m_SpawnPhases.Count - 1)];
            return role == PlayerRole.A ? p.spawnA : p.spawnB;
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
