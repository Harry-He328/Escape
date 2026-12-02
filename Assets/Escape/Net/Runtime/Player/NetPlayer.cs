using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEngine;

namespace Escape.Net
{
    /// <summary>
    /// 联网玩家。自己的移动在本机直接生效再同步出去（NetworkTransform 设为 Owner 权威）。
    /// 第一人称：自己的身体在本机隐藏；对方的身体正常显示并参与碰撞（两人会在办公区见面）。
    /// </summary>
    public class NetPlayer : NetworkBehaviour
    {
        /// <summary>本机玩家。</summary>
        public static NetPlayer Local { get; private set; }

        [SerializeField] Camera m_Camera;
        [SerializeField] NetworkTransform m_NetTransform;
        [SerializeField] CharacterController m_Controller;
        [SerializeField] FirstPersonController m_Motor;
        [SerializeField] PlayerInteractor m_Interactor;
        [SerializeField] GameObject m_Body;

        int m_PlacedForLoad = -1;

        public Camera Camera => m_Camera;
        public PlayerInteractor Interactor => m_Interactor;

        /// <summary>本机玩家此刻能否移动和交互：关卡进行中，且已被放到本次加载的出生点。</summary>
        public bool CanAct
        {
            get
            {
                var s = GameSession.Instance;
                return IsOwner && s != null && s.IsPlaying && m_PlacedForLoad == s.LoadCounter;
            }
        }

        public override void OnNetworkSpawn()
        {
            // 第一人称：自己看不到自己的身体，对方的身体正常显示
            if (m_Body != null) m_Body.SetActive(!IsOwner);

            if (IsOwner)
            {
                Local = this;
                m_Camera.gameObject.SetActive(true);
                if (NetLauncher.Instance != null) NetLauncher.Instance.SetMenuCameraActive(false);
            }
            else
            {
                // 对方的 CharacterController 保持启用，只作为碰撞体，让两人不会互相穿过；
                // 位置由 NetworkTransform 同步，不在本机驱动移动。
                m_Camera.gameObject.SetActive(false);
                m_Motor.enabled = false;
                m_Interactor.enabled = false;
            }
        }

        public override void OnNetworkDespawn()
        {
            if (Local == this)
            {
                Local = null;
                if (NetLauncher.Instance != null) NetLauncher.Instance.SetMenuCameraActive(true);
            }
        }

        /// <summary>主机让本玩家移动到出生点（只在本玩家自己的电脑上执行）。</summary>
        [Rpc(SendTo.Owner)]
        public void TeleportRpc(Vector3 position, Quaternion rotation, int loadCounter)
        {
            var yaw = rotation.eulerAngles.y;
            var flat = Quaternion.Euler(0f, yaw, 0f);

            m_Controller.enabled = false;
            transform.SetPositionAndRotation(position, flat);
            m_NetTransform.Teleport(position, flat, transform.localScale);
            m_Controller.enabled = true;

            m_Motor.ResetLook(yaw);
            m_PlacedForLoad = loadCounter;
        }
    }
}
