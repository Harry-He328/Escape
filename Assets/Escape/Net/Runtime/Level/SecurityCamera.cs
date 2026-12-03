using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace Escape.Net
{
    /// <summary>
    /// 场景里的监控摄像头。由监控台（MonitorConsole）控制：左右转动、亮红灯 / 绿灯，两台电脑同步。
    /// 摄像头机身上可以放自发光物体，在黑暗里也看得见（例如 B 被困储藏室时）。
    ///
    /// 画面：Feed Camera 平时关闭，只有在监控台上看着这台摄像头时才在本机渲染到贴图上。
    /// 转动的是 Pivot（通常是机身 + Feed Camera 的父物体），绕自身 Y 轴，在初始朝向 ± Yaw Limit 之间。
    /// </summary>
    public class SecurityCamera : MonoBehaviour
    {
        const string k_Channel = "seccam";
        const float k_SendInterval = 0.08f;

        static readonly List<SecurityCamera> s_All = new List<SecurityCamera>();

        [Tooltip("唯一标识，两台电脑靠它找到同一台摄像头")]
        [SerializeField] string m_Id = "cam";
        [Tooltip("监控台上显示的名字，例如 \"储藏室\"")]
        [SerializeField] string m_Label = "Camera";

        [Header("转动")]
        [SerializeField] Transform m_Pivot;
        [Tooltip("左右最多转多少度（相对初始朝向）")]
        [SerializeField] float m_YawLimit = 60f;
        [Tooltip("转动速度（度/秒）")]
        [SerializeField] float m_TurnSpeed = 40f;

        [Header("灯（亮时启用，灭时禁用）")]
        [SerializeField] GameObject m_RedLamp;
        [SerializeField] GameObject m_GreenLamp;

        [Header("画面")]
        [SerializeField] Camera m_FeedCamera;
        [SerializeField] Vector2Int m_FeedSize = new Vector2Int(960, 540);

        Quaternion m_BaseRotation;
        float m_Yaw;          // 本机显示的角度
        float m_TargetYaw;    // 对方发来的角度（本机不控制时向它平滑靠拢）
        bool m_Red;
        bool m_Green;
        bool m_LocalControl;  // 本机正在控制（不被对方消息覆盖）
        bool m_Dirty;
        float m_NextSend;
        RenderTexture m_Texture;
        int m_Viewers;

        public string Id => m_Id;
        public string Label => m_Label;
        public float Yaw => m_Yaw;
        public float YawLimit => m_YawLimit;
        public bool Red => m_Red;
        public bool Green => m_Green;

        public static IReadOnlyList<SecurityCamera> All => s_All;

        public static SecurityCamera Find(string id)
        {
            foreach (var c in s_All)
                if (c != null && c.m_Id == id) return c;
            return null;
        }

        void Awake()
        {
            if (m_Pivot == null) m_Pivot = transform;
            m_BaseRotation = m_Pivot.localRotation;
            if (m_FeedCamera != null) m_FeedCamera.enabled = false;
            ApplyLamps();
        }

        void OnEnable()
        {
            s_All.Add(this);
            GameSession.MessageFromPartner += OnPartnerMessage;
        }

        void OnDisable()
        {
            s_All.Remove(this);
            GameSession.MessageFromPartner -= OnPartnerMessage;
        }

        void OnDestroy()
        {
            if (m_Texture != null)
            {
                m_Texture.Release();
                Destroy(m_Texture);
            }
        }

        // ───── 控制（由本机的监控台调用） ─────

        /// <summary>开始 / 结束由本机控制。</summary>
        public void SetLocalControl(bool control)
        {
            m_LocalControl = control;
            if (!control)
            {
                // 松手时把灯灭掉，避免一直亮着
                SetLamps(false, false);
                Flush();
            }
        }

        /// <summary>按方向转动（-1 向左，1 向右），每帧调用。</summary>
        public void Turn(float direction, float deltaTime)
        {
            if (Mathf.Approximately(direction, 0f)) return;
            var yaw = Mathf.Clamp(m_Yaw + direction * m_TurnSpeed * deltaTime, -m_YawLimit, m_YawLimit);
            if (Mathf.Approximately(yaw, m_Yaw)) return;
            m_Yaw = m_TargetYaw = yaw;
            ApplyYaw();
            m_Dirty = true;
        }

        /// <summary>设置红灯 / 绿灯（按住亮、松开灭）。从灭到亮时算作发出一次信号。</summary>
        public void SetLamps(bool red, bool green)
        {
            if (red == m_Red && green == m_Green) return;
            var newlyLit = (red && !m_Red) || (green && !m_Green);
            m_Red = red;
            m_Green = green;
            ApplyLamps();
            Flush();
            if (newlyLit) LocalSignals.Raise(SignalSource.CameraLamp);
        }

        // ───── 画面 ─────

        /// <summary>开始在本机看这台摄像头的画面，返回画面贴图。用完调用 EndView。</summary>
        public RenderTexture BeginView()
        {
            if (m_FeedCamera == null) return null;
            if (m_Texture == null)
            {
                m_Texture = new RenderTexture(m_FeedSize.x, m_FeedSize.y, 24) { name = "Feed_" + m_Id };
                m_FeedCamera.targetTexture = m_Texture;
            }
            m_Viewers++;
            m_FeedCamera.enabled = true;
            return m_Texture;
        }

        public void EndView()
        {
            m_Viewers = Mathf.Max(0, m_Viewers - 1);
            if (m_Viewers == 0 && m_FeedCamera != null) m_FeedCamera.enabled = false;
        }

        // ───── 同步 ─────

        void Update()
        {
            if (m_LocalControl)
            {
                if (m_Dirty && Time.unscaledTime >= m_NextSend) Flush();
            }
            else if (!Mathf.Approximately(m_Yaw, m_TargetYaw))
            {
                m_Yaw = Mathf.MoveTowards(m_Yaw, m_TargetYaw, m_TurnSpeed * 2f * Time.deltaTime);
                ApplyYaw();
            }
        }

        void Flush()
        {
            var s = GameSession.Instance;
            m_Dirty = false;
            m_NextSend = Time.unscaledTime + k_SendInterval;
            if (s == null) return;
            var yaw = m_Yaw.ToString("0.##", CultureInfo.InvariantCulture);
            s.SendToPartner(k_Channel, $"{m_Id}|{yaw}|{(m_Red ? 1 : 0)}|{(m_Green ? 1 : 0)}");
        }

        void OnPartnerMessage(string channel, string payload)
        {
            if (channel != k_Channel || m_LocalControl) return;
            var parts = payload.Split('|');
            if (parts.Length < 4 || parts[0] != m_Id) return;
            if (float.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out var yaw))
                m_TargetYaw = Mathf.Clamp(yaw, -m_YawLimit, m_YawLimit);
            m_Red = parts[2] == "1";
            m_Green = parts[3] == "1";
            ApplyLamps();
        }

        void ApplyYaw()
        {
            if (m_Pivot != null) m_Pivot.localRotation = m_BaseRotation * Quaternion.Euler(0f, m_Yaw, 0f);
        }

        void ApplyLamps()
        {
            if (m_RedLamp != null && m_RedLamp.activeSelf != m_Red) m_RedLamp.SetActive(m_Red);
            if (m_GreenLamp != null && m_GreenLamp.activeSelf != m_Green) m_GreenLamp.SetActive(m_Green);
        }
    }
}
