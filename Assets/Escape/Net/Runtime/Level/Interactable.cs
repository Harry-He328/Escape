using UnityEngine;

namespace Escape.Net
{
    /// <summary>
    /// 可交互物体的基类：玩家看着它按 E 触发 Interact。
    /// 物体需要一个非 Trigger 的 Collider。可限制只有 A 或只有 B 能用。
    /// </summary>
    public abstract class Interactable : MonoBehaviour
    {
        [SerializeField] protected string m_Prompt = "交互";
        [SerializeField] protected RoleFilter m_AllowedRole = RoleFilter.Any;

        public virtual string Prompt => m_Prompt;
        public RoleFilter AllowedRole => m_AllowedRole;

        /// <summary>本机现在能否使用。不能用时 reason 为提示文字（可为空）。</summary>
        public virtual bool CanInteract(out string reason)
        {
            var session = GameSession.Instance;
            if (session == null || !session.IsPlaying)
            {
                reason = "";
                return false;
            }
            if (!m_AllowedRole.Allows(session.LocalRole))
            {
                reason = "你的角色不能使用这个";
                return false;
            }
            reason = null;
            return true;
        }

        public abstract void Interact();
    }
}
