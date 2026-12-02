using System;
using UnityEngine;
using UnityEngine.Events;

namespace Escape.Net
{
    /// <summary>
    /// 第一人称镜头的"呼吸感"：静止呼吸、走路起伏、起步/停步的惯性前后倾、脚步事件。
    /// 挂在俯仰节点和摄像机之间的一个子节点上（层级：玩家 → 俯仰节点 → 本节点 → Camera），
    /// 只修改本节点的局部位置和旋转，不影响移动和碰撞。所有效果只在本机计算，不需要联网同步。
    /// </summary>
    public class FirstPersonCameraFeel : MonoBehaviour
    {
        [Tooltip("总强度：0 = 关闭所有效果，0.1 = 默认，数值越大晃动越明显")]
        [Range(0f, 2f)] public float intensity = 0.1f;

        [Header("呼吸")]
        [Tooltip("每秒呼吸次数（0.22 ≈ 每分钟 13 次）")]
        public float breathRate = 0.22f;
        [Tooltip("呼吸时镜头上下起伏（米）")]
        public float breathHeight = 0.012f;
        [Tooltip("呼吸时镜头俯仰（度）")]
        public float breathPitch = 0.3f;
        [Tooltip("走路时呼吸保留的比例")]
        [Range(0f, 1f)] public float breathWhileWalking = 0.4f;

        [Header("走路起伏")]
        [Tooltip("每一步的距离（米），决定脚步节奏")]
        public float stepLength = 0.75f;
        [Tooltip("每步落脚时镜头下沉（米）")]
        public float bobHeight = 0.03f;
        [Tooltip("左右晃动（米），两步一个来回")]
        public float bobSway = 0.015f;
        [Tooltip("左右侧倾（度）")]
        public float bobRoll = 0.5f;
        [Tooltip("落脚时轻微点头（度）")]
        public float bobPitch = 0.2f;
        [Tooltip("静止与走路效果之间的过渡速度")]
        public float blendSpeed = 6f;

        [Header("起步 / 停步惯性")]
        [Tooltip("每 1 m/s² 加速度产生的前后倾角（度）")]
        public float leanPerAcceleration = 0.12f;
        [Tooltip("最大前后倾角（度）")]
        public float leanMax = 2.5f;
        [Tooltip("弹簧硬度：越大回正越快")]
        public float springStiffness = 90f;
        [Tooltip("弹簧阻尼：越小回弹越明显")]
        public float springDamping = 11f;

        [Header("脚步")]
        [Tooltip("速度低于满速的该比例时不触发脚步事件")]
        [Range(0f, 1f)] public float footstepMinSpeed = 0.25f;
        [Tooltip("每次落脚触发，参数 0 = 左脚，1 = 右脚。脚步声接在这里。")]
        public UnityEvent<int> onFootstep = new UnityEvent<int>();

        /// <summary>每次落脚触发（0 = 左脚，1 = 右脚）。</summary>
        public event Action<int> Footstep;

        FirstPersonController m_Body;
        Vector3 m_BasePosition;
        Quaternion m_BaseRotation;

        float m_BreathPhase;
        float m_StepProgress;
        int m_LastStep;
        int m_Foot;
        float m_WalkBlend;

        Vector3 m_LastVelocity;
        float m_LeanPitch, m_LeanPitchVel;
        float m_LeanRoll, m_LeanRollVel;

        void Awake()
        {
            m_Body = GetComponentInParent<FirstPersonController>();
            m_BasePosition = transform.localPosition;
            m_BaseRotation = transform.localRotation;
        }

        void LateUpdate()
        {
            var dt = Mathf.Min(Time.deltaTime, 0.05f);
            if (dt <= 0f) return;

            if (m_Body == null || !m_Body.isActiveAndEnabled)
            {
                transform.localPosition = m_BasePosition;
                transform.localRotation = m_BaseRotation;
                return;
            }

            var velocity = m_Body.PlanarVelocity;
            var speed = velocity.magnitude;
            var speed01 = Mathf.Clamp01(speed / Mathf.Max(0.01f, m_Body.WalkSpeed));
            m_WalkBlend = Mathf.Lerp(m_WalkBlend, speed01, 1f - Mathf.Exp(-blendSpeed * dt));

            // ── 走路起伏：按走过的距离推进，走多快颠多快，停下就停 ──
            if (m_Body.IsGrounded) m_StepProgress += speed * dt / Mathf.Max(0.1f, stepLength);
            var step = Mathf.FloorToInt(m_StepProgress);
            if (step != m_LastStep)
            {
                m_LastStep = step;
                m_Foot = 1 - m_Foot;
                if (speed01 >= footstepMinSpeed)
                {
                    onFootstep.Invoke(m_Foot);
                    Footstep?.Invoke(m_Foot);
                }
            }

            var t = m_StepProgress;
            var contact = 0.5f + 0.5f * Mathf.Cos(2f * Mathf.PI * t); // 落脚瞬间为 1，两步之间为 0
            var side = Mathf.Sin(Mathf.PI * t);                           // 两步一个左右来回
            var bobY = -bobHeight * contact;
            var bobX = bobSway * side;
            var rollBob = bobRoll * side;
            var pitchBob = bobPitch * contact;

            // ── 呼吸：按时间推进，走路时减弱 ──
            m_BreathPhase += breathRate * 2f * Mathf.PI * dt;
            if (m_BreathPhase > 1000f) m_BreathPhase -= 2f * Mathf.PI * 100f;
            var breath = Mathf.Sin(m_BreathPhase) * Mathf.Lerp(1f, breathWhileWalking, m_WalkBlend);
            var breathY = breathHeight * breath;
            var breathPitchDeg = -breathPitch * breath; // 吸气时视线微微抬起

            // ── 惯性：加速时头往后仰，减速时往前点，弹簧回正 ──
            var accelWorld = (velocity - m_LastVelocity) / dt;
            m_LastVelocity = velocity;
            var accelLocal = m_Body.transform.InverseTransformDirection(accelWorld);
            var targetPitch = Mathf.Clamp(-accelLocal.z * leanPerAcceleration, -leanMax, leanMax);
            var targetRoll = Mathf.Clamp(accelLocal.x * leanPerAcceleration * 0.6f, -leanMax, leanMax);
            Spring(ref m_LeanPitch, ref m_LeanPitchVel, targetPitch, dt);
            Spring(ref m_LeanRoll, ref m_LeanRollVel, targetRoll, dt);

            // ── 合成 ──
            var k = intensity;
            var offset = new Vector3(bobX * m_WalkBlend, bobY * m_WalkBlend + breathY, 0f) * k;
            var pitch = (pitchBob * m_WalkBlend + breathPitchDeg + m_LeanPitch) * k;
            var roll = (rollBob * m_WalkBlend + m_LeanRoll) * k;

            transform.localPosition = m_BasePosition + offset;
            transform.localRotation = m_BaseRotation * Quaternion.Euler(pitch, 0f, roll);
        }

        void Spring(ref float x, ref float v, float target, float dt)
        {
            var a = springStiffness * (target - x) - springDamping * v;
            v += a * dt;
            x += v * dt;
        }
    }
}
