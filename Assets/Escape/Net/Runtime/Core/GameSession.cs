using System;
using System.Collections;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Escape.Net
{
    /// <summary>
    /// 整局游戏的联网核心。两人都连上后由主机生成，一局只有一个。
    /// 负责：关卡顺序、A/B 角色分配、关卡加载/重开/切换、失败、开门、通用消息。
    /// 所有判定都在主机上执行；带 "Server" 说明的方法只能在主机上调用。
    /// </summary>
    [RequireComponent(typeof(ExitSync), typeof(PrivateChoices))]
    public class GameSession : NetworkBehaviour
    {
        public static GameSession Instance { get; private set; }

        // ───── 本机事件（每台电脑各自触发，供关卡和界面订阅） ─────
        /// <summary>关卡加载完成、两人已就位、可以开始玩。</summary>
        public static event Action<LevelEntry> LevelStarted;
        /// <summary>关卡失败（参数：原因）。之后会自动重开当前关。奶蛙演出接在这里。</summary>
        public static event Action<LevelEntry, string> LevelFailed;
        /// <summary>关卡完成，即将进入下一关。</summary>
        public static event Action<LevelEntry> LevelCompleted;
        /// <summary>A/B 角色发生交换（参数：本机现在的角色）。</summary>
        public static event Action<PlayerRole> LocalRoleChanged;
        /// <summary>所有关卡结束。</summary>
        public static event Action RunFinished;
        /// <summary>关卡中途进入下一个事件（参数：事件序号）。关卡开始时的第一个事件不触发它，用 LevelStarted + EventIndex。</summary>
        public static event Action<int> EventStarted;
        /// <summary>某个事件完成（参数：事件序号）。之后等该事件的间隔时间，再开始下一个事件或结束本关。</summary>
        public static event Action<int> EventCompleted;
        /// <summary>某扇门被打开（参数：门的 id）。</summary>
        public static event Action<string> DoorOpened;
        /// <summary>收到主机发来的消息（频道, 内容）。</summary>
        public static event Action<string, string> MessageFromServer;
        /// <summary>收到对方玩家直接发来的消息（频道, 内容）。</summary>
        public static event Action<string, string> MessageFromPartner;
        /// <summary>【仅主机】收到某个玩家发给主机的消息（频道, 内容, 发送者 clientId）。</summary>
        public static event Action<string, string, ulong> ServerMessageReceived;

        [SerializeField] GameFlowConfig m_Config;

        // 会话状态：主机修改后通过 SyncStateRpc 推送给加入方。
        // 不用 NetworkVariable，是为了和关卡事件走同一条 RPC 通道，保证"先更新状态、再收到事件"的顺序。
        int m_LevelIndex = -1;
        bool m_HostIsA = true;
        int m_SpawnPhase;
        int m_EventIndex;
        SessionState m_State = SessionState.Idle;
        int m_LoadCounter;

        // 仅主机使用
        string m_LoadedScene;
        int m_PendingLevel = -1;
        Coroutine m_DelayRoutine;
        bool m_BetweenEvents;

        ExitSync m_Exit;
        PrivateChoices m_Choices;

        // ───── 查询 ─────
        public GameFlowConfig Config => m_Config;
        public SessionState State => m_State;
        public int LevelIndex => m_LevelIndex;
        public int SpawnPhase => m_SpawnPhase;
        /// <summary>当前关卡里正在进行的事件序号。失败重开时从这个事件开始。</summary>
        public int EventIndex => m_EventIndex;
        /// <summary>每次开始加载关卡（含重开）+1，用于判断玩家是否已被放到本次的出生点。</summary>
        public int LoadCounter => m_LoadCounter;
        public bool IsPlaying => m_State == SessionState.Playing;

        public LevelEntry CurrentLevel =>
            m_Config != null && m_LevelIndex >= 0 && m_LevelIndex < m_Config.levels.Count
                ? m_Config.levels[m_LevelIndex]
                : null;

        public bool TalkAllowed => CurrentLevel != null && CurrentLevel.talkAllowed;

        public PlayerRole GetRole(ulong clientId)
        {
            var isHost = clientId == NetworkManager.ServerClientId;
            return isHost == m_HostIsA ? PlayerRole.A : PlayerRole.B;
        }

        public PlayerRole LocalRole => GetRole(NetworkManager.LocalClientId);

        /// <summary>【仅主机】找到担任某角色的玩家。</summary>
        public bool TryGetClientId(PlayerRole role, out ulong clientId)
        {
            foreach (var id in NetworkManager.ConnectedClientsIds)
            {
                if (GetRole(id) == role)
                {
                    clientId = id;
                    return true;
                }
            }
            clientId = 0;
            return false;
        }

        // ───── 生命周期 ─────
        void Awake()
        {
            m_Exit = GetComponent<ExitSync>();
            m_Choices = GetComponent<PrivateChoices>();
        }

        public override void OnNetworkSpawn()
        {
            Instance = this;

            if (IsServer)
            {
                NetworkManager.SceneManager.OnLoadEventCompleted += OnLoadEventCompleted;
                NetworkManager.SceneManager.OnUnloadEventCompleted += OnUnloadEventCompleted;
                // 等一帧，确保两边的会话对象都已生成完毕再开始
                StartCoroutine(StartRunNextFrame());
            }
        }

        IEnumerator StartRunNextFrame()
        {
            yield return null;
            StartRun(m_Config.startLevelIndex);
        }

        public override void OnNetworkDespawn()
        {
            if (IsServer && NetworkManager != null && NetworkManager.SceneManager != null)
            {
                NetworkManager.SceneManager.OnLoadEventCompleted -= OnLoadEventCompleted;
                NetworkManager.SceneManager.OnUnloadEventCompleted -= OnUnloadEventCompleted;
            }
            if (Instance == this) Instance = null;
        }

        /// <summary>【仅主机】把当前会话状态推送给加入方。每次修改状态后、发送事件前调用。</summary>
        void PushState()
        {
            SyncStateRpc(m_LevelIndex, m_HostIsA, m_SpawnPhase, m_EventIndex, m_State, m_LoadCounter);
        }

        void SetHostIsA(bool hostIsA)
        {
            if (m_HostIsA == hostIsA) return;
            m_HostIsA = hostIsA;
            LocalRoleChanged?.Invoke(LocalRole);
        }

        [Rpc(SendTo.NotServer)]
        void SyncStateRpc(int levelIndex, bool hostIsA, int spawnPhase, int eventIndex, SessionState state, int loadCounter)
        {
            var roleChanged = hostIsA != m_HostIsA;
            m_LevelIndex = levelIndex;
            m_HostIsA = hostIsA;
            m_SpawnPhase = spawnPhase;
            m_EventIndex = eventIndex;
            m_State = state;
            m_LoadCounter = loadCounter;
            if (roleChanged) LocalRoleChanged?.Invoke(LocalRole);
        }

        // ═════════════ 关卡流程（仅主机） ═════════════

        /// <summary>【仅主机】从指定关卡开始新的一局，清空所有隐藏选择。</summary>
        public void StartRun(int levelIndex)
        {
            if (!IsServer) return;
            m_Choices.ServerResetAll();
            m_EventIndex = levelIndex == m_Config.startLevelIndex ? Mathf.Max(0, m_Config.startEventIndex) : 0;
            GoToLevel(levelIndex);
        }

        /// <summary>
        /// 【仅主机】当前关失败：通知两人，延迟后两人一起重开当前关。
        /// 指定了死者时，两人先看死亡字幕卡（死者看"你死了"，另一人看"A/B 死了"），播完再重开。
        /// </summary>
        public void FailLevel(string reason, PlayerRole? victim = null)
        {
            if (!IsServer || m_State != SessionState.Playing) return;
            m_State = SessionState.Failed;
            PushState();
            LevelFailedRpc(reason ?? "", victim.HasValue ? (int)victim.Value : -1);
            RunDelayed(victim.HasValue ? m_Config.deathCardSeconds : m_Config.failRestartDelay, RestartLevel);
        }

        /// <summary>最近一次失败的死者（没有人死则为 null）。在 LevelFailed 回调里读取。</summary>
        public PlayerRole? FailVictim { get; private set; }

        /// <summary>【仅主机】立即重开当前关，从当前事件开始。</summary>
        public void RestartLevel()
        {
            if (!IsServer || m_State == SessionState.Loading) return;
            GoToLevel(m_LevelIndex);
        }

        /// <summary>【仅主机】当前关完成，进入下一关。</summary>
        public void CompleteLevel()
        {
            if (!IsServer || m_State != SessionState.Playing) return;
            m_State = SessionState.Completed;
            PushState();
            LevelCompletedRpc();
            m_EventIndex = 0;
            GoToLevel(m_LevelIndex + 1);
        }

        /// <summary>【仅主机，调试用】直接跳到某关（从第一个事件开始）。</summary>
        public void JumpToLevel(int levelIndex)
        {
            if (!IsServer || m_State == SessionState.Loading) return;
            m_EventIndex = 0;
            GoToLevel(levelIndex);
        }

        // ═════════════ 事件推进 ═════════════

        /// <summary>
        /// 任意一方调用：报告某个事件完成。只有它正是当前事件时才生效，
        /// 主机随即进入下一个事件；最后一个事件完成则本关结束。
        /// </summary>
        public void RequestCompleteEvent(int eventIndex)
        {
            if (IsServer) ServerCompleteEvent(eventIndex);
            else RequestCompleteEventRpc(eventIndex);
        }

        [Rpc(SendTo.Server)]
        void RequestCompleteEventRpc(int eventIndex) => ServerCompleteEvent(eventIndex);

        void ServerCompleteEvent(int eventIndex)
        {
            if (!IsServer || m_State != SessionState.Playing || m_BetweenEvents || eventIndex != m_EventIndex) return;

            var context = FindContext(m_LoadedScene);
            var count = context != null ? context.EventCount : 0;
            var ev = context != null ? context.GetEvent(eventIndex) : null;
            var gap = ev != null ? ev.DelayAfter : 0f;
            var last = m_EventIndex + 1 >= count;

            // 先通知两边执行完成后的步骤；序号立刻前进，间隔里失败的话从下一个事件重开
            EventCompletedRpc(eventIndex);
            if (!last)
            {
                m_EventIndex++;
                PushState();
            }

            m_BetweenEvents = true;
            RunDelayed(gap, () =>
            {
                m_BetweenEvents = false;
                if (last) CompleteLevel();
                else EventStartedRpc(m_EventIndex);
            });
        }

        /// <summary>【仅主机，调试用】重新加载本关，并从指定事件开始。</summary>
        public void JumpToEvent(int eventIndex)
        {
            if (!IsServer || m_State == SessionState.Loading) return;
            var context = FindContext(m_LoadedScene);
            var count = context != null ? context.EventCount : 0;
            if (count == 0) return;
            m_EventIndex = Mathf.Clamp(eventIndex, 0, count - 1);
            GoToLevel(m_LevelIndex);
        }

        /// <summary>
        /// 【仅主机】关卡中途交换 A/B，并把两人放到 LevelContext 中指定阶段的出生点。
        /// newSpawnPhase &lt; 0 表示不换出生点组，只交换角色（两人原地不动）。
        /// </summary>
        public void SwapRoles(int newSpawnPhase = -1)
        {
            if (!IsServer || m_State != SessionState.Playing) return;
            SetHostIsA(!m_HostIsA);
            if (newSpawnPhase >= 0) m_SpawnPhase = newSpawnPhase;
            PushState();
            if (newSpawnPhase >= 0) PlacePlayers();
        }

        /// <summary>【仅主机】在两台电脑上打开当前关卡里 id 对应的门。</summary>
        public void OpenDoor(string doorId)
        {
            if (!IsServer) return;
            OpenDoorRpc(doorId);
        }

        void GoToLevel(int index)
        {
            if (m_DelayRoutine != null)
            {
                StopCoroutine(m_DelayRoutine);
                m_DelayRoutine = null;
            }
            m_BetweenEvents = false;

            if (index < 0) index = 0;
            if (index >= m_Config.levels.Count)
            {
                m_State = SessionState.Finished;
                PushState();
                RunFinishedRpc();
                return;
            }

            m_PendingLevel = index;
            m_State = SessionState.Loading;
            m_LoadCounter++;
            PushState();

            if (!string.IsNullOrEmpty(m_LoadedScene))
            {
                var scene = SceneManager.GetSceneByName(m_LoadedScene);
                var status = NetworkManager.SceneManager.UnloadScene(scene);
                if (status != SceneEventProgressStatus.Started)
                    Debug.LogError($"[GameSession] 卸载场景 {m_LoadedScene} 失败：{status}");
                // 等 OnUnloadEventCompleted 后再加载
            }
            else
            {
                LoadPending();
            }
        }

        void LoadPending()
        {
            var entry = m_Config.levels[m_PendingLevel];
            m_LevelIndex = m_PendingLevel;
            SetHostIsA(entry.hostRole == PlayerRole.A);
            m_SpawnPhase = 0;
            PushState();

            var status = NetworkManager.SceneManager.LoadScene(entry.sceneName, LoadSceneMode.Additive);
            if (status != SceneEventProgressStatus.Started)
                Debug.LogError($"[GameSession] 加载场景 {entry.sceneName} 失败：{status}（场景是否已加入 Build Profiles 的场景列表？）");
        }

        void OnUnloadEventCompleted(string sceneName, LoadSceneMode mode, List<ulong> completed, List<ulong> timedOut)
        {
            if (sceneName != m_LoadedScene) return;
            m_LoadedScene = null;
            if (m_PendingLevel >= 0) LoadPending();
        }

        void OnLoadEventCompleted(string sceneName, LoadSceneMode mode, List<ulong> completed, List<ulong> timedOut)
        {
            if (m_PendingLevel < 0 || sceneName != m_Config.levels[m_PendingLevel].sceneName) return;

            m_LoadedScene = sceneName;
            m_PendingLevel = -1;
            if (timedOut != null && timedOut.Count > 0)
                Debug.LogWarning($"[GameSession] 有玩家加载 {sceneName} 超时：{string.Join(",", timedOut)}");

            var context = FindContext(sceneName);
            m_Exit.ServerOnLevelStart(context != null && context.ExitLockedAtStart);
            PlacePlayers();
            m_State = SessionState.Playing;
            PushState();
            LevelStartedRpc();
        }

        static LevelContext FindContext(string sceneName)
        {
            var scene = SceneManager.GetSceneByName(sceneName);
            if (!scene.IsValid()) return null;
            foreach (var root in scene.GetRootGameObjects())
            {
                var ctx = root.GetComponentInChildren<LevelContext>(true);
                if (ctx != null) return ctx;
            }
            return null;
        }

        void PlacePlayers()
        {
            var context = FindContext(m_LoadedScene);
            if (context == null)
            {
                Debug.LogError($"[GameSession] 场景 {m_LoadedScene} 中找不到 LevelContext，无法放置玩家");
                return;
            }

            foreach (var client in NetworkManager.ConnectedClientsList)
            {
                if (client.PlayerObject == null) continue;
                var player = client.PlayerObject.GetComponent<NetPlayer>();
                if (player == null) continue;

                var spawn = context.GetSpawn(GetRole(client.ClientId), m_SpawnPhase, m_EventIndex);
                var pos = spawn != null ? spawn.position : Vector3.zero;
                var rot = spawn != null ? spawn.rotation : Quaternion.identity;
                player.TeleportRpc(pos, rot, m_LoadCounter);
            }
        }

        void RunDelayed(float seconds, Action action)
        {
            if (m_DelayRoutine != null) StopCoroutine(m_DelayRoutine);
            m_DelayRoutine = StartCoroutine(DelayRoutine(seconds, action));
        }

        IEnumerator DelayRoutine(float seconds, Action action)
        {
            yield return new WaitForSeconds(seconds);
            m_DelayRoutine = null;
            action();
        }

        /// <summary>【仅主机】延迟执行（关卡切换时自动取消）。</summary>
        public void ServerRunDelayed(float seconds, Action action) => RunDelayed(seconds, action);

        // ═════════════ 失败请求（任意一方可调用） ═════════════

        /// <summary>任意一方调用：报告当前关失败，两人一起重开。</summary>
        public void RequestFail(string reason, PlayerRole? victim = null)
        {
            if (IsServer) FailLevel(reason, victim);
            else RequestFailRpc(reason ?? "", victim.HasValue ? (int)victim.Value : -1);
        }

        [Rpc(SendTo.Server)]
        void RequestFailRpc(string reason, int victim) => FailLevel(reason, victim < 0 ? (PlayerRole?)null : (PlayerRole)victim);

        // ═════════════ 通用消息 ═════════════

        /// <summary>任意一方调用：发消息给主机（主机端通过 ServerMessageReceived 接收）。</summary>
        public void SendToServer(string channel, string payload)
        {
            if (IsServer) ServerMessageReceived?.Invoke(channel, payload, NetworkManager.LocalClientId);
            else MsgToServerRpc(channel, payload ?? "");
        }

        /// <summary>任意一方调用：直接发消息给对方玩家（对方通过 MessageFromPartner 接收）。适合低频同步，如摄像头转向、画板笔画。</summary>
        public void SendToPartner(string channel, string payload) => MsgToPartnerRpc(channel, payload ?? "");

        /// <summary>【仅主机】发消息给两人（两台电脑都通过 MessageFromServer 接收）。</summary>
        public void Broadcast(string channel, string payload)
        {
            if (!IsServer) return;
            MsgToAllRpc(channel, payload ?? "");
        }

        /// <summary>【仅主机】只发给担任某角色的玩家。</summary>
        public void SendToRole(PlayerRole role, string channel, string payload)
        {
            if (!IsServer || !TryGetClientId(role, out var id)) return;
            MsgToTargetRpc(channel, payload ?? "", RpcTarget.Single(id, RpcTargetUse.Temp));
        }

        [Rpc(SendTo.Server)]
        void MsgToServerRpc(string channel, string payload, RpcParams rpcParams = default)
            => ServerMessageReceived?.Invoke(channel, payload, rpcParams.Receive.SenderClientId);

        [Rpc(SendTo.NotMe)]
        void MsgToPartnerRpc(string channel, string payload) => MessageFromPartner?.Invoke(channel, payload);

        [Rpc(SendTo.ClientsAndHost)]
        void MsgToAllRpc(string channel, string payload) => MessageFromServer?.Invoke(channel, payload);

        [Rpc(SendTo.SpecifiedInParams)]
        void MsgToTargetRpc(string channel, string payload, RpcParams rpcParams) => MessageFromServer?.Invoke(channel, payload);

        // ═════════════ 广播事件 ═════════════

        [Rpc(SendTo.ClientsAndHost)]
        void LevelStartedRpc() => LevelStarted?.Invoke(CurrentLevel);

        [Rpc(SendTo.ClientsAndHost)]
        void LevelFailedRpc(string reason, int victim)
        {
            FailVictim = victim < 0 ? (PlayerRole?)null : (PlayerRole)victim;
            LevelFailed?.Invoke(CurrentLevel, reason);
        }

        [Rpc(SendTo.ClientsAndHost)]
        void LevelCompletedRpc() => LevelCompleted?.Invoke(CurrentLevel);

        [Rpc(SendTo.ClientsAndHost)]
        void EventStartedRpc(int eventIndex) => EventStarted?.Invoke(eventIndex);

        [Rpc(SendTo.ClientsAndHost)]
        void EventCompletedRpc(int eventIndex) => EventCompleted?.Invoke(eventIndex);

        [Rpc(SendTo.ClientsAndHost)]
        void RunFinishedRpc() => RunFinished?.Invoke();

        [Rpc(SendTo.ClientsAndHost)]
        void OpenDoorRpc(string doorId)
        {
            if (LevelContext.Current != null) LevelContext.Current.OpenDoor(doorId);
            DoorOpened?.Invoke(doorId);
        }
    }
}
