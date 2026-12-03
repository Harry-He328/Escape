using UnityEngine;
using UnityEngine.InputSystem;

namespace Escape.Net
{
    /// <summary>
    /// 主机上的调试快捷键：按下即重新加载本关并从对应事件开始，前面的事件全部快进（门、穿着、位置等都跟上）。
    /// 编号和设计文档一致：F1 ~ F11 = 事件 1 ~ 11，F12 = 事件 0（开场）。全部关卡结束后，按任意一个则从头开始。
    /// </summary>
    public class NetDebugHotkeys : MonoBehaviour
    {
        void Update()
        {
            var s = GameSession.Instance;
            var kb = Keyboard.current;
            if (s == null || !s.IsServer || kb == null) return;

            var index = PressedEventIndex(kb);
            if (index < 0) return;

            if (s.State == SessionState.Finished)
            {
                s.StartRun(0);
                return;
            }

            var ctx = LevelContext.Current;
            if (ctx == null || index >= ctx.EventCount) return;
            s.JumpToEvent(index);
        }

        static int PressedEventIndex(Keyboard kb)
        {
            if (kb.f12Key.wasPressedThisFrame) return 0;
            if (kb.f1Key.wasPressedThisFrame) return 1;
            if (kb.f2Key.wasPressedThisFrame) return 2;
            if (kb.f3Key.wasPressedThisFrame) return 3;
            if (kb.f4Key.wasPressedThisFrame) return 4;
            if (kb.f5Key.wasPressedThisFrame) return 5;
            if (kb.f6Key.wasPressedThisFrame) return 6;
            if (kb.f7Key.wasPressedThisFrame) return 7;
            if (kb.f8Key.wasPressedThisFrame) return 8;
            if (kb.f9Key.wasPressedThisFrame) return 9;
            if (kb.f10Key.wasPressedThisFrame) return 10;
            if (kb.f11Key.wasPressedThisFrame) return 11;
            return -1;
        }
    }
}
