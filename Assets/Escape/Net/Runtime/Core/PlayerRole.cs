namespace Escape.Net
{
    /// <summary>关卡内的角色。每关由配置决定主机是 A 还是 B，另一人自动是另一个。</summary>
    public enum PlayerRole
    {
        A = 0,
        B = 1,
    }

    /// <summary>交互物/逻辑允许哪个角色使用。</summary>
    public enum RoleFilter
    {
        Any = 0,
        OnlyA = 1,
        OnlyB = 2,
    }

    /// <summary>会话（整局游戏）的当前状态，由主机决定。</summary>
    public enum SessionState : byte
    {
        Idle = 0,       // 尚未开始
        Loading = 1,    // 正在卸载/加载关卡
        Playing = 2,    // 关卡进行中
        Failed = 3,     // 关卡失败，即将重开
        Completed = 4,  // 关卡完成，即将进入下一关
        Finished = 5,   // 所有关卡已结束
    }

    public static class RoleUtil
    {
        public static PlayerRole Other(this PlayerRole role) => role == PlayerRole.A ? PlayerRole.B : PlayerRole.A;

        public static bool Allows(this RoleFilter filter, PlayerRole role)
        {
            switch (filter)
            {
                case RoleFilter.OnlyA: return role == PlayerRole.A;
                case RoleFilter.OnlyB: return role == PlayerRole.B;
                default: return true;
            }
        }
    }
}
