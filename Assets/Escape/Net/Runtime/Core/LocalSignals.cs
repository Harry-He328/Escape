using System;

namespace Escape.Net
{
    /// <summary>本机玩家发出的交流信号来自哪里。</summary>
    public enum SignalSource
    {
        Panel = 0,        // 四键面板
        SignalLamp = 1,   // 场景里的发光机关
        CameraLamp = 2,   // 监控摄像头上的红绿灯
    }

    /// <summary>
    /// 本机玩家"发了一次信号"的统一通知（只在发出的那台电脑上触发）。
    /// 只表示发生了一次，不包含、也不应该被用来解读信号的含义。供"发够几次信号就推进"之类的条件使用。
    /// </summary>
    public static class LocalSignals
    {
        public static event Action<SignalSource> Sent;

        public static void Raise(SignalSource source) => Sent?.Invoke(source);
    }
}
