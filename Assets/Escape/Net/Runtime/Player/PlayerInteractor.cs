using UnityEngine;
using UnityEngine.InputSystem;

namespace Escape.Net
{
    /// <summary>从视角中心发射射线，看到 Interactable 时按 E 交互。</summary>
    public class PlayerInteractor : MonoBehaviour
    {
        [SerializeField] NetPlayer m_Player;
        [SerializeField] Camera m_Camera;
        [SerializeField] float m_Range = 3f;
        [SerializeField] LayerMask m_Mask = ~0;

        /// <summary>当前看着的可交互物（没有则为 null）。</summary>
        public Interactable Target { get; private set; }
        /// <summary>当前目标能否使用。</summary>
        public bool TargetUsable { get; private set; }
        /// <summary>不能使用时的原因。</summary>
        public string TargetBlockReason { get; private set; }

        void Update()
        {
            Target = null;
            TargetUsable = false;
            TargetBlockReason = null;
            // m_Player 为空表示单机测试模式
            if (m_Player != null && (!m_Player.IsOwner || !m_Player.CanAct)) return;
            if (FirstPersonController.InputBlockers > 0) return;

            var ray = new Ray(m_Camera.transform.position, m_Camera.transform.forward);
            if (!Physics.Raycast(ray, out var hit, m_Range, m_Mask, QueryTriggerInteraction.Ignore)) return;

            Target = hit.collider.GetComponentInParent<Interactable>();
            if (Target == null) return;

            TargetUsable = Target.CanInteract(out var reason);
            TargetBlockReason = reason;

            var kb = Keyboard.current;
            if (TargetUsable && kb != null && kb.eKey.wasPressedThisFrame)
                Target.Interact();
        }
    }
}
