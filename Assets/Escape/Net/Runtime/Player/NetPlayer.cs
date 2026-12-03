using System;
using System.Collections.Generic;
using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEngine;

namespace Escape.Net
{
    /// <summary>
    /// 联网玩家。自己的移动在本机直接生效再同步出去（NetworkTransform 设为 Owner 权威）。
    /// 第一人称：自己的身体放在 LocalBody 层，自己的摄像机看不到，但镜子能照到；对方的身体正常显示并参与碰撞。
    /// 穿着（Outfit）由主机保存并同步：-1 = 没穿工装，0、1、2… = 穿着第几件（对应 Outfit Visuals）。
    /// </summary>
    public class NetPlayer : NetworkBehaviour
    {
        public const int NoOutfit = -1;
        /// <summary>本机玩家自己的身体所在的层：自己的摄像机不渲染，镜子渲染。</summary>
        public const string LocalBodyLayer = "LocalBody";

        static readonly List<NetPlayer> s_All = new List<NetPlayer>();

        /// <summary>本机玩家。</summary>
        public static NetPlayer Local { get; private set; }

        /// <summary>某个玩家的穿着变化（参数：玩家，新的穿着）。两台电脑都会触发。</summary>
        public static event Action<NetPlayer, int> OutfitChanged;

        [SerializeField] Camera m_Camera;
        [SerializeField] NetworkTransform m_NetTransform;
        [SerializeField] CharacterController m_Controller;
        [SerializeField] FirstPersonController m_Motor;
        [SerializeField] PlayerInteractor m_Interactor;
        [SerializeField] GameObject m_Body;

        [Tooltip("每件衣服在身体上的外观，序号对应穿着编号；没穿时全部隐藏")]
        [SerializeField] GameObject[] m_OutfitVisuals = new GameObject[0];

        readonly NetworkVariable<int> m_Outfit = new NetworkVariable<int>(NoOutfit);

        int m_PlacedForLoad = -1;

        public Camera Camera => m_Camera;
        public PlayerInteractor Interactor => m_Interactor;

        /// <summary>当前穿着（NoOutfit = 没穿）。</summary>
        public int Outfit => m_Outfit.Value;

        /// <summary>这个玩家在本关的角色。</summary>
        public PlayerRole Role => GameSession.Instance != null ? GameSession.Instance.GetRole(OwnerClientId) : PlayerRole.A;

        /// <summary>找到担任某角色的玩家（两台电脑都可用）。</summary>
        public static NetPlayer FindByRole(PlayerRole role)
        {
            foreach (var p in s_All)
                if (p != null && p.IsSpawned && p.Role == role) return p;
            return null;
        }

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
            s_All.Add(this);

            // 第一人称：自己的摄像机看不到自己的身体（镜子里能看到），对方的身体正常显示
            if (IsOwner) HideOwnBody();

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

            m_Outfit.OnValueChanged += OnOutfitValueChanged;
            ApplyOutfitVisual(m_Outfit.Value);
        }

        public override void OnNetworkDespawn()
        {
            s_All.Remove(this);
            m_Outfit.OnValueChanged -= OnOutfitValueChanged;
            if (Local == this)
            {
                Local = null;
                if (NetLauncher.Instance != null) NetLauncher.Instance.SetMenuCameraActive(true);
            }
        }

        void HideOwnBody()
        {
            if (m_Body == null) return;
            var layer = LayerMask.NameToLayer(LocalBodyLayer);
            if (layer < 0)
            {
                m_Body.SetActive(false);
                return;
            }
            foreach (var t in m_Body.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = layer;
            foreach (var r in m_Body.GetComponentsInChildren<Renderer>(true))
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            m_Camera.cullingMask &= ~(1 << layer);
        }

        // ───── 穿着 ─────

        /// <summary>任意一方调用：换上第 outfit 件衣服（NoOutfit = 脱掉）。由主机执行。</summary>
        public void RequestOutfit(int outfit)
        {
            if (IsServer) ServerSetOutfit(outfit);
            else SetOutfitRpc(outfit);
        }

        /// <summary>【仅主机】设置穿着。</summary>
        public void ServerSetOutfit(int outfit)
        {
            if (!IsServer) return;
            m_Outfit.Value = outfit;
        }

        [Rpc(SendTo.Server)]
        void SetOutfitRpc(int outfit) => ServerSetOutfit(outfit);

        void OnOutfitValueChanged(int previous, int current)
        {
            ApplyOutfitVisual(current);
            OutfitChanged?.Invoke(this, current);
        }

        void ApplyOutfitVisual(int outfit)
        {
            for (var i = 0; i < m_OutfitVisuals.Length; i++)
                if (m_OutfitVisuals[i] != null) m_OutfitVisuals[i].SetActive(i == outfit);
        }

        // ───── 传送 ─────

        /// <summary>
        /// 【本机玩家】无缝传送：移动到 position，并把朝向左右转 deltaYaw 度（保留俯仰和速度）。
        /// 用于黑暗中的非欧跳转；对方看到的是瞬间移过去（不插值）。
        /// </summary>
        public void SeamlessTeleport(Vector3 position, float deltaYaw)
        {
            if (!IsOwner) return;
            var rot = Quaternion.Euler(0f, transform.eulerAngles.y + deltaYaw, 0f);

            m_Controller.enabled = false;
            transform.SetPositionAndRotation(position, rot);
            m_NetTransform.Teleport(position, rot, transform.localScale);
            m_Controller.enabled = true;

            m_Motor.RotateLook(deltaYaw);
        }

        // ───── 出生点 ─────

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
