using UnityEngine;
using UnityEngine.InputSystem;

namespace Escape.Net
{
    /// <summary>
    /// 画板（编辑）：只能用四种图案（左箭头、右箭头、红、绿）拼画，可移动、缩放、旋转、删除，数量不限，不能改颜色。
    /// 拼好后发送给对方，对方的 DrawingViewer 显示。放在启动场景的界面里，由场景里的电脑（DrawingComputer）打开。
    ///
    /// 操作：点按钮添加图案；拖动移动；点选后滚轮缩放、Q / E 旋转、Delete 删除；Esc 或关闭按钮退出。
    /// 画的内容在同一次关卡加载内保留，重新加载（含失败重开）时清空。
    /// </summary>
    public class DrawingBoard : MonoBehaviour
    {
        public static DrawingBoard Instance { get; private set; }

        public const string Channel = "drawing";

        [SerializeField] GameObject m_Root;
        [SerializeField] DrawingSurface m_Surface;
        [Tooltip("跟随选中图案的高亮框（放在画布下，可留空）")]
        [SerializeField] RectTransform m_SelectionFrame;

        [Header("按钮")]
        [SerializeField] UnityEngine.UI.Button m_AddLeft;
        [SerializeField] UnityEngine.UI.Button m_AddRight;
        [SerializeField] UnityEngine.UI.Button m_AddRed;
        [SerializeField] UnityEngine.UI.Button m_AddGreen;
        [SerializeField] UnityEngine.UI.Button m_Clear;
        [SerializeField] UnityEngine.UI.Button m_Send;
        [SerializeField] UnityEngine.UI.Button m_Close;

        [Header("文字（可留空）")]
        [Tooltip("参考说明，由打开画板的电脑提供")]
        [SerializeField] UnityEngine.UI.Text m_Reference;
        [Tooltip("状态提示，例如\"已发送\"")]
        [SerializeField] UnityEngine.UI.Text m_Status;

        [Header("操作")]
        [SerializeField] float m_ScrollScaleStep = 0.1f;
        [SerializeField] float m_RotateStep = 15f;

        DrawingStamp m_Selected;
        bool m_Open;
        int m_OpenedFrame;
        float m_StatusUntil;

        public bool IsOpen => m_Open;

        void Awake()
        {
            Instance = this;
            if (m_Root != null) m_Root.SetActive(false);

            Hook(m_AddLeft, () => AddStamp(StampType.Left));
            Hook(m_AddRight, () => AddStamp(StampType.Right));
            Hook(m_AddRed, () => AddStamp(StampType.Red));
            Hook(m_AddGreen, () => AddStamp(StampType.Green));
            Hook(m_Clear, ClearAll);
            Hook(m_Send, Send);
            Hook(m_Close, Close);
        }

        static void Hook(UnityEngine.UI.Button button, UnityEngine.Events.UnityAction action)
        {
            if (button != null) button.onClick.AddListener(action);
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (m_Open) FirstPersonController.InputBlockers--;
        }

        void OnEnable()
        {
            GameSession.LevelStarted += OnLevelStarted;
            GameSession.LevelFailed += OnLevelFailed;
        }

        void OnDisable()
        {
            GameSession.LevelStarted -= OnLevelStarted;
            GameSession.LevelFailed -= OnLevelFailed;
        }

        void OnLevelStarted(LevelEntry level)
        {
            Close();
            if (m_Surface != null) m_Surface.Clear();
            Select(null);
        }

        void OnLevelFailed(LevelEntry level, string reason) => Close();

        // ───── 打开 / 关闭 ─────

        /// <summary>打开画板。reference 为参考说明（可为空）。</summary>
        public void Open(string reference)
        {
            if (m_Reference != null) m_Reference.text = reference ?? "";
            if (m_Open) return;
            m_Open = true;
            m_OpenedFrame = Time.frameCount;
            if (m_Root != null) m_Root.SetActive(true);
            FirstPersonController.InputBlockers++;
            SetStatus("");
        }

        public void Close()
        {
            if (!m_Open) return;
            m_Open = false;
            if (m_Root != null) m_Root.SetActive(false);
            FirstPersonController.InputBlockers--;
        }

        // ───── 编辑 ─────

        void AddStamp(StampType type)
        {
            if (m_Surface == null) return;
            var stamp = m_Surface.Add(type, Vector2.zero, 1f, 0f);
            if (stamp == null) return;
            stamp.Editable = true;
            stamp.Pressed = Select;
            Select(stamp);
        }

        void ClearAll()
        {
            if (m_Surface != null) m_Surface.Clear();
            Select(null);
        }

        void Select(DrawingStamp stamp)
        {
            m_Selected = stamp;
            if (stamp != null) stamp.Rect.SetAsLastSibling();
        }

        void Send()
        {
            var s = GameSession.Instance;
            if (s == null || m_Surface == null) return;
            s.SendToPartner(Channel, JsonUtility.ToJson(m_Surface.Save()));
            SetStatus("Sent");
        }

        void SetStatus(string text)
        {
            if (m_Status == null) return;
            m_Status.text = text;
            m_StatusUntil = Time.unscaledTime + 2f;
        }

        void Update()
        {
            if (m_Status != null && m_Status.text.Length > 0 && Time.unscaledTime > m_StatusUntil)
                m_Status.text = "";

            if (!m_Open) return;
            var s = GameSession.Instance;
            if (s == null || !s.IsPlaying || (IntertitlePlayer.Instance != null && IntertitlePlayer.Instance.IsPlaying))
            {
                Close();
                return;
            }

            if (Time.frameCount == m_OpenedFrame) return;

            var kb = Keyboard.current;
            var mouse = Mouse.current;
            if (kb != null && kb.escapeKey.wasPressedThisFrame)
            {
                Close();
                return;
            }

            if (m_Selected != null)
            {
                if (mouse != null)
                {
                    var scroll = mouse.scroll.ReadValue().y;
                    if (Mathf.Abs(scroll) > 0.01f)
                        m_Selected.Scale += Mathf.Sign(scroll) * m_ScrollScaleStep * Mathf.Max(1f, m_Selected.Scale);
                }
                if (kb != null)
                {
                    if (kb.qKey.wasPressedThisFrame) m_Selected.Rotation += m_RotateStep;
                    if (kb.eKey.wasPressedThisFrame) m_Selected.Rotation -= m_RotateStep;
                    if (kb.deleteKey.wasPressedThisFrame || kb.backspaceKey.wasPressedThisFrame)
                    {
                        m_Surface.Remove(m_Selected);
                        Select(null);
                    }
                }
            }

            UpdateSelectionFrame();
        }

        void UpdateSelectionFrame()
        {
            if (m_SelectionFrame == null) return;
            var show = m_Selected != null;
            if (m_SelectionFrame.gameObject.activeSelf != show) m_SelectionFrame.gameObject.SetActive(show);
            if (!show) return;

            var r = m_Selected.Rect;
            m_SelectionFrame.anchorMin = m_SelectionFrame.anchorMax = new Vector2(0.5f, 0.5f);
            m_SelectionFrame.anchoredPosition = r.anchoredPosition;
            m_SelectionFrame.sizeDelta = r.rect.size * m_Selected.Scale + new Vector2(12f, 12f);
            m_SelectionFrame.localEulerAngles = r.localEulerAngles;
            // 高亮框放在选中图案的下面一层
            m_SelectionFrame.SetSiblingIndex(Mathf.Max(0, r.GetSiblingIndex() - 1));
        }
    }
}
