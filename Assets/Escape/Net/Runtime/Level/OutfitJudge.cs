using UnityEngine;

namespace Escape.Net
{
    /// <summary>
    /// 换衣即判定：指定事件进行中，指定角色第一次穿上某件衣服时立即判定一次（之后再换不再判定）。
    ///   穿对了：触发 On Right（例如开门的步骤触发器）
    ///   穿错了：触发 On Wrong（例如天花板压下来的步骤触发器）
    /// 在穿衣服的那台电脑上判定，触发器再交给主机同步给两人。重开关卡后重新判定。
    /// </summary>
    public class OutfitJudge : MonoBehaviour
    {
        [Tooltip("在哪个事件中有效")]
        [SerializeField] GameEvent m_Event;
        [Tooltip("判定哪个角色")]
        [SerializeField] RoleFilter m_Role = RoleFilter.OnlyA;
        [Tooltip("正确的穿着编号")]
        [SerializeField] int m_CorrectOutfit;
        [Tooltip("穿对时触发")]
        [SerializeField] LevelTrigger m_OnRight;
        [Tooltip("穿错时触发")]
        [SerializeField] LevelTrigger m_OnWrong;

        int m_JudgedForLoad = -1;

        void OnEnable() => NetPlayer.OutfitChanged += OnOutfitChanged;
        void OnDisable() => NetPlayer.OutfitChanged -= OnOutfitChanged;

        void OnOutfitChanged(NetPlayer player, int outfit)
        {
            var s = GameSession.Instance;
            if (player == null || player != NetPlayer.Local || s == null || !s.IsPlaying) return;
            if (!m_Role.Allows(s.LocalRole)) return;
            if (m_Event != null && !m_Event.IsRunning) return;
            if (outfit == NetPlayer.NoOutfit) return;
            if (m_JudgedForLoad == s.LoadCounter) return;

            m_JudgedForLoad = s.LoadCounter;
            var trigger = outfit == m_CorrectOutfit ? m_OnRight : m_OnWrong;
            if (trigger != null) trigger.Fire();
        }
    }
}
