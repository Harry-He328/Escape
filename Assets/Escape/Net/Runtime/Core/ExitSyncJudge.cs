namespace Escape.Net
{
    /// <summary>
    /// 出口"同时按下"的纯判定逻辑（不涉及网络，方便测试）。
    /// 时间统一使用两台电脑共享的服务器时间（秒）。
    /// </summary>
    public class ExitSyncJudge
    {
        public enum Result
        {
            Pending,   // 已记录，等待另一方
            Matched,   // 两人时间差在窗口内，成功
            Missed,    // 两人都按了但差太多，作废
        }

        readonly double m_Window;
        readonly double m_Grace;
        double? m_PressA;
        double? m_PressB;

        public ExitSyncJudge(double window, double grace)
        {
            m_Window = window;
            m_Grace = grace;
        }

        public bool HasPress(PlayerRole role) => (role == PlayerRole.A ? m_PressA : m_PressB).HasValue;

        public void Reset()
        {
            m_PressA = null;
            m_PressB = null;
        }

        /// <summary>记录一次按下。</summary>
        public Result Register(PlayerRole role, double pressTime)
        {
            if (role == PlayerRole.A) m_PressA = pressTime;
            else m_PressB = pressTime;

            if (!m_PressA.HasValue || !m_PressB.HasValue)
                return Result.Pending;

            var diff = m_PressA.Value - m_PressB.Value;
            if (diff < 0) diff = -diff;
            if (diff <= m_Window)
                return Result.Matched;

            // 时间差太大：两次都作废，两人需要重新对齐
            Reset();
            return Result.Missed;
        }

        /// <summary>
        /// 定期调用。只有一方按下、且已超过窗口 + 宽限时间仍没等到另一方时，作废并返回 true。
        /// </summary>
        public bool Expire(double now)
        {
            var limit = m_Window + m_Grace;
            if (m_PressA.HasValue && !m_PressB.HasValue && now - m_PressA.Value > limit)
            {
                m_PressA = null;
                return true;
            }
            if (m_PressB.HasValue && !m_PressA.HasValue && now - m_PressB.Value > limit)
            {
                m_PressB = null;
                return true;
            }
            return false;
        }
    }
}
