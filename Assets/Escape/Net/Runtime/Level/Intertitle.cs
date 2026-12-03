using System;
using System.Collections.Generic;
using UnityEngine;

namespace Escape.Net
{
    /// <summary>
    /// 一组字幕卡（默片的全屏文字卡）。放在关卡场景里，按触发方式由主机统一播放，两人同时看到。
    /// 每张卡可以给 A、B 写不同的文字（心理描写）；B 的文字留空表示和 A 相同。
    /// 触发方式见 LevelTrigger。
    ///
    /// 同一组字幕卡在一次关卡加载中只播放一次；失败重开后是否再播放由 Replay On Restart 决定。
    /// </summary>
    public class Intertitle : LevelTrigger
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

        static readonly List<Intertitle> s_All = new List<Intertitle>();

        [Tooltip("唯一标识，两台电脑靠它找到同一组字幕卡")]
        [SerializeField] string m_Id = "title";

        [SerializeField] List<Card> m_Cards = new List<Card>();

        [Tooltip("失败重开后是否再播放一次")]
        [SerializeField] bool m_ReplayOnRestart = true;

        [Tooltip("播完后完成 Event 指定的事件（例如开场字幕播完进入第一关）")]
        [SerializeField] bool m_CompleteEventWhenDone;

        [Tooltip("在这组字幕卡之前先播放开场演员表（CastIntro）")]
        [SerializeField] bool m_PlayCastIntro;

        public string Id => m_Id;
        public bool PlayCastIntro => m_PlayCastIntro;
        public IReadOnlyList<Card> Cards => m_Cards;
        public bool ReplayOnRestart => m_ReplayOnRestart;

        public static Intertitle Find(string id)
        {
            foreach (var t in s_All)
                if (t != null && t.m_Id == id) return t;
            return null;
        }

        /// <summary>任意一方调用：请求播放这组字幕卡（由主机决定是否播放）。</summary>
        public void Play() => Fire();

        protected override void OnFire()
        {
            if (IntertitlePlayer.Instance != null) IntertitlePlayer.Instance.Request(m_Id);
        }

        protected override void OnEnable()
        {
            base.OnEnable();
            s_All.Add(this);
            IntertitlePlayer.Finished += OnFinished;
        }

        protected override void OnDisable()
        {
            base.OnDisable();
            s_All.Remove(this);
            IntertitlePlayer.Finished -= OnFinished;
        }

        void OnFinished(string id)
        {
            if (m_CompleteEventWhenDone && id == m_Id && Event != null) Event.Complete();
        }
    }
}
