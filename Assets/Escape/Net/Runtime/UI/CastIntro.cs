using System.Collections;
using UnityEngine;

namespace Escape.Net
{
    /// <summary>
    /// 开场演员表（默片式）：整张卡从黑场淡入（标题和边框），三行演员依次淡入，停留，再淡出到黑场。
    /// 演员行用和卡片底色相同的遮罩盖住，遮罩淡出即"亮相"，所以只需要一张完整的演员表图片。
    /// 由 IntertitlePlayer 在播放勾选了 Play Cast Intro 的字幕卡之前调用；时长固定，两台电脑同时开始、同时结束。
    /// </summary>
    public class CastIntro : MonoBehaviour
    {
        [Tooltip("整个演员表界面（黑底 + 卡片），播放时显示")]
        [SerializeField] GameObject m_Root;
        [Tooltip("卡片（图片 + 遮罩），始终不透明")]
        [SerializeField] CanvasGroup m_Card;
        [Tooltip("盖在卡片最上面的黑幕：淡出 = 从黑场淡入，淡入 = 淡出到黑场。" +
                 "用黑幕而不是改卡片透明度，避免半透明时遮罩下的演员透出来")]
        [SerializeField] CanvasGroup m_Blackout;
        [Tooltip("按出场顺序排列的演员行遮罩，淡出即亮相")]
        [SerializeField] CanvasGroup[] m_RowCovers = new CanvasGroup[0];

        [Header("时间（秒）")]
        [SerializeField] float m_FadeIn = 1.5f;
        [Tooltip("卡片淡入后，到第一位演员亮相前的停顿")]
        [SerializeField] float m_BeforeRows = 0.6f;
        [Tooltip("每位演员亮相的间隔")]
        [SerializeField] float m_RowInterval = 1.2f;
        [Tooltip("每位演员淡入的时长")]
        [SerializeField] float m_RowFade = 0.8f;
        [Tooltip("全部亮相后的停留")]
        [SerializeField] float m_Hold = 2.5f;
        [SerializeField] float m_FadeOut = 1.5f;

        /// <summary>整段演员表的总时长（两台电脑按同样的值计算）。</summary>
        public float Duration =>
            m_FadeIn + m_BeforeRows + Mathf.Max(0, m_RowCovers.Length - 1) * m_RowInterval
            + (m_RowCovers.Length > 0 ? m_RowFade : 0f) + m_Hold + m_FadeOut;

        void Awake()
        {
            if (m_Root != null) m_Root.SetActive(false);
        }

        /// <summary>把演员表挂到指定的画布（和字幕卡同一个 Screen Space - Camera 画布，才能吃到默片后处理）。</summary>
        public void UseCardCanvas(Canvas canvas)
        {
            if (m_Root == null || canvas == null) return;
            if (m_Root.transform.parent != canvas.transform)
                m_Root.transform.SetParent(canvas.transform, false);
        }

        /// <summary>播放一遍演员表（协程），播完隐藏。</summary>
        public IEnumerator Play()
        {
            SetAlpha(m_Card, 1f);
            SetAlpha(m_Blackout, 1f);
            foreach (var cover in m_RowCovers) SetAlpha(cover, 1f);
            if (m_Root != null) m_Root.SetActive(true);

            yield return Fade(m_Blackout, 1f, 0f, m_FadeIn);
            yield return new WaitForSecondsRealtime(m_BeforeRows);

            for (var i = 0; i < m_RowCovers.Length; i++)
            {
                StartCoroutine(Fade(m_RowCovers[i], 1f, 0f, m_RowFade));
                yield return new WaitForSecondsRealtime(i < m_RowCovers.Length - 1 ? m_RowInterval : m_RowFade);
            }

            yield return new WaitForSecondsRealtime(m_Hold);
            yield return Fade(m_Blackout, 0f, 1f, m_FadeOut);

            if (m_Root != null) m_Root.SetActive(false);
        }

        /// <summary>中途停止（关卡重开等）。</summary>
        public void Stop()
        {
            StopAllCoroutines();
            if (m_Root != null) m_Root.SetActive(false);
        }

        static IEnumerator Fade(CanvasGroup group, float from, float to, float seconds)
        {
            if (group == null) yield break;
            var t = 0f;
            while (t < seconds)
            {
                t += Time.unscaledDeltaTime;
                group.alpha = Mathf.Lerp(from, to, Mathf.Clamp01(t / seconds));
                yield return null;
            }
            group.alpha = to;
        }

        static void SetAlpha(CanvasGroup group, float alpha)
        {
            if (group != null) group.alpha = alpha;
        }
    }
}
