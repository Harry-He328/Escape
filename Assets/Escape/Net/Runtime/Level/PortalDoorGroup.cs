using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Escape.Net
{
    /// <summary>
    /// 一层门（例如入口的第一层 3 扇门）。同一层共用门后的同一块区域，平时是空的；
    /// 打开某扇门时，按对错在这块区域生成对应的空间预制体（对 = 通道，错 = 大海 / 虚空等）。
    ///
    /// 由主机判定：一层只能开一扇门，开过之后其余的门锁住。开错门后玩家自己走进去会掉下去碰到
    /// 空间里的 FailZone；如果不进去，Wrong Fail Delay 秒后也判定失败。
    /// 两台电脑收到同样的结果后各自生成空间，失败重开时随场景一起销毁。
    /// </summary>
    public class PortalDoorGroup : MonoBehaviour
    {
        static readonly List<PortalDoorGroup> s_All = new List<PortalDoorGroup>();

        const string k_RequestChannel = "portal_req";
        const string k_OpenChannel = "portal_open";
        const string k_AnswerChannel = "portal_answer";

        [Tooltip("唯一标识，两台电脑靠它找到同一层门")]
        [SerializeField] string m_Id = "layer";

        [Tooltip("这一层的门，顺序就是序号（0 开始）")]
        [SerializeField] List<PortalDoor> m_Doors = new List<PortalDoor>();

        [Header("答案")]
        [Tooltip("正确的门的序号")]
        [SerializeField] int m_CorrectIndex;
        [Tooltip("勾选后每次加载（含失败重开）由主机随机选一扇正确的门")]
        [SerializeField] bool m_RandomizeEachAttempt;

        [Header("门后空间")]
        [Tooltip("门后区域的位置，生成的空间预制体对齐到这里")]
        [SerializeField] Transform m_SpaceAnchor;
        [Tooltip("开对门时生成的空间（通往下一段的通道）")]
        [SerializeField] GameObject m_CorrectSpace;
        [Tooltip("开错门时生成的空间（每次从中随机选一个，例如大海、虚空）")]
        [SerializeField] GameObject[] m_WrongSpaces = new GameObject[0];
        [Tooltip("开错门后，玩家没有掉下去的话，多少秒后判定失败")]
        [SerializeField] float m_WrongFailDelay = 3f;

        int m_Correct;
        bool m_Opened;

        public string Id => m_Id;
        public IReadOnlyList<PortalDoor> Doors => m_Doors;
        /// <summary>当前正确的门的序号（两台电脑一致）。</summary>
        public int CorrectIndex => m_Correct;
        /// <summary>这一层是否已经开过门。</summary>
        public bool IsResolved => m_Opened;

        public static IReadOnlyList<PortalDoorGroup> All => s_All;

        void Awake()
        {
            m_Correct = Mathf.Clamp(m_CorrectIndex, 0, Mathf.Max(0, m_Doors.Count - 1));
            for (var i = 0; i < m_Doors.Count; i++)
                if (m_Doors[i] != null) m_Doors[i].Bind(this, i);
        }

        void OnEnable()
        {
            s_All.Add(this);
            GameSession.MessageFromServer += OnServerMessage;
            GameSession.ServerMessageReceived += OnServerReceived;
            GameSession.LevelStarted += OnLevelStarted;
        }

        void OnDisable()
        {
            s_All.Remove(this);
            GameSession.MessageFromServer -= OnServerMessage;
            GameSession.ServerMessageReceived -= OnServerReceived;
            GameSession.LevelStarted -= OnLevelStarted;
        }

        // ───── 答案 ─────

        void OnLevelStarted(LevelEntry level)
        {
            var s = GameSession.Instance;
            if (s == null || !s.IsServer || !m_RandomizeEachAttempt || m_Doors.Count == 0) return;
            var pick = Random.Range(0, m_Doors.Count);
            s.Broadcast(k_AnswerChannel, $"{m_Id}|{pick}");
        }

        // ───── 开门 ─────

        /// <summary>任意一方调用：请求打开第 index 扇门（由主机判定）。</summary>
        public void RequestOpen(int index)
        {
            var s = GameSession.Instance;
            if (s == null) return;
            if (s.IsServer) ServerOpen(index);
            else s.SendToServer(k_RequestChannel, $"{m_Id}|{index}");
        }

        void OnServerReceived(string channel, string payload, ulong sender)
        {
            if (channel != k_RequestChannel || !TryParse(payload, out var id, out var index, out _)) return;
            if (id == m_Id) ServerOpen(index);
        }

        void ServerOpen(int index)
        {
            var s = GameSession.Instance;
            if (s == null || !s.IsServer || !s.IsPlaying || m_Opened) return;
            if (index < 0 || index >= m_Doors.Count) return;

            var correct = index == m_Correct;
            var space = correct || m_WrongSpaces.Length == 0 ? -1 : Random.Range(0, m_WrongSpaces.Length);
            s.Broadcast(k_OpenChannel, $"{m_Id}|{index}|{space}");

            if (!correct) StartCoroutine(FailAfterDelay(s.LoadCounter));
        }

        IEnumerator FailAfterDelay(int loadCounter)
        {
            yield return new WaitForSeconds(m_WrongFailDelay);
            var s = GameSession.Instance;
            if (s != null && s.IsPlaying && s.LoadCounter == loadCounter) s.FailLevel("开错了门");
        }

        void OnServerMessage(string channel, string payload)
        {
            if (channel == k_AnswerChannel)
            {
                if (TryParse(payload, out var id, out var pick, out _) && id == m_Id)
                    m_Correct = Mathf.Clamp(pick, 0, Mathf.Max(0, m_Doors.Count - 1));
                return;
            }

            if (channel != k_OpenChannel) return;
            if (!TryParse(payload, out var gid, out var index, out var space) || gid != m_Id) return;
            ShowOpened(index, space);
        }

        void ShowOpened(int index, int wrongSpace)
        {
            if (m_Opened) return;
            m_Opened = true;

            if (index >= 0 && index < m_Doors.Count && m_Doors[index] != null)
                m_Doors[index].ShowOpen();

            var prefab = wrongSpace < 0 ? m_CorrectSpace
                : wrongSpace < m_WrongSpaces.Length ? m_WrongSpaces[wrongSpace] : null;
            if (prefab != null && m_SpaceAnchor != null)
                Instantiate(prefab, m_SpaceAnchor.position, m_SpaceAnchor.rotation, m_SpaceAnchor);
        }

        static bool TryParse(string payload, out string id, out int a, out int b)
        {
            id = null;
            a = 0;
            b = 0;
            if (string.IsNullOrEmpty(payload)) return false;
            var parts = payload.Split('|');
            if (parts.Length < 2 || !int.TryParse(parts[1], out a)) return false;
            id = parts[0];
            if (parts.Length > 2) int.TryParse(parts[2], out b);
            return true;
        }
    }
}
