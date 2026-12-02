using System.Collections;
using UnityEngine;

namespace Escape.Net
{
    /// <summary>
    /// 关卡里"到某个时机就做某件事"的通用触发器（字幕卡、任务更新等继承它）。
    ///
    /// 触发方式：
    ///   Manual          只由代码调用 Fire()
    ///   EventBegin      指定的事件开始时（主机判断）
    ///   EventBeginDelay 指定的事件开始后过 Delay 秒（期间事件结束则取消）
    ///   ZoneEnter       本机玩家走进本物体上的 Trigger 碰撞体。若指定了事件，只在该事件进行中有效
    ///
    /// EventBegin / EventBeginDelay 只在主机上触发；ZoneEnter 在走进区域的那台电脑上触发。
    /// 子类在 OnFire 里决定是本机处理还是转给主机。
    /// </summary>
    public abstract class LevelTrigger : MonoBehaviour
    {
        public enum TriggerMode
        {
            Manual = 0,
            EventBegin = 1,
            EventBeginDelay = 2,
            ZoneEnter = 3,
        }

        [Header("触发")]
        [SerializeField] TriggerMode m_Trigger = TriggerMode.Manual;
        [Tooltip("EventBegin / EventBeginDelay：在哪个事件开始时触发。ZoneEnter：只在该事件进行中有效（留空表示不限）")]
        [SerializeField] GameEvent m_Event;
        [Tooltip("EventBeginDelay：事件开始后等待的秒数")]
        [SerializeField] float m_Delay;
        [Tooltip("ZoneEnter：哪个角色走进区域才触发")]
        [SerializeField] RoleFilter m_ZoneRole = RoleFilter.Any;

        Coroutine m_DelayRoutine;

        public TriggerMode Trigger => m_Trigger;
        public GameEvent Event => m_Event;

        /// <summary>立即触发（任意一方可调用）。</summary>
        public void Fire() => OnFire();

        protected abstract void OnFire();

        protected virtual void OnEnable()
        {
            GameSession.LevelStarted += OnLevelStarted;
            GameSession.EventStarted += OnEventStarted;
        }

        protected virtual void OnDisable()
        {
            GameSession.LevelStarted -= OnLevelStarted;
            GameSession.EventStarted -= OnEventStarted;
            m_DelayRoutine = null;
        }

        void OnLevelStarted(LevelEntry level)
        {
            var s = GameSession.Instance;
            if (s != null) OnEventStarted(s.EventIndex);
        }

        void OnEventStarted(int index)
        {
            var s = GameSession.Instance;
            if (s == null || !s.IsServer || m_Event == null || m_Event.Index != index) return;

            if (m_Trigger == TriggerMode.EventBegin)
                Fire();
            else if (m_Trigger == TriggerMode.EventBeginDelay)
            {
                if (m_DelayRoutine != null) StopCoroutine(m_DelayRoutine);
                m_DelayRoutine = StartCoroutine(FireAfterDelay(index));
            }
        }

        IEnumerator FireAfterDelay(int eventIndex)
        {
            yield return new WaitForSeconds(m_Delay);
            m_DelayRoutine = null;
            var s = GameSession.Instance;
            if (s != null && s.IsPlaying && s.EventIndex == eventIndex) Fire();
        }

        void OnTriggerEnter(Collider other)
        {
            if (m_Trigger != TriggerMode.ZoneEnter) return;
            var player = other.GetComponentInParent<NetPlayer>();
            var s = GameSession.Instance;
            if (player == null || player != NetPlayer.Local || s == null || !s.IsPlaying) return;
            if (!m_ZoneRole.Allows(s.LocalRole)) return;
            if (m_Event != null && !m_Event.IsRunning) return;
            Fire();
        }
    }
}
