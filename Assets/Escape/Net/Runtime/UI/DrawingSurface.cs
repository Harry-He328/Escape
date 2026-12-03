using System;
using System.Collections.Generic;
using UnityEngine;

namespace Escape.Net
{
    /// <summary>画板上的四种图案（与面板一致）。</summary>
    public enum StampType
    {
        Left = 0,
        Right = 1,
        Red = 2,
        Green = 3,
    }

    /// <summary>一张画：若干个图案，位置以画布中心为原点、按画布尺寸归一化（-0.5 ~ 0.5）。</summary>
    [Serializable]
    public class DrawingData
    {
        [Serializable]
        public class Item
        {
            public int t;   // StampType
            public float x;
            public float y;
            public float s = 1f;
            public float r;
        }

        public List<Item> items = new List<Item>();
    }

    /// <summary>
    /// 一块画布：根据模板生成图案、读写 DrawingData。画板（编辑）和查看器（只读）共用。
    /// 模板是画布下隐藏的子物体，顺序：左箭头、右箭头、红、绿。
    /// </summary>
    public class DrawingSurface : MonoBehaviour
    {
        [Tooltip("图案模板（隐藏），顺序：左箭头、右箭头、红、绿")]
        [SerializeField] RectTransform[] m_Templates = new RectTransform[4];
        [Tooltip("生成的图案放在这里（一般就是画布本身）")]
        [SerializeField] RectTransform m_Content;

        readonly List<DrawingStamp> m_Stamps = new List<DrawingStamp>();

        public RectTransform Content => m_Content != null ? m_Content : (RectTransform)transform;
        public IReadOnlyList<DrawingStamp> Stamps => m_Stamps;

        public DrawingStamp Add(StampType type, Vector2 normalized, float scale, float rotation)
        {
            var index = (int)type;
            if (index < 0 || index >= m_Templates.Length || m_Templates[index] == null) return null;

            var rt = Instantiate(m_Templates[index], Content);
            rt.gameObject.SetActive(true);
            var stamp = rt.GetComponent<DrawingStamp>();
            if (stamp == null) stamp = rt.gameObject.AddComponent<DrawingStamp>();
            stamp.Init(this, type);
            stamp.SetNormalized(normalized);
            stamp.Scale = scale;
            stamp.Rotation = rotation;
            m_Stamps.Add(stamp);
            return stamp;
        }

        public void Remove(DrawingStamp stamp)
        {
            if (stamp == null) return;
            m_Stamps.Remove(stamp);
            Destroy(stamp.gameObject);
        }

        public void Clear()
        {
            foreach (var s in m_Stamps)
                if (s != null) Destroy(s.gameObject);
            m_Stamps.Clear();
        }

        public DrawingData Save()
        {
            var data = new DrawingData();
            foreach (var s in m_Stamps)
            {
                if (s == null) continue;
                var p = s.Normalized;
                data.items.Add(new DrawingData.Item { t = (int)s.Type, x = p.x, y = p.y, s = s.Scale, r = s.Rotation });
            }
            return data;
        }

        public void Load(DrawingData data)
        {
            Clear();
            if (data == null || data.items == null) return;
            foreach (var it in data.items)
                Add((StampType)it.t, new Vector2(it.x, it.y), it.s, it.r);
        }

        /// <summary>画布内的局部坐标 → 归一化坐标。</summary>
        public Vector2 ToNormalized(Vector2 local)
        {
            var size = Content.rect.size;
            return new Vector2(size.x > 0 ? local.x / size.x : 0f, size.y > 0 ? local.y / size.y : 0f);
        }

        /// <summary>归一化坐标 → 画布内的局部坐标。</summary>
        public Vector2 ToLocal(Vector2 normalized)
        {
            var size = Content.rect.size;
            return new Vector2(normalized.x * size.x, normalized.y * size.y);
        }
    }
}
