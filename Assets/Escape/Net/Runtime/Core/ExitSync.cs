using System;
using Unity.Netcode;
using UnityEngine;

namespace Escape.Net
{
    /// <summary>
    /// 出口双人确认：A、B 各按一下出口按钮，两次按下的时间差在窗口内（默认 0.5 秒）则开门并进入下一关。
    /// 按下时刻用两台电脑共享的服务器时间记录，网络延迟不会影响判定。
    /// </summary>
    public class ExitSync : NetworkBehaviour
    {
        public const string ExitDoorId = "exit";

        public static ExitSync Instance { get; private set; }

        /// <summary>本机按下已发出（只在按下的人自己电脑上触发）。</summary>
        public static event Action LocalPressSent;
        /// <summary>两人没对上，按下作废（两台电脑都触发）。</summary>
        public static event Action SyncMissed;
        /// <summary>两人对上，出口打开（两台电脑都触发）。</summary>
        public static event Action ExitOpened;

        // 由主机通过 SyncExitRpc 推送（与关卡事件同一通道，保证顺序）
        bool m_Locked;
        bool m_Opened;

        GameSession m_Session;
        ExitSyncJudge m_Judge;

        public bool IsLocked => m_Locked;
        public bool IsOpened => m_Opened;

        void Awake() => m_Session = GetComponent<GameSession>();

        public override void OnNetworkSpawn()
        {
            Instance = this;
            if (IsServer)
            {
                var cfg = m_Session.Config;
                m_Judge = new ExitSyncJudge(cfg.exitSyncWindow, cfg.exitPressGrace);
            }
        }

        public override void OnNetworkDespawn()
        {
            if (Instance == this) Instance = null;
        }

        /// <summary>本机玩家按下出口按钮。返回 false 表示当前不能按（未开始/已上锁/已打开）。</summary>
        public bool Press()
        {
            if (!IsSpawned || !m_Session.IsPlaying || m_Locked || m_Opened) return false;
            PressRpc(NetworkManager.ServerTime.Time);
            LocalPressSent?.Invoke();
            return true;
        }

        /// <summary>【仅主机】给出口上锁/解锁（比如谜题解开前不允许过关）。</summary>
        public void ServerSetLocked(bool locked)
        {
            if (!IsServer) return;
            m_Locked = locked;
            if (locked) m_Judge.Reset();
            SyncExitRpc(m_Locked, m_Opened);
        }

        internal void ServerOnLevelStart(bool lockedAtStart)
        {
            m_Judge.Reset();
            m_Opened = false;
            m_Locked = lockedAtStart;
            SyncExitRpc(m_Locked, m_Opened);
        }

        [Rpc(SendTo.Server)]
        void PressRpc(double pressTime, RpcParams rpcParams = default)
        {
            if (!m_Session.IsPlaying || m_Locked || m_Opened) return;

            var role = m_Session.GetRole(rpcParams.Receive.SenderClientId);
            switch (m_Judge.Register(role, pressTime))
            {
                case ExitSyncJudge.Result.Matched:
                    ServerOpen();
                    break;
                case ExitSyncJudge.Result.Missed:
                    SyncMissedRpc();
                    break;
            }
        }

        void Update()
        {
            if (!IsServer || !IsSpawned || m_Judge == null) return;
            if (!m_Session.IsPlaying || m_Opened) return;
            if (m_Judge.Expire(NetworkManager.ServerTime.Time))
                SyncMissedRpc();
        }

        void ServerOpen()
        {
            m_Judge.Reset();
            m_Opened = true;
            SyncExitRpc(m_Locked, m_Opened);
            m_Session.OpenDoor(ExitDoorId);
            ExitOpenedRpc();
            m_Session.ServerRunDelayed(m_Session.Config.exitToNextLevelDelay, m_Session.CompleteLevel);
        }

        [Rpc(SendTo.NotServer)]
        void SyncExitRpc(bool locked, bool opened)
        {
            m_Locked = locked;
            m_Opened = opened;
        }

        [Rpc(SendTo.ClientsAndHost)]
        void SyncMissedRpc() => SyncMissed?.Invoke();

        [Rpc(SendTo.ClientsAndHost)]
        void ExitOpenedRpc() => ExitOpened?.Invoke();
    }
}
