using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Escape.Net
{
    /// <summary>
    /// 一组字幕卡（默片的全屏文字卡）。放在关卡场景里，按触发方式由主机统一播放，两人同时看到。
    /// 每张卡可以给 A、B 写不同的文字（心理描写）；B 的文字留空表示和 A 相同。
    ///
    /// 触发方式：
    ///   Manual          只由代码调用 Play()
    ///   EventBegin      指定的事件开始时
    ///   EventBeginDelay 指定的事件开始后过 Delay 秒（期间事件结束则取消）
    ///   ZoneEnter       玩家走进本物体上的 Trigger 碰撞体（检查点）。若指定了事件，只在该事件进行中有效
    ///
    /// 同一组字幕卡在一次关卡加载中只播放一次；失败重开后是否再播放由 Replay On Restart 决定。
    /// </summary>
    public class Intertitle : MonoBehaviour
    {
        [Serializable]
        public class Card
        {
            [TextArea(2, 6)] public string textA = "";
            [Tooltip("留空表示和 A 相同")]
            [TextArea(2, 6)] public string textB = "";
            [Tooltip("停留秒数；0 表示按字数自动计算")]
            public float duration;
        }

        public enum TriggerMode
        {
            Manual = 0,
            EventBegin = 1,
            EventBeginDelay = 2,
            ZoneEnter = 3,
        }

        static readonly List<Intertitle> s_All = new List<Intertitle>();

        [Tooltip("唯一标识，两台电脑靠它找到同一组字幕卡")]
        [SerializeField] string m_Id = "title";

        [SerializeField] List<Card> m_Cards = new List<Card>();

        [Header("触发")]
        [SerializeField] TriggerMode m_Trigger = TriggerMode.Manual;
        [Tooltip("EventBegin / EventBeginDelay：在哪个事件开始时播放。ZoneEnter：只在该事件进行中有效（留空表示不限）")]
        [SerializeField] GameEvent m_Event;
        [Tooltip("EventBeginDelay：事件开始后等待的秒数")]
        [SerializeField] float m_Delay;
        [Tooltip("ZoneEnter：哪个角色走进区域才触发")]
        [SerializeField] RoleFilter m_ZoneRole = RoleFilter.Any;

        [Tooltip("失败重开后是否再播放一次")]
        [SerializeField] bool m_ReplayOnRestart = true;

        Coroutine m_DelayRoutine;

        public string Id => m_Id;
        public IReadOnlyList<Card> Cards => m_Cards;
        public bool ReplayOnRestart => m_ReplayOnRestart;

        public static Intertitle Find(string id)
        {
            foreach (var t in s_All)
                if (t != null && t.m_Id == id) return t;
            return null;
        }

        /// <summary>任意一方调用：请求播放这组字幕卡（由主机决定是否播放）。</summary>
        public void Play()
        {
            if (IntertitlePlayer.Instance != null) IntertitlePlayer.Instance.Request(m_Id);
        }

        void OnEnable()
        {
            s_All.Add(this);
            GameSession.LevelStarted += OnLevelStarted;
            GameSession.EventStarted += OnEventStarted;
        }

        void OnDisable()
        {
            s_All.Remove(this);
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
                Play();
            else if (m_Trigger == TriggerMode.EventBeginDelay)
            {
                if (m_DelayRoutine != null) StopCoroutine(m_DelayRoutine);
                m_DelayRoutine = StartCoroutine(PlayAfterDelay(index));
            }
        }

        IEnumerator PlayAfterDelay(int eventIndex)
        {
            yield return new WaitForSeconds(m_Delay);
            m_DelayRoutine = null;
            var s = GameSession.Instance;
            if (s != null && s.IsPlaying && s.EventIndex == eventIndex) Play();
        }

        void OnTriggerEnter(Collider other)
        {
            if (m_Trigger != TriggerMode.ZoneEnter) return;
            var player = other.GetComponentInParent<NetPlayer>();
            var s = GameSession.Instance;
            if (player == null || player != NetPlayer.Local || s == null || !s.IsPlaying) return;
            if (!m_ZoneRole.Allows(s.LocalRole)) return;
            if (m_Event != null && !m_Event.IsRunning) return;
            Play();
        }
    }
}
