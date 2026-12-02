using System;
using UnityEngine;

namespace Escape.Net
{
    /// <summary>
    /// 任务栏的数据：A、B 各自当前的任务文字。由主机保存并同步给两台电脑，每台电脑只显示自己角色的任务。
    /// 放在启动场景里，整局常驻。
    ///
    /// 每次关卡加载（含失败重开）时清空，然后由当前事件（GameEvent 的任务设置）和 TaskUpdate 重新设置。
    /// </summary>
    public class TaskBoard : MonoBehaviour
    {
        public static TaskBoard Instance { get; private set; }

        /// <summary>本机看到的任务发生变化（参数：新的任务文字，可能为空）。</summary>
        public static event Action<string> LocalTaskChanged;

        const string k_Channel = "task";
        const string k_RequestChannel = "task_req";

        /// <summary>对某个角色的任务做什么。</summary>
        public enum Change
        {
            Keep = 0,   // 不变
            Set = 1,    // 改为指定文字
            Clear = 2,  // 清空（没有任务）
        }

        [Serializable]
        struct Request
        {
            public Change a;
            public string textA;
            public Change b;
            public string textB;
        }

        string m_TaskA = "";
        string m_TaskB = "";
        string m_LastLocal = "";

        /// <summary>本机当前任务（空字符串表示没有任务）。</summary>
        public string LocalTask
        {
            get
            {
                var s = GameSession.Instance;
                if (s == null) return "";
                return s.LocalRole == PlayerRole.A ? m_TaskA : m_TaskB;
            }
        }

        /// <summary>本机任务最近一次变化的时间（Time.unscaledTime），用于界面提醒。</summary>
        public float LocalChangedAt { get; private set; } = -100f;

        void Awake() => Instance = this;

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        void OnEnable()
        {
            GameSession.MessageFromServer += OnServerMessage;
            GameSession.ServerMessageReceived += OnServerReceived;
            GameSession.LevelStarted += OnLevelStarted;
            GameSession.LocalRoleChanged += OnRoleChanged;
        }

        void OnDisable()
        {
            GameSession.MessageFromServer -= OnServerMessage;
            GameSession.ServerMessageReceived -= OnServerReceived;
            GameSession.LevelStarted -= OnLevelStarted;
            GameSession.LocalRoleChanged -= OnRoleChanged;
        }

        // ───── 修改任务（任意一方可调用，最终由主机执行） ─────

        /// <summary>修改 A、B 的任务。任意一方可调用，加入方会转给主机。</summary>
        public void Apply(Change a, string textA, Change b, string textB)
        {
            var s = GameSession.Instance;
            if (s == null) return;
            var req = new Request { a = a, textA = textA ?? "", b = b, textB = textB ?? "" };
            if (s.IsServer) ServerApply(req);
            else s.SendToServer(k_RequestChannel, JsonUtility.ToJson(req));
        }

        /// <summary>同时设置 A、B 的任务（空文字表示没有任务）。</summary>
        public void SetBoth(string textA, string textB) =>
            Apply(Change.Set, textA, Change.Set, textB);

        void OnServerReceived(string channel, string payload, ulong sender)
        {
            if (channel != k_RequestChannel) return;
            ServerApply(JsonUtility.FromJson<Request>(payload));
        }

        void ServerApply(Request req)
        {
            var s = GameSession.Instance;
            if (s == null || !s.IsServer) return;

            var a = Resolve(req.a, m_TaskA, req.textA);
            var b = Resolve(req.b, m_TaskB, req.textB);
            s.Broadcast(k_Channel, JsonUtility.ToJson(new Request { textA = a, textB = b }));
        }

        static string Resolve(Change change, string current, string text)
        {
            switch (change)
            {
                case Change.Set: return text ?? "";
                case Change.Clear: return "";
                default: return current;
            }
        }

        // ───── 同步（两台电脑） ─────

        void OnServerMessage(string channel, string payload)
        {
            if (channel != k_Channel) return;
            var state = JsonUtility.FromJson<Request>(payload);
            m_TaskA = state.textA ?? "";
            m_TaskB = state.textB ?? "";
            NotifyIfLocalChanged();
        }

        void OnLevelStarted(LevelEntry level)
        {
            // 新的一次加载：本机先清空，随后由事件重新设置
            m_TaskA = "";
            m_TaskB = "";
            NotifyIfLocalChanged();
        }

        void OnRoleChanged(PlayerRole role) => NotifyIfLocalChanged();

        void NotifyIfLocalChanged()
        {
            var now = LocalTask;
            if (now == m_LastLocal) return;
            m_LastLocal = now;
            LocalChangedAt = Time.unscaledTime;
            LocalTaskChanged?.Invoke(now);
        }
    }
}
