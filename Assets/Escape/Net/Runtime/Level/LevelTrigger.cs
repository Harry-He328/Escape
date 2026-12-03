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
    ///   SignalsSent     指定角色在事件进行中累计发出 Signal Count 次信号（面板、发光机关、摄像头灯都算）。
    ///                   只数次数，不看是什么信号。若指定了事件，事件开始时重新计数
    ///   ZoneLook        本机玩家站在本物体的 Trigger 区域里，并且视线正对 Look Target（射线检测）持续 Look Seconds 秒
    ///
    /// EventBegin / EventBeginDelay 只在主机上触发；ZoneEnter / SignalsSent 在玩家自己的那台电脑上触发。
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
            SignalsSent = 4,
            ZoneLook = 5,
        }

        [Header("触发")]
        [SerializeField] TriggerMode m_Trigger = TriggerMode.Manual;
        [Tooltip("EventBegin / EventBeginDelay：在哪个事件开始时触发。ZoneEnter：只在该事件进行中有效（留空表示不限）")]
        [SerializeField] GameEvent m_Event;
        [Tooltip("EventBeginDelay：事件开始后等待的秒数")]
        [SerializeField] float m_Delay;
        [Tooltip("ZoneEnter / ZoneLook：哪个角色才触发。SignalsSent：数哪个角色发的信号")]
        [SerializeField] RoleFilter m_ZoneRole = RoleFilter.Any;
        [Tooltip("SignalsSent：累计发出多少次信号后触发")]
        [SerializeField] int m_SignalCount = 3;
        [Tooltip("ZoneLook：要看着的碰撞体（非 Trigger）")]
        [SerializeField] Collider m_LookTarget;
        [Tooltip("ZoneLook：需要持续看着的秒数")]
        [SerializeField] float m_LookSeconds = 0.5f;

        Coroutine m_DelayRoutine;
        bool m_Inside;
        float m_LookedFor;
        bool m_LookFired;
        int m_SignalsSeen;
        bool m_SignalsFired;

        public TriggerMode Trigger => m_Trigger;
        public GameEvent Event => m_Event;

        /// <summary>立即触发（任意一方可调用）。</summary>
        public void Fire() => OnFire();

        protected abstract void OnFire();

        protected virtual void OnEnable()
        {
            GameSession.LevelStarted += OnLevelStarted;
            GameSession.EventStarted += OnEventStarted;
            LocalSignals.Sent += OnLocalSignal;
        }

        protected virtual void OnDisable()
        {
            GameSession.LevelStarted -= OnLevelStarted;
            GameSession.EventStarted -= OnEventStarted;
            LocalSignals.Sent -= OnLocalSignal;
            m_DelayRoutine = null;
        }

        void OnLevelStarted(LevelEntry level)
        {
            var s = GameSession.Instance;
            if (s != null) OnEventStarted(s.EventIndex);
        }

        void OnEventStarted(int index)
        {
            if (m_Event != null && m_Event.Index == index)
            {
                m_SignalsSeen = 0;
                m_SignalsFired = false;
            }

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

        void OnLocalSignal(SignalSource source)
        {
            if (m_Trigger != TriggerMode.SignalsSent || m_SignalsFired) return;
            var s = GameSession.Instance;
            if (s == null || !s.IsPlaying || !m_ZoneRole.Allows(s.LocalRole)) return;
            if (m_Event != null && !m_Event.IsRunning) return;
            if (++m_SignalsSeen < Mathf.Max(1, m_SignalCount)) return;
            m_SignalsFired = true;
            Fire();
        }

        void OnTriggerEnter(Collider other)
        {
            if (m_Trigger == TriggerMode.ZoneLook && IsLocalPlayer(other)) m_Inside = true;
            if (m_Trigger != TriggerMode.ZoneEnter || !IsLocalPlayer(other) || !CanFireLocally()) return;
            Fire();
        }

        void OnTriggerExit(Collider other)
        {
            if (IsLocalPlayer(other)) m_Inside = false;
        }

        protected virtual void Update()
        {
            if (m_Trigger != TriggerMode.ZoneLook || m_LookFired || !m_Inside || m_LookTarget == null) return;
            var player = NetPlayer.Local;
            if (player == null || !CanFireLocally() || FirstPersonController.InputSuspended)
            {
                m_LookedFor = 0f;
                return;
            }

            var eye = player.Camera.transform;
            var looking = Physics.Raycast(eye.position, eye.forward, out var hit, 10f, ~0, QueryTriggerInteraction.Ignore)
                          && hit.collider == m_LookTarget;
            m_LookedFor = looking ? m_LookedFor + Time.deltaTime : 0f;
            if (m_LookedFor < m_LookSeconds) return;
            m_LookFired = true;
            Fire();
        }

        static bool IsLocalPlayer(Collider other)
        {
            var player = other.GetComponentInParent<NetPlayer>();
            return player != null && player == NetPlayer.Local;
        }

        bool CanFireLocally()
        {
            var s = GameSession.Instance;
            if (s == null || !s.IsPlaying || !m_ZoneRole.Allows(s.LocalRole)) return false;
            return m_Event == null || m_Event.IsRunning;
        }
    }
}
