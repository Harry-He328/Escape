using UnityEngine;

namespace Escape.Net
{
    /// <summary>
    /// 更衣室门口的检查区（Trigger）：指定角色穿着衣服走进这里时判定。没穿任何衣服时不判定（例如刚进更衣室时经过这里）。
    ///   穿对了：勾选 Complete When Right 时完成事件（一般放在门外）
    ///   穿错了：勾选 Trap When Wrong 时触发 On Wrong（例如关门、天花板压下来的步骤触发器）；没填 On Wrong 则直接死亡（一般放在门内）
    /// 只在指定事件进行中有效。
    /// </summary>
    [RequireComponent(typeof(Collider))]
    public class OutfitExitCheck : MonoBehaviour
    {
        [Tooltip("在哪个事件中有效；完成时也完成这个事件")]
        [SerializeField] GameEvent m_Event;
        [Tooltip("检查哪个角色")]
        [SerializeField] RoleFilter m_Role = RoleFilter.OnlyA;
        [Tooltip("正确的穿着编号")]
        [SerializeField] int m_CorrectOutfit;
        [SerializeField] string m_FailReason = "Wrong uniform";
        [SerializeField] bool m_CompleteWhenRight = true;
        [SerializeField] bool m_TrapWhenWrong = true;
        [Tooltip("穿错时触发（可留空）")]
        [SerializeField] LevelTrigger m_OnWrong;

        void OnTriggerEnter(Collider other)
        {
            var player = other.GetComponentInParent<NetPlayer>();
            var s = GameSession.Instance;
            if (player == null || player != NetPlayer.Local || s == null || !s.IsPlaying) return;
            if (!m_Role.Allows(s.LocalRole)) return;
            if (m_Event != null && !m_Event.IsRunning) return;
            if (player.Outfit == NetPlayer.NoOutfit) return;

            if (player.Outfit == m_CorrectOutfit)
            {
                if (m_CompleteWhenRight && m_Event != null) m_Event.Complete();
            }
            else if (m_TrapWhenWrong)
            {
                if (m_OnWrong != null) m_OnWrong.Fire();
                else s.RequestFail(m_FailReason, s.LocalRole);
            }
        }
    }
}
