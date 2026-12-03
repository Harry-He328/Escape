using UnityEngine;
using UnityEngine.InputSystem;

namespace Escape.Net
{
    /// <summary>
    /// 第一人称移动：WASD 走，鼠标看；Esc 释放鼠标，点击画面重新锁定。
    /// 起步、停步有惯性（不是瞬间启停）。不跑、不跳、不蹲。
    /// 联机时挂 NetPlayer（只有本机玩家能操作）；单机测试时 Player 留空即可直接使用。
    /// 镜头的呼吸和走路起伏由 FirstPersonCameraFeel 负责，本组件只提供速度等状态。
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public class FirstPersonController : MonoBehaviour
    {
        [Tooltip("联机时指定；留空表示单机测试模式")]
        [SerializeField] NetPlayer m_Player;
        [Tooltip("负责俯仰的节点（眼睛高度）")]
        [SerializeField] Transform m_CameraPivot;

        [Header("移动")]
        [SerializeField] float m_WalkSpeed = 3.2f;
        [Tooltip("从静止加速到全速所需时间（秒）")]
        [SerializeField] float m_AccelerationTime = 0.2f;
        [Tooltip("从全速减速到停下所需时间（秒）")]
        [SerializeField] float m_DecelerationTime = 0.15f;
        [SerializeField] float m_Gravity = -20f;

        [Header("视角")]
        [SerializeField] float m_LookSensitivity = 0.12f;

        /// <summary>界面打开时 +1、关闭时 -1；大于 0 时不响应移动和视角，并释放鼠标。</summary>
        public static int InputBlockers;

        /// <summary>过场（如字幕卡）开始时 +1、结束时 -1；大于 0 时不响应移动、视角和交互，但不释放鼠标。</summary>
        public static int FreezeCount;

        /// <summary>当前是否暂停玩家输入（界面打开或过场中）。</summary>
        public static bool InputSuspended => InputBlockers > 0 || FreezeCount > 0;

        CharacterController m_Controller;
        Vector3 m_PlanarVelocity;
        float m_Yaw;
        float m_Pitch;
        float m_VerticalSpeed;
        bool m_WasActing;

        /// <summary>当前水平速度（世界坐标）。</summary>
        public Vector3 PlanarVelocity => m_PlanarVelocity;
        /// <summary>满速时的走路速度。</summary>
        public float WalkSpeed => m_WalkSpeed;
        public bool IsGrounded => m_Controller != null && m_Controller.isGrounded;

        bool IsLocalControl => m_Player == null || m_Player.IsOwner;
        bool CanAct => m_Player == null || m_Player.CanAct;

        void Awake()
        {
            m_Controller = GetComponent<CharacterController>();
            m_Yaw = transform.eulerAngles.y;
        }

        /// <summary>无缝传送后调用：视角左右转 deltaYaw 度，保留俯仰和速度（速度跟着一起转）。</summary>
        public void RotateLook(float deltaYaw)
        {
            m_Yaw += deltaYaw;
            m_PlanarVelocity = Quaternion.Euler(0f, deltaYaw, 0f) * m_PlanarVelocity;
            ApplyLook();
        }

        public void ResetLook(float yaw)
        {
            m_Yaw = yaw;
            m_Pitch = 0f;
            m_VerticalSpeed = 0f;
            m_PlanarVelocity = Vector3.zero;
            ApplyLook();
        }

        void Update()
        {
            if (!IsLocalControl) return;

            var acting = CanAct;
            UpdateCursor(acting);
            if (!acting)
            {
                m_VerticalSpeed = 0f;
                m_PlanarVelocity = Vector3.zero;
                return;
            }

            var kb = Keyboard.current;
            var mouse = Mouse.current;
            var inputAllowed = !InputSuspended;

            if (inputAllowed && Cursor.lockState == CursorLockMode.Locked && mouse != null)
            {
                var delta = mouse.delta.ReadValue() * m_LookSensitivity;
                m_Yaw += delta.x;
                m_Pitch = Mathf.Clamp(m_Pitch - delta.y, -85f, 85f);
                ApplyLook();
            }

            var input = Vector2.zero;
            if (kb != null && inputAllowed)
            {
                if (kb.wKey.isPressed) input.y += 1;
                if (kb.sKey.isPressed) input.y -= 1;
                if (kb.dKey.isPressed) input.x += 1;
                if (kb.aKey.isPressed) input.x -= 1;
            }

            var target = transform.right * input.x + transform.forward * input.y;
            if (target.sqrMagnitude > 1f) target.Normalize();
            target *= m_WalkSpeed;

            // 惯性：按加速/减速时间逐渐逼近目标速度
            var speeding = target.sqrMagnitude > 0.0001f;
            var time = Mathf.Max(0.01f, speeding ? m_AccelerationTime : m_DecelerationTime);
            m_PlanarVelocity = Vector3.MoveTowards(m_PlanarVelocity, target, m_WalkSpeed / time * Time.deltaTime);

            m_VerticalSpeed = m_Controller.isGrounded ? -1f : m_VerticalSpeed + m_Gravity * Time.deltaTime;
            var motion = m_PlanarVelocity;
            motion.y = m_VerticalSpeed;
            var before = transform.position;
            var flags = m_Controller.Move(motion * Time.deltaTime);

            // 只在侧面撞到墙时，按实际位移修正速度，避免贴墙推时镜头还在"走路"
            if ((flags & CollisionFlags.Sides) != 0 && Time.deltaTime > 0f)
            {
                var actual = (transform.position - before) / Time.deltaTime;
                actual.y = 0f;
                if (actual.sqrMagnitude < m_PlanarVelocity.sqrMagnitude) m_PlanarVelocity = actual;
            }
        }

        void ApplyLook()
        {
            transform.rotation = Quaternion.Euler(0f, m_Yaw, 0f);
            if (m_CameraPivot != null) m_CameraPivot.localRotation = Quaternion.Euler(m_Pitch, 0f, 0f);
        }

        void UpdateCursor(bool acting)
        {
            // 刚进入可操作状态时自动锁定鼠标
            if (acting && !m_WasActing && InputBlockers <= 0) SetLocked(true);
            m_WasActing = acting;

            if (InputBlockers > 0)
            {
                SetLocked(false);
                return;
            }

            var kb = Keyboard.current;
            var mouse = Mouse.current;
            if (kb != null && kb.escapeKey.wasPressedThisFrame) SetLocked(false);
            else if (acting && mouse != null && mouse.leftButton.wasPressedThisFrame && Cursor.lockState != CursorLockMode.Locked)
                SetLocked(true);
        }

        static void SetLocked(bool locked)
        {
            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !locked;
        }
    }
}
