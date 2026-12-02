using System.Collections.Generic;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Escape.Net
{
    /// <summary>
    /// 连接界面与连接管理：创建房间 / 输入 IP 加入，最多 2 人，两人到齐后生成 GameSession 开始游戏。
    /// 任何一方断开，两边都回到连接界面。
    /// </summary>
    public class NetLauncher : MonoBehaviour
    {
        public static NetLauncher Instance { get; private set; }

        const string k_PrefsAddress = "Escape.Net.JoinAddress";

        [SerializeField] NetworkManager m_Network;
        [SerializeField] GameObject m_SessionPrefab;
        [SerializeField] Camera m_MenuCamera;
        [SerializeField] ushort m_Port = 7777;
        [SerializeField] int m_MaxPlayers = 2;

        string m_JoinAddress = "127.0.0.1";
        string m_Status = "";
        bool m_WasConnected;
        List<string> m_LocalAddresses;

        public NetworkManager Network => m_Network;

        void Awake()
        {
            Instance = this;
            m_JoinAddress = PlayerPrefs.GetString(k_PrefsAddress, "127.0.0.1");
            m_LocalAddresses = GetLocalIPv4();
        }

        /// <summary>
        /// 命令行参数（可选）：-escape-host 直接创建房间；-escape-join 192.168.1.23 直接加入。
        /// </summary>
        void Start()
        {
            var args = System.Environment.GetCommandLineArgs();
            for (var i = 0; i < args.Length; i++)
            {
                if (args[i] == "-escape-host") Host();
                else if (args[i] == "-escape-join" && i + 1 < args.Length) Join(args[i + 1]);
            }
        }

        void OnEnable()
        {
            m_Network.ConnectionApprovalCallback = Approve;
            m_Network.OnClientConnectedCallback += OnClientConnected;
            m_Network.OnClientDisconnectCallback += OnClientDisconnected;
        }

        void OnDisable()
        {
            if (m_Network == null) return;
            m_Network.ConnectionApprovalCallback = null;
            m_Network.OnClientConnectedCallback -= OnClientConnected;
            m_Network.OnClientDisconnectCallback -= OnClientDisconnected;
        }

        UnityTransport Transport => (UnityTransport)m_Network.NetworkConfig.NetworkTransport;

        // ───── 操作 ─────

        public void Host()
        {
            Transport.SetConnectionData("127.0.0.1", m_Port, "0.0.0.0");
            m_Network.NetworkConfig.ConnectionApproval = true;
            m_Status = m_Network.StartHost() ? "" : "创建房间失败（端口可能被占用）";
        }

        public void Join(string address)
        {
            address = address.Trim();
            PlayerPrefs.SetString(k_PrefsAddress, address);
            Transport.SetConnectionData(address, m_Port);
            m_Network.NetworkConfig.ConnectionApproval = true;
            m_Status = m_Network.StartClient() ? "" : "无法开始连接，请检查 IP 格式";
        }

        /// <summary>断开并回到连接界面。</summary>
        public void Leave(string reason)
        {
            if (m_Network.IsClient || m_Network.IsServer)
                m_Network.Shutdown();

            // 卸载所有关卡场景，只保留启动场景
            var keep = gameObject.scene;
            for (var i = SceneManager.sceneCount - 1; i >= 0; i--)
            {
                var s = SceneManager.GetSceneAt(i);
                if (s != keep && s.isLoaded && s.name != "DontDestroyOnLoad")
                    SceneManager.UnloadSceneAsync(s);
            }

            SetMenuCameraActive(true);
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            m_Status = reason ?? "";
            m_WasConnected = false;
            Debug.Log("[Escape.Net] 回到连接界面：" + m_Status);
        }

        public void SetMenuCameraActive(bool active)
        {
            if (m_MenuCamera != null) m_MenuCamera.gameObject.SetActive(active);
        }

        // ───── 回调 ─────

        void Approve(NetworkManager.ConnectionApprovalRequest request, NetworkManager.ConnectionApprovalResponse response)
        {
            var full = m_Network.ConnectedClientsIds.Count >= m_MaxPlayers;
            response.Approved = !full;
            response.CreatePlayerObject = !full;
            response.Reason = full ? "房间已满" : "";
        }

        void OnClientConnected(ulong clientId)
        {
            if (clientId == m_Network.LocalClientId) m_WasConnected = true;
            if (!m_Network.IsServer) return;
            if (m_Network.ConnectedClientsIds.Count >= m_MaxPlayers && GameSession.Instance == null)
            {
                var go = Instantiate(m_SessionPrefab);
                go.GetComponent<NetworkObject>().Spawn();
            }
        }

        void OnClientDisconnected(ulong clientId)
        {
            if (m_Network.IsServer)
            {
                if (clientId != NetworkManager.ServerClientId)
                    Leave("对方已断开连接");
            }
            else
            {
                var reason = m_Network.DisconnectReason;
                if (reason == "房间已满") Leave(reason);
                else if (m_WasConnected) Leave("主机已退出或连接中断");
                else Leave("连接失败：请检查 IP、两台电脑是否在同一网络、主机防火墙是否放行");
            }
        }

        // ───── 界面 ─────

        void OnGUI()
        {
            NetGui.Begin();

            if (!m_Network.IsClient && !m_Network.IsServer)
            {
                DrawMenu();
                return;
            }

            if (GameSession.Instance == null)
            {
                var text = m_Network.IsServer
                    ? $"房间已创建，等待对方加入…\n\n让对方输入以下任一 IP：\n{string.Join("\n", m_LocalAddresses)}\n端口 {m_Port}"
                    : (m_Network.IsConnectedClient ? "已连接，等待开始…" : $"正在连接 {m_JoinAddress}…");
                GUILayout.BeginArea(new Rect(Screen.width / 2f - 220, Screen.height / 2f - 140, 440, 280));
                GUILayout.Box(text, NetGui.Box);
                if (GUILayout.Button("取消", GUILayout.Height(36))) Leave("");
                GUILayout.EndArea();
            }
        }

        void DrawMenu()
        {
            GUILayout.BeginArea(new Rect(Screen.width / 2f - 200, Screen.height / 2f - 170, 400, 340));
            GUILayout.Label("双人联机（局域网）");
            GUILayout.Space(10);

            if (GUILayout.Button("创建房间", GUILayout.Height(44))) Host();

            GUILayout.Space(20);
            GUILayout.Label("加入房间：输入主机 IP");
            m_JoinAddress = GUILayout.TextField(m_JoinAddress, GUILayout.Height(34));
            if (GUILayout.Button("加入", GUILayout.Height(44))) Join(m_JoinAddress);

            GUILayout.Space(16);
            GUILayout.Label("本机 IP：" + string.Join("  ", m_LocalAddresses));
            if (!string.IsNullOrEmpty(m_Status)) GUILayout.Label(m_Status);
            GUILayout.EndArea();
        }

        static List<string> GetLocalIPv4()
        {
            var result = new List<string>();
            try
            {
                foreach (var nic in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (nic.OperationalStatus != OperationalStatus.Up) continue;
                    if (nic.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;
                    foreach (var addr in nic.GetIPProperties().UnicastAddresses)
                    {
                        if (addr.Address.AddressFamily == AddressFamily.InterNetwork)
                            result.Add(addr.Address.ToString());
                    }
                }
            }
            catch
            {
                // 某些平台不支持枚举网卡，忽略
            }
            if (result.Count == 0) result.Add("（未获取到）");
            return result;
        }
    }
}
