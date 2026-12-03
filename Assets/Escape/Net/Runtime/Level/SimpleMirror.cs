using UnityEngine;

namespace Escape.Net
{
    /// <summary>
    /// 简单的平面镜：按本机玩家的视角，从镜面另一侧的对称位置渲染一张贴图，贴到镜面上。
    /// 本机玩家自己的身体（LocalBody 层）在镜子里看得到，所以能照见自己穿着什么。
    ///
    /// 结构：本物体是镜面（Quad，正面朝向房间，即本物体的 -Z 朝房间里）；Mirror Camera 是一个禁用的子摄像机。
    /// 只在镜面出现在本机画面里时才渲染。
    /// </summary>
    [RequireComponent(typeof(Renderer))]
    public class SimpleMirror : MonoBehaviour
    {
        [SerializeField] Camera m_MirrorCamera;
        [SerializeField] int m_TextureHeight = 1024;
        [Tooltip("贴图属性名（URP Unlit / Lit 是 _BaseMap）")]
        [SerializeField] string m_TextureProperty = "_BaseMap";

        Renderer m_Renderer;
        RenderTexture m_Texture;

        void Awake()
        {
            m_Renderer = GetComponent<Renderer>();
            if (m_MirrorCamera == null) return;

            var size = transform.lossyScale;
            var width = Mathf.Max(16, Mathf.RoundToInt(m_TextureHeight * Mathf.Abs(size.x / size.y)));
            m_Texture = new RenderTexture(width, m_TextureHeight, 24) { name = "Mirror_" + name };
            m_MirrorCamera.targetTexture = m_Texture;
            m_MirrorCamera.enabled = false;

            // 镜像后左右相反，贴图横向翻转
            var mat = m_Renderer.material;
            mat.SetTexture(m_TextureProperty, m_Texture);
            mat.SetTextureScale(m_TextureProperty, new Vector2(-1f, 1f));
            mat.SetTextureOffset(m_TextureProperty, new Vector2(1f, 0f));
        }

        void OnDestroy()
        {
            if (m_Texture == null) return;
            m_Texture.Release();
            Destroy(m_Texture);
        }

        void LateUpdate()
        {
            if (m_MirrorCamera == null) return;
            var player = NetPlayer.Local;
            var eye = player != null ? player.Camera : null;
            // 只看本机玩家的摄像机（isVisible 会把镜子摄像机自己也算进去）
            var show = eye != null && GeometryUtility.TestPlanesAABB(GeometryUtility.CalculateFrustumPlanes(eye), m_Renderer.bounds);
            if (m_MirrorCamera.enabled != show) m_MirrorCamera.enabled = show;
            if (!show) return;

            // 镜面法线朝向房间（本物体 -Z），把眼睛对称到镜面另一侧
            var normal = -transform.forward;
            var plane = transform.position;
            var eyePos = eye.transform.position;
            var dist = Vector3.Dot(eyePos - plane, normal);
            if (dist <= 0.01f)
            {
                m_MirrorCamera.enabled = false;
                return;
            }

            var cam = m_MirrorCamera.transform;
            cam.SetPositionAndRotation(eyePos - 2f * dist * normal, Quaternion.LookRotation(normal, transform.up));

            // 离轴投影：视锥正好穿过镜面四个角
            var half = new Vector2(transform.lossyScale.x, transform.lossyScale.y) * 0.5f;
            var center = cam.InverseTransformPoint(plane);
            var right = cam.InverseTransformDirection(transform.right) * half.x;
            var up = cam.InverseTransformDirection(transform.up) * half.y;
            var near = center.z;
            var xs = new[] { center.x + right.x + up.x, center.x - right.x + up.x, center.x + right.x - up.x, center.x - right.x - up.x };
            var ys = new[] { center.y + right.y + up.y, center.y - right.y + up.y, center.y + right.y - up.y, center.y - right.y - up.y };
            m_MirrorCamera.projectionMatrix = Matrix4x4.Frustum(
                Mathf.Min(xs), Mathf.Max(xs), Mathf.Min(ys), Mathf.Max(ys), near, near + 50f);
        }
    }
}
