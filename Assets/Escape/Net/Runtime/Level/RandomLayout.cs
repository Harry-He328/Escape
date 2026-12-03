using System.Collections.Generic;
using UnityEngine;

namespace Escape.Net
{
    /// <summary>
    /// 多套布局随机选一套（例如黑暗迷宫里隐形坑的位置）。每次加载 / 失败重开时由主机随机选一套，
    /// 尽量不和上一次相同，两台电脑启用同一套，其余禁用。
    /// 每套布局是一个物体（下面放 FailZone 等），拖进 Layouts 列表即可。
    /// </summary>
    public class RandomLayout : MonoBehaviour
    {
        const string k_Channel = "layout";

        // 主机上记录每组上次用的布局，场景重新加载后依然保留
        static readonly Dictionary<string, int> s_Last = new Dictionary<string, int>();

        [Tooltip("唯一标识，两台电脑靠它找到同一组布局")]
        [SerializeField] string m_Id = "layout";
        [SerializeField] List<GameObject> m_Layouts = new List<GameObject>();

        public int Current { get; private set; } = -1;

        void Awake() => Apply(0);

        void OnEnable()
        {
            GameSession.LevelStarted += OnLevelStarted;
            GameSession.MessageFromServer += OnServerMessage;
        }

        void OnDisable()
        {
            GameSession.LevelStarted -= OnLevelStarted;
            GameSession.MessageFromServer -= OnServerMessage;
        }

        void OnLevelStarted(LevelEntry level)
        {
            var s = GameSession.Instance;
            if (s == null || !s.IsServer || m_Layouts.Count == 0) return;

            var pick = Random.Range(0, m_Layouts.Count);
            if (m_Layouts.Count > 1 && s_Last.TryGetValue(m_Id, out var last) && pick == last)
                pick = (pick + 1 + Random.Range(0, m_Layouts.Count - 1)) % m_Layouts.Count;
            s_Last[m_Id] = pick;
            s.Broadcast(k_Channel, $"{m_Id}|{pick}");
        }

        void OnServerMessage(string channel, string payload)
        {
            if (channel != k_Channel) return;
            var parts = payload.Split('|');
            if (parts.Length < 2 || parts[0] != m_Id || !int.TryParse(parts[1], out var index)) return;
            Apply(index);
        }

        void Apply(int index)
        {
            if (index < 0 || index >= m_Layouts.Count) return;
            Current = index;
            for (var i = 0; i < m_Layouts.Count; i++)
                if (m_Layouts[i] != null) m_Layouts[i].SetActive(i == index);
        }
    }
}
