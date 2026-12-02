using UnityEngine;
using UnityEngine.InputSystem;

namespace Escape.Net
{
    /// <summary>
    /// 主机上的调试快捷键：
    /// F4 上一个事件 / F5 重开当前事件（全部结束后则从头开始） / F6 下一个事件 /
    /// F7 模拟失败 / F8 交换角色 / F9 公布隐藏选择 "test"
    /// </summary>
    public class NetDebugHotkeys : MonoBehaviour
    {
        [SerializeField] string m_RevealKey = "test";

        void Update()
        {
            var s = GameSession.Instance;
            var kb = Keyboard.current;
            if (s == null || !s.IsServer || kb == null) return;

            if (kb.f4Key.wasPressedThisFrame) s.JumpToEvent(s.EventIndex - 1);

            if (kb.f5Key.wasPressedThisFrame)
            {
                if (s.State == SessionState.Finished) s.StartRun(0);
                else s.RestartLevel();
            }

            if (kb.f6Key.wasPressedThisFrame)
            {
                if (s.IsPlaying) s.RequestCompleteEvent(s.EventIndex);
                else s.JumpToLevel(s.LevelIndex + 1);
            }

            if (kb.f7Key.wasPressedThisFrame) s.FailLevel("调试：模拟失败");

            if (kb.f8Key.wasPressedThisFrame)
            {
                var ctx = LevelContext.Current;
                var phases = ctx != null ? ctx.SpawnPhaseCount : 0;
                s.SwapRoles(phases > 1 ? (s.SpawnPhase + 1) % phases : -1);
            }

            if (kb.f9Key.wasPressedThisFrame && PrivateChoices.Instance != null)
                PrivateChoices.Instance.ServerReveal(m_RevealKey);
        }
    }
}
