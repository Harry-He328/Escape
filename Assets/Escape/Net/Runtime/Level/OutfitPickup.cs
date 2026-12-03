using UnityEngine;

namespace Escape.Net
{
    /// <summary>
    /// 更衣室里的一件衣服：看着它按 E 换上（可以反复换）。需要一个非 Trigger 的 Collider。
    /// Outfit 是穿着编号，对应 NetPlayer 上的 Outfit Visuals。
    /// </summary>
    public class OutfitPickup : Interactable
    {
        [Tooltip("穿着编号（对应 NetPlayer 的 Outfit Visuals）")]
        [SerializeField] int m_Outfit;

        public int Outfit => m_Outfit;

        void Reset()
        {
            m_Prompt = "Put on";
            m_AllowedRole = RoleFilter.Any;
        }

        public override bool CanInteract(out string reason)
        {
            if (!base.CanInteract(out reason)) return false;
            var player = NetPlayer.Local;
            if (player != null && player.Outfit == m_Outfit)
            {
                reason = "Already wearing this";
                return false;
            }
            return true;
        }

        public override void Interact()
        {
            var player = NetPlayer.Local;
            if (player != null) player.RequestOutfit(m_Outfit);
        }
    }
}
