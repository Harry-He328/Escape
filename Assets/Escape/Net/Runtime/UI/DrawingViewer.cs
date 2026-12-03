using UnityEngine;
using UnityEngine.InputSystem;

namespace Escape.Net
{
    /// <summary>
    /// 查看对方发来的画（只读）。收到新画时自动显示，按 Tab 收起 / 再打开。
    /// 放在启动场景的界面里；重新加载关卡（含失败重开）时清空。
    /// </summary>
    public class DrawingViewer : MonoBehaviour
    {
        [SerializeField] GameObject m_Root;
        [SerializeField] DrawingSurface m_Surface;
        [SerializeField] Key m_ToggleKey = Key.Tab;

        bool m_HasDrawing;
        bool m_Visible;

        void Awake()
        {
            if (m_Root != null) m_Root.SetActive(false);
        }

        void OnEnable()
        {
            GameSession.MessageFromPartner += OnPartnerMessage;
            GameSession.LevelStarted += OnLevelStarted;
        }

        void OnDisable()
        {
            GameSession.MessageFromPartner -= OnPartnerMessage;
            GameSession.LevelStarted -= OnLevelStarted;
        }

        void OnLevelStarted(LevelEntry level)
        {
            if (m_Surface != null) m_Surface.Clear();
            m_HasDrawing = false;
            m_Visible = false;
        }

        void OnPartnerMessage(string channel, string payload)
        {
            if (channel != DrawingBoard.Channel || m_Surface == null) return;
            m_Surface.Load(JsonUtility.FromJson<DrawingData>(payload));
            m_HasDrawing = true;
            m_Visible = true;
        }

        void Update()
        {
            var s = GameSession.Instance;
            var kb = Keyboard.current;
            if (m_HasDrawing && kb != null && m_ToggleKey != Key.None && kb[m_ToggleKey].wasPressedThisFrame)
                m_Visible = !m_Visible;

            var show = m_HasDrawing && m_Visible && s != null && s.IsPlaying
                       && (DrawingBoard.Instance == null || !DrawingBoard.Instance.IsOpen)
                       && (IntertitlePlayer.Instance == null || !IntertitlePlayer.Instance.IsPlaying);
            if (m_Root != null && m_Root.activeSelf != show) m_Root.SetActive(show);
        }
    }
}
