using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Escape.Net
{
    /// <summary>
    /// 一层门（例如入口的第一层 3 扇门）。同一层共用门后的同一块区域，平时是空的；
    /// 打开某扇门时，按对错在这块区域生成对应的空间预制体（对 = 通道，错 = 大海 / 虚空等）。
    ///
    /// 由主机判定：一层只能开一扇门，开过之后其余的门锁住。开错门后身后的墙（PusherWall）推过来，
    /// 碰到 B 即死亡；B 自己走进门后的空间会碰到 FailZone，同样死亡。Wrong Fail Delay 秒后兜底判定死亡。
    /// 两台电脑收到同样的结果后各自生成空间，失败重开时随场景一起销毁。
    /// </summary>
    public class PortalDoorGroup : MonoBehaviour
    {
        public enum DoorColor
        {
            Red = 0,
            Green = 1,
            Yellow = 2,
            Blue = 3,
        }

        /// <summary>门上的箭头方向（以 B 面对门时为准）。</summary>
        public enum ArrowDir
        {
            None = 0,
            Left = 1,
            Right = 2,
            Up = 3,
            Down = 4,
        }

        [Serializable]
        public class DoorLook
        {
            public DoorColor color;
            public ArrowDir arrow;
        }

        /// <summary>一组组合：每扇门的样子（顺序同 Doors）和正确的门。</summary>
        [Serializable]
        public class Variant
        {
            public List<DoorLook> doors = new List<DoorLook>();
            public int correct;
        }

        static readonly List<PortalDoorGroup> s_All = new List<PortalDoorGroup>();
        // 主机上记录每个门组上次用的组合，场景重新加载后依然保留，用来轮换
        static readonly Dictionary<string, int> s_LastVariant = new Dictionary<string, int>();

        const string k_RequestChannel = "portal_req";
        const string k_OpenChannel = "portal_open";
        const string k_VariantChannel = "portal_variant";

        [Tooltip("唯一标识，两台电脑靠它找到同一层门")]
        [SerializeField] string m_Id = "layer";

        [Tooltip("这一层的门，按 B 看过去从左到右排列，顺序就是序号（0 开始）")]
        [SerializeField] List<PortalDoor> m_Doors = new List<PortalDoor>();

        [Header("答案")]
        [Tooltip("没有设置组合时使用：正确的门的序号")]
        [SerializeField] int m_CorrectIndex;

        [Header("组合（每次加载 / 失败重开时由主机轮换到下一组）")]
        [Tooltip("预设的组合。为空时门保持场景里的样子，答案用 Correct Index")]
        [SerializeField] List<Variant> m_Variants = new List<Variant>();
        [Tooltip("门板颜色材质，顺序：红、绿、黄、蓝")]
        [SerializeField] Material[] m_ColorMaterials = new Material[4];
        [Tooltip("深色门板上的箭头材质")]
        [SerializeField] Material m_ArrowLight;
        [Tooltip("浅色（黄）门板上的箭头材质")]
        [SerializeField] Material m_ArrowDark;

        [Header("门后空间")]
        [Tooltip("门后区域的位置，生成的空间预制体对齐到这里")]
        [SerializeField] Transform m_SpaceAnchor;
        [Tooltip("开对门时生成的空间（通往下一段的通道）")]
        [SerializeField] GameObject m_CorrectSpace;
        [Tooltip("开错门时生成的空间（每次从中随机选一个，例如大海、虚空）")]
        [SerializeField] GameObject[] m_WrongSpaces = new GameObject[0];
        [Tooltip("开错门后从身后推过来的墙（可留空）")]
        [SerializeField] PusherWall m_Pusher;
        [Tooltip("兜底：开错门后过多少秒，B 还没死就直接判定 B 死亡")]
        [SerializeField] float m_WrongFailDelay = 4.5f;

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

        // ───── 组合 ─────

        void OnLevelStarted(LevelEntry level)
        {
            var s = GameSession.Instance;
            if (s == null || !s.IsServer || m_Variants.Count == 0) return;

            // 轮换到下一组（第一次是第 0 组）
            var next = s_LastVariant.TryGetValue(m_Id, out var last) ? (last + 1) % m_Variants.Count : 0;
            s_LastVariant[m_Id] = next;
            s.Broadcast(k_VariantChannel, $"{m_Id}|{next}");
        }

        void ApplyVariant(int index)
        {
            if (index < 0 || index >= m_Variants.Count) return;
            var v = m_Variants[index];
            for (var i = 0; i < m_Doors.Count && i < v.doors.Count; i++)
            {
                var door = m_Doors[i];
                var look = v.doors[i];
                if (door == null || look == null) continue;
                var c = (int)look.color;
                var slab = c >= 0 && c < m_ColorMaterials.Length ? m_ColorMaterials[c] : null;
                var arrowMat = look.color == DoorColor.Yellow ? m_ArrowDark : m_ArrowLight;
                door.ApplyLook(slab, arrowMat, look.arrow, Describe(look));
            }
            m_Correct = Mathf.Clamp(v.correct, 0, Mathf.Max(0, m_Doors.Count - 1));
        }

        static string Describe(DoorLook look)
        {
            string color;
            switch (look.color)
            {
                case DoorColor.Red: color = "Red"; break;
                case DoorColor.Green: color = "Green"; break;
                case DoorColor.Yellow: color = "Yellow"; break;
                default: color = "Blue"; break;
            }
            switch (look.arrow)
            {
                case ArrowDir.Left: return color + ", arrow LEFT";
                case ArrowDir.Right: return color + ", arrow RIGHT";
                case ArrowDir.Up: return color + ", arrow UP";
                case ArrowDir.Down: return color + ", arrow DOWN";
                default: return color;
            }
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
            var space = correct || m_WrongSpaces.Length == 0 ? -1 : UnityEngine.Random.Range(0, m_WrongSpaces.Length);
            s.Broadcast(k_OpenChannel, $"{m_Id}|{index}|{space}");

            if (!correct) StartCoroutine(FailAfterDelay(s.LoadCounter));
        }

        IEnumerator FailAfterDelay(int loadCounter)
        {
            yield return new WaitForSeconds(m_WrongFailDelay);
            var s = GameSession.Instance;
            if (s != null && s.IsPlaying && s.LoadCounter == loadCounter) s.FailLevel("Opened the wrong door", PlayerRole.B);
        }

        void OnServerMessage(string channel, string payload)
        {
            if (channel == k_VariantChannel)
            {
                if (TryParse(payload, out var id, out var variant, out _) && id == m_Id)
                    ApplyVariant(variant);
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
            if (index != m_Correct && m_Pusher != null) m_Pusher.Push();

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
