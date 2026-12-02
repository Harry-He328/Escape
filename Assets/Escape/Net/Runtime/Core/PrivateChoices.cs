using System;
using System.Collections.Generic;
using Unity.Netcode;

namespace Escape.Net
{
    /// <summary>
    /// 隐藏选择：每个玩家提交的值只存在主机上，不会同步给对方，直到主机调用 ServerReveal 公布。
    /// 用于"是否变异""是否按下开关"等。值用 int 表示（布尔用 0/1）。
    /// 选择跟着"玩家"走，不跟着 A/B 角色走，所以中途换角色不影响已提交的值。
    /// </summary>
    public class PrivateChoices : NetworkBehaviour
    {
        public static PrivateChoices Instance { get; private set; }

        /// <summary>本机提交了一个选择（只在提交者电脑上触发）。</summary>
        public static event Action<string, int> LocalSubmitted;
        /// <summary>主机公布了某个选择（键, A 的值, B 的值；未提交为 null）。按公布时的 A/B 角色对应。</summary>
        public static event Action<string, int?, int?> Revealed;
        /// <summary>【仅主机】某个玩家提交了选择（clientId, 键, 值）。</summary>
        public static event Action<ulong, string, int> ServerSubmitted;

        readonly Dictionary<string, int> m_Local = new Dictionary<string, int>();
        readonly HashSet<string> m_LocalFinal = new HashSet<string>();

        readonly Dictionary<(ulong, string), int> m_Server = new Dictionary<(ulong, string), int>();
        readonly HashSet<(ulong, string)> m_ServerFinal = new HashSet<(ulong, string)>();

        GameSession m_Session;

        void Awake() => m_Session = GetComponent<GameSession>();

        public override void OnNetworkSpawn() => Instance = this;

        public override void OnNetworkDespawn()
        {
            if (Instance == this) Instance = null;
        }

        // ───── 本机 ─────

        /// <summary>
        /// 提交自己的选择。final = true 表示提交后不可更改（之后对同一个键的提交会被忽略）。
        /// 返回 false 表示该键已锁定。
        /// </summary>
        public bool Submit(string key, int value, bool final = false)
        {
            if (m_LocalFinal.Contains(key)) return false;
            m_Local[key] = value;
            if (final) m_LocalFinal.Add(key);
            SubmitRpc(key, value, final);
            LocalSubmitted?.Invoke(key, value);
            return true;
        }

        /// <summary>查自己提交过的值（对方的值本机永远查不到）。</summary>
        public bool TryGetMine(string key, out int value) => m_Local.TryGetValue(key, out value);

        public bool IsMineFinal(string key) => m_LocalFinal.Contains(key);

        [Rpc(SendTo.Server)]
        void SubmitRpc(string key, int value, bool final, RpcParams rpcParams = default)
        {
            var k = (rpcParams.Receive.SenderClientId, key);
            if (m_ServerFinal.Contains(k)) return;
            m_Server[k] = value;
            if (final) m_ServerFinal.Add(k);
            ServerSubmitted?.Invoke(k.Item1, key, value);
        }

        // ───── 主机 ─────

        public bool ServerTryGet(ulong clientId, string key, out int value) => m_Server.TryGetValue((clientId, key), out value);

        public bool ServerTryGet(PlayerRole role, string key, out int value)
        {
            value = 0;
            return m_Session.TryGetClientId(role, out var id) && ServerTryGet(id, key, out value);
        }

        public bool ServerHasBoth(string key) =>
            ServerTryGet(PlayerRole.A, key, out _) && ServerTryGet(PlayerRole.B, key, out _);

        /// <summary>【仅主机】向两人公布某个键的双方取值。</summary>
        public void ServerReveal(string key)
        {
            if (!IsServer) return;
            var hasA = ServerTryGet(PlayerRole.A, key, out var a);
            var hasB = ServerTryGet(PlayerRole.B, key, out var b);
            RevealRpc(key, hasA, a, hasB, b);
        }

        /// <summary>【仅主机】清除某个键（两人都可以重新提交）。</summary>
        public void ServerClear(string key)
        {
            if (!IsServer) return;
            var stale = new List<(ulong, string)>();
            foreach (var k in m_Server.Keys) if (k.Item2 == key) stale.Add(k);
            foreach (var k in stale) { m_Server.Remove(k); m_ServerFinal.Remove(k); }
            ClearLocalRpc(key);
        }

        /// <summary>【仅主机】清空所有选择（新开一局时自动调用）。</summary>
        public void ServerResetAll()
        {
            if (!IsServer) return;
            m_Server.Clear();
            m_ServerFinal.Clear();
            ClearLocalRpc("");
        }

        [Rpc(SendTo.ClientsAndHost)]
        void RevealRpc(string key, bool hasA, int a, bool hasB, int b)
            => Revealed?.Invoke(key, hasA ? a : (int?)null, hasB ? b : (int?)null);

        [Rpc(SendTo.ClientsAndHost)]
        void ClearLocalRpc(string key)
        {
            if (string.IsNullOrEmpty(key))
            {
                m_Local.Clear();
                m_LocalFinal.Clear();
            }
            else
            {
                m_Local.Remove(key);
                m_LocalFinal.Remove(key);
            }
        }
    }
}
