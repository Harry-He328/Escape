using UnityEngine;
using UnityEngine.Rendering;

namespace Escape.Net
{
    /// <summary>
    /// 本机黑暗：指定事件进行中，指定角色的电脑上关掉环境光、反射和列出的灯，只剩自发光的东西能看见
    /// （例如 B 被困储藏室时只看得见发光的摄像头）。另一方的电脑不受影响。
    /// 可选再加一个 Trigger 碰撞体：勾选 Only Inside Zone 后，只有本机玩家站在区域里时才变黑（例如黑暗迷宫）。
    /// 事件结束、关卡重开或本物体被禁用时恢复。
    /// </summary>
    public class LocalDarkness : MonoBehaviour
    {
        [Tooltip("在哪个事件进行中生效（留空表示不限）")]
        [SerializeField] GameEvent m_Event;
        [Tooltip("哪个角色的电脑变黑")]
        [SerializeField] RoleFilter m_Role = RoleFilter.OnlyB;
        [Tooltip("勾选后，只有本机玩家站在本物体的 Trigger 区域内时才变黑")]
        [SerializeField] bool m_OnlyInsideZone;
        [Tooltip("变黑时在本机关掉的灯")]
        [SerializeField] Light[] m_Lights = new Light[0];
        [Tooltip("勾选后变黑时关掉场景里所有的灯（不用逐个列出）")]
        [SerializeField] bool m_AllSceneLights;
        [Tooltip("变黑时的环境光颜色（一般为纯黑）")]
        [SerializeField] Color m_AmbientColor = Color.black;

        bool m_Dark;
        bool m_Inside;

        // 变黑前的环境设置
        AmbientMode m_SavedMode;
        Color m_SavedAmbient;
        Color m_SavedSky;
        Color m_SavedEquator;
        Color m_SavedGround;
        float m_SavedReflection;
        SphericalHarmonicsL2 m_SavedProbe;
        bool[] m_SavedLights;
        Light[] m_Dimmed;

        void OnDisable()
        {
            m_Inside = false;
            SetDark(false);
        }

        void Update()
        {
            var s = GameSession.Instance;
            var want = s != null && s.IsPlaying
                       && (m_Event == null || m_Event.IsRunning)
                       && m_Role.Allows(s.LocalRole)
                       && (!m_OnlyInsideZone || m_Inside);
            SetDark(want);
        }

        void OnTriggerEnter(Collider other)
        {
            if (IsLocalPlayer(other)) m_Inside = true;
        }

        void OnTriggerExit(Collider other)
        {
            if (IsLocalPlayer(other)) m_Inside = false;
        }

        static bool IsLocalPlayer(Collider other)
        {
            var p = other.GetComponentInParent<NetPlayer>();
            return p != null && p == NetPlayer.Local;
        }

        void SetDark(bool dark)
        {
            if (dark == m_Dark) return;
            m_Dark = dark;

            if (dark)
            {
                m_SavedMode = RenderSettings.ambientMode;
                m_SavedAmbient = RenderSettings.ambientLight;
                m_SavedSky = RenderSettings.ambientSkyColor;
                m_SavedEquator = RenderSettings.ambientEquatorColor;
                m_SavedGround = RenderSettings.ambientGroundColor;
                m_SavedReflection = RenderSettings.reflectionIntensity;
                m_SavedProbe = RenderSettings.ambientProbe;

                RenderSettings.ambientMode = AmbientMode.Flat;
                RenderSettings.ambientLight = m_AmbientColor;
                RenderSettings.reflectionIntensity = 0f;
                var probe = new SphericalHarmonicsL2();
                probe.AddAmbientLight(m_AmbientColor);
                RenderSettings.ambientProbe = probe;

                m_Dimmed = m_AllSceneLights
                    ? FindObjectsByType<Light>(FindObjectsSortMode.None)
                    : m_Lights;
                m_SavedLights = new bool[m_Dimmed.Length];
                for (var i = 0; i < m_Dimmed.Length; i++)
                {
                    if (m_Dimmed[i] == null) continue;
                    m_SavedLights[i] = m_Dimmed[i].enabled;
                    m_Dimmed[i].enabled = false;
                }
            }
            else
            {
                RenderSettings.ambientMode = m_SavedMode;
                RenderSettings.ambientLight = m_SavedAmbient;
                RenderSettings.ambientSkyColor = m_SavedSky;
                RenderSettings.ambientEquatorColor = m_SavedEquator;
                RenderSettings.ambientGroundColor = m_SavedGround;
                RenderSettings.reflectionIntensity = m_SavedReflection;
                RenderSettings.ambientProbe = m_SavedProbe;

                if (m_SavedLights != null && m_Dimmed != null)
                    for (var i = 0; i < m_Dimmed.Length && i < m_SavedLights.Length; i++)
                        if (m_Dimmed[i] != null) m_Dimmed[i].enabled = m_SavedLights[i];
                m_SavedLights = null;
                m_Dimmed = null;
            }
        }
    }
}
