using UnityEngine;
using UnityEngine.EventSystems;

namespace Escape.Net
{
    /// <summary>
    /// 画布上的一个图案。可编辑时（画板）点击选中、拖动移动；只读时（查看器）不响应。
    /// 根物体需要一个 Raycast Target 为 true 的 Graphic（可以是透明的 Image）才能被点到。
    /// </summary>
    public class DrawingStamp : MonoBehaviour, IPointerDownHandler, IDragHandler
    {
        const float k_MinScale = 0.2f;
        const float k_MaxScale = 6f;

        DrawingSurface m_Surface;
        RectTransform m_Rect;
        Vector2 m_DragOffset;

        public StampType Type { get; private set; }

        /// <summary>按下时通知（画板用来选中）。</summary>
        public System.Action<DrawingStamp> Pressed;

        /// <summary>是否可以被选中和拖动。</summary>
        public bool Editable { get; set; }

        public RectTransform Rect => m_Rect != null ? m_Rect : (m_Rect = (RectTransform)transform);

        public Vector2 Normalized => m_Surface != null ? m_Surface.ToNormalized(Rect.anchoredPosition) : Vector2.zero;

        public float Scale
        {
            get => Rect.localScale.x;
            set
            {
                var s = Mathf.Clamp(value, k_MinScale, k_MaxScale);
                Rect.localScale = new Vector3(s, s, 1f);
            }
        }

        public float Rotation
        {
            get => Rect.localEulerAngles.z;
            set => Rect.localEulerAngles = new Vector3(0f, 0f, value);
        }

        internal void Init(DrawingSurface surface, StampType type)
        {
            m_Surface = surface;
            Type = type;
            // 生成时锚点和中心都放在画布中心，坐标以中心为原点
            Rect.anchorMin = Rect.anchorMax = new Vector2(0.5f, 0.5f);
            Rect.pivot = new Vector2(0.5f, 0.5f);
        }

        public void SetNormalized(Vector2 normalized)
        {
            if (m_Surface == null) return;
            var n = new Vector2(Mathf.Clamp(normalized.x, -0.5f, 0.5f), Mathf.Clamp(normalized.y, -0.5f, 0.5f));
            Rect.anchoredPosition = m_Surface.ToLocal(n);
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            if (!Editable || m_Surface == null) return;
            Pressed?.Invoke(this);
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(m_Surface.Content, eventData.position,
                    eventData.pressEventCamera, out var local))
                m_DragOffset = Rect.anchoredPosition - local;
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (!Editable || m_Surface == null) return;
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(m_Surface.Content, eventData.position,
                    eventData.pressEventCamera, out var local))
                SetNormalized(m_Surface.ToNormalized(local + m_DragOffset));
        }
    }
}
