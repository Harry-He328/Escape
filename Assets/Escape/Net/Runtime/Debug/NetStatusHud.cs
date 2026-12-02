using System.Collections.Generic;
using UnityEngine;

namespace Escape.Net
{
    /// <summary>
    /// 临时状态界面：当前关卡、你的角色、能否说话、交互提示、事件提示。
    /// 只用于测试联网层，正式界面做好后可删除或替换。
    /// </summary>
    public class NetStatusHud : MonoBehaviour
    {
        struct Toast
        {
            public string text;
            public float until;
        }

        readonly List<Toast> m_Toasts = new List<Toast>();
        string m_Revealed = "";
        bool m_Finished;

        void OnEnable()
        {
            GameSession.LevelStarted += OnLevelStarted;
            GameSession.LevelFailed += OnLevelFailed;
            GameSession.LocalRoleChanged += OnRoleChanged;
            GameSession.RunFinished += OnRunFinished;
            ExitSync.LocalPressSent += OnLocalPress;
            ExitSync.SyncMissed += OnSyncMissed;
            ExitSync.ExitOpened += OnExitOpened;
            PrivateChoices.LocalSubmitted += OnSubmitted;
            PrivateChoices.Revealed += OnRevealed;
        }

        void OnDisable()
        {
            GameSession.LevelStarted -= OnLevelStarted;
            GameSession.LevelFailed -= OnLevelFailed;
            GameSession.LocalRoleChanged -= OnRoleChanged;
            GameSession.RunFinished -= OnRunFinished;
            ExitSync.LocalPressSent -= OnLocalPress;
            ExitSync.SyncMissed -= OnSyncMissed;
            ExitSync.ExitOpened -= OnExitOpened;
            PrivateChoices.LocalSubmitted -= OnSubmitted;
            PrivateChoices.Revealed -= OnRevealed;
        }

        void Show(string text, float seconds = 2.5f)
        {
            Debug.Log("[Escape.Net] " + text);
            m_Toasts.Add(new Toast { text = text, until = Time.unscaledTime + seconds });
        }

        void OnLevelStarted(LevelEntry level)
        {
            m_Finished = false;
            m_Revealed = "";
            var s = GameSession.Instance;
            Show($"进入：{level?.displayName}　你是 {s.LocalRole}　{(s.TalkAllowed ? "本关可以说话" : "本关禁止交流")}", 3.5f);
        }

        void OnLevelFailed(LevelEntry level, string reason) => Show($"失败：{reason}，即将从当前事件重开", 3f);
        void OnRoleChanged(PlayerRole role) => Show($"角色交换！你现在是 {role}", 3f);
        void OnRunFinished()
        {
            m_Finished = true;
            Debug.Log("[Escape.Net] 所有关卡已结束");
        }
        void OnLocalPress() => Show("你按下了出口按钮", 1.5f);
        void OnSyncMissed() => Show("两人没有同时按下，请重新对齐", 2.5f);
        void OnExitOpened() => Show("两人同时按下，出口打开！", 2.5f);
        void OnSubmitted(string key, int value) => Show($"已提交隐藏选择 {key} = {value}（对方看不到）", 2f);

        void OnRevealed(string key, int? a, int? b)
        {
            m_Revealed = $"公布 {key}：A = {(a.HasValue ? a.Value.ToString() : "未提交")}，B = {(b.HasValue ? b.Value.ToString() : "未提交")}";
            Debug.Log("[Escape.Net] " + m_Revealed);
        }

        void OnGUI()
        {
            var session = GameSession.Instance;
            if (session == null) return;
            NetGui.Begin();

            // 字幕卡播放时不画任何界面（IMGUI 会盖在字幕卡上面）
            if (IntertitlePlayer.Instance != null && IntertitlePlayer.Instance.IsPlaying) return;

            // 左上角：任务栏（临时外观）
            var board = TaskBoard.Instance;
            var task = board != null ? board.LocalTask : "";
            if (session.IsPlaying && !string.IsNullOrEmpty(task))
            {
                var updated = Time.unscaledTime - board.LocalChangedAt < 2f;
                var header = updated ? "任务（已更新）" : "任务";
                var content = header + "\n" + task;
                var height = NetGui.Box.CalcHeight(new GUIContent(content), 380f);
                GUI.Box(new Rect(12, 12, 380, height + 8), content, NetGui.Box);
            }

            // 准星与交互提示
            var player = NetPlayer.Local;
            if (player != null && player.CanAct)
            {
                GUI.Label(new Rect(Screen.width / 2f - 10, Screen.height / 2f - 14, 20, 28), "+", NetGui.Center);
                var it = player.Interactor;
                if (it != null && it.Target != null)
                {
                    var text = it.TargetUsable ? $"[E] {it.Target.Prompt}" : (it.TargetBlockReason ?? "");
                    if (!string.IsNullOrEmpty(text))
                        GUI.Label(new Rect(Screen.width / 2f - 300, Screen.height / 2f + 30, 600, 40), text, NetGui.Center);
                }
            }

            // 中下方：事件提示
            m_Toasts.RemoveAll(t => t.until < Time.unscaledTime);
            var y = Screen.height - 80f;
            for (var i = m_Toasts.Count - 1; i >= 0; i--)
            {
                GUI.Label(new Rect(Screen.width / 2f - 400, y, 800, 36), m_Toasts[i].text, NetGui.Center);
                y -= 38f;
            }

            if (m_Finished)
                GUI.Box(new Rect(Screen.width / 2f - 200, Screen.height / 2f - 50, 400, 100), "所有关卡已结束\n（主机按 F5 可从头再来）", NetGui.Box);

            if (session.IsServer)
            {
                var ctx = LevelContext.Current;
                var ev = ctx != null ? ctx.CurrentEvent : null;
                var eventInfo = ctx != null && ctx.EventCount > 0
                    ? $"事件 {session.EventIndex + 1}/{ctx.EventCount} {ev?.Title}　你是 {session.LocalRole}　"
                    : "";
                GUI.Label(new Rect(12, Screen.height - 34, 1400, 30),
                    eventInfo + "调试：F4 上一个事件  F5 重开当前事件  F6 下一个事件  F7 模拟失败  F8 交换角色  F9 公布隐藏选择 test");
            }
        }

        static string StateText(SessionState s)
        {
            switch (s)
            {
                case SessionState.Loading: return "加载中";
                case SessionState.Playing: return "进行中";
                case SessionState.Failed: return "失败，即将重开";
                case SessionState.Completed: return "过关";
                case SessionState.Finished: return "全部结束";
                default: return "未开始";
            }
        }
    }
}
