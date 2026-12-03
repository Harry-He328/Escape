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
            Show($"Entering: {level?.displayName}   You are {s.LocalRole}   {(s.TalkAllowed ? "Talking allowed" : "No talking")}", 3.5f);
        }

        void OnLevelFailed(LevelEntry level, string reason)
        {
            // 有人死亡时由死亡字幕卡表现，这里不再提示
            var s = GameSession.Instance;
            if (s != null && s.FailVictim.HasValue) return;
            Show($"Failed: {reason}. Restarting this event...", 3f);
        }
        void OnRoleChanged(PlayerRole role) => Show($"Roles swapped! You are now {role}", 3f);
        void OnRunFinished()
        {
            m_Finished = true;
            Debug.Log("[Escape.Net] 所有关卡已结束");
        }
        void OnLocalPress() => Show("You pressed the exit button", 1.5f);
        void OnSyncMissed() => Show("Not pressed together. Try again.", 2.5f);
        void OnExitOpened() => Show("Pressed together. The exit opens!", 2.5f);
        void OnSubmitted(string key, int value) => Show($"Secret choice submitted: {key} = {value} (hidden from the other player)", 2f);

        void OnRevealed(string key, int? a, int? b)
        {
            m_Revealed = $"Revealed {key}: A = {(a.HasValue ? a.Value.ToString() : "none")}, B = {(b.HasValue ? b.Value.ToString() : "none")}";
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
                var header = updated ? "TASK (updated)" : "TASK";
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
                GUI.Box(new Rect(Screen.width / 2f - 200, Screen.height / 2f - 50, 400, 100), "All levels finished.\n(Host: press any F key to start over)", NetGui.Box);

            if (session.IsServer)
            {
                var ctx = LevelContext.Current;
                var ev = ctx != null ? ctx.CurrentEvent : null;
                var eventInfo = ctx != null && ctx.EventCount > 0
                    ? $"Event {session.EventIndex} {ev?.Title}   You are {session.LocalRole}   "
                    : "";
                GUI.Label(new Rect(12, Screen.height - 34, 1600, 30), eventInfo + "Debug: " + JumpKeysText(ctx));
            }
        }

        /// <summary>"F12 开场  F1 进入公司  F2 没穿工装 …"，和 NetDebugHotkeys 的按键一致。</summary>
        static string JumpKeysText(LevelContext ctx)
        {
            if (ctx == null || ctx.EventCount == 0) return "";
            var sb = new System.Text.StringBuilder();
            var count = Mathf.Min(ctx.EventCount, 12);
            for (var i = 0; i < count; i++)
            {
                var ev = ctx.GetEvent(i);
                sb.Append(i == 0 ? "F12" : "F" + i).Append(' ').Append(ev != null ? ev.Title : "?").Append("  ");
            }
            return sb.ToString();
        }

        static string StateText(SessionState s)
        {
            switch (s)
            {
                case SessionState.Loading: return "Loading";
                case SessionState.Playing: return "Playing";
                case SessionState.Failed: return "Failed, restarting";
                case SessionState.Completed: return "Cleared";
                case SessionState.Finished: return "All finished";
                default: return "Not started";
            }
        }
    }
}
