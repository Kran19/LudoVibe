using System;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace LudoVibe
{
    /// <summary>
    /// Host-authoritative NGO NetworkBehaviour hosting AuthoritativeLudoSession and routing validated
    /// RPC traffic between connected clients and the single authoritative LudoEngine.
    /// </summary>
    [RequireComponent(typeof(NetworkObject))]
    public sealed class NetworkLudoAuthorityBehaviour : NetworkBehaviour
    {
        public static NetworkLudoAuthorityBehaviour ActiveInstance { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => ActiveInstance = null;

        private readonly Dictionary<ulong, string> _clientToPlayer = new Dictionary<ulong, string>();
        private readonly Dictionary<string, ulong> _playerToClient = new Dictionary<string, ulong>();

        private AuthoritativeLudoSession _session;
        private OnlineLobbyRosterPayload _latestRoster;

        public AuthoritativeLudoSession ServerSession => _session;
        public OnlineLobbyRosterPayload LatestRoster => _latestRoster;

        public event Action<AuthoritativePacket> OnClientPacketReceived;
        public event Action<OnlineLobbyRosterPayload> OnClientRosterReceived;
        public event Action<PlayerColor, int> OnClientEmojiReceived;
        public event Action<ulong, string> OnServerClientDisconnected;

        public override void OnNetworkSpawn()
        {
            ActiveInstance = this;
            if (IsServer)
            {
                if (_session == null) _session = new AuthoritativeLudoSession();
                _session.OnBroadcast -= HandleSessionBroadcast;
                _session.OnBroadcast += HandleSessionBroadcast;
                _session.OnSendToPlayer -= HandleSessionDirect;
                _session.OnSendToPlayer += HandleSessionDirect;
            }
        }

        public override void OnNetworkDespawn()
        {
            if (_session != null)
            {
                _session.OnBroadcast -= HandleSessionBroadcast;
                _session.OnSendToPlayer -= HandleSessionDirect;
            }
            if (ActiveInstance == this) ActiveInstance = null;
        }

        private void Update()
        {
            if (IsSpawned && IsServer && _session != null && _session.Engine.IsActive)
            {
                _session.TickServer(Time.unscaledDeltaTime);
            }
        }

        public void BindClientIdentity(ulong ngoClientId, string playerId)
        {
            if (string.IsNullOrEmpty(playerId)) return;
            _clientToPlayer[ngoClientId] = playerId;
            _playerToClient[playerId] = ngoClientId;
        }

        public bool TryGetPlayerId(ulong ngoClientId, out string playerId)
            => _clientToPlayer.TryGetValue(ngoClientId, out playerId);

        public void NotifyClientDisconnectedOnServer(ulong ngoClientId)
        {
            if (!IsServer) return;
            if (_clientToPlayer.TryGetValue(ngoClientId, out string playerId))
            {
                _session?.HandlePlayerDisconnect(playerId);
                OnServerClientDisconnected?.Invoke(ngoClientId, playerId);
            }
        }

        public void NotifyClientReconnectedOnServer(ulong ngoClientId, string playerId)
        {
            if (!IsServer || string.IsNullOrEmpty(playerId)) return;
            BindClientIdentity(ngoClientId, playerId);
            _session?.HandlePlayerReconnect(playerId);
            if (_latestRoster != null)
                SendDirectRoster(ngoClientId, _latestRoster);
        }

        public void StartAuthoritativeMatch(
            MatchSetupConfig cfg,
            List<(string PlayerId, string DisplayName, int AvatarIdx)> participants,
            OnlineLobbyRosterPayload roster,
            LudoRuleSet ruleSet = null,
            string matchId = null,
            int? deterministicSeed = null)
        {
            if (!IsServer) return;
            if (_session == null) _session = new AuthoritativeLudoSession();

            _session.OnBroadcast -= HandleSessionBroadcast;
            _session.OnBroadcast += HandleSessionBroadcast;
            _session.OnSendToPlayer -= HandleSessionDirect;
            _session.OnSendToPlayer += HandleSessionDirect;

            _session.CreateSession(cfg, participants, ruleSet, matchId, deterministicSeed, allowAiFill: false);

            if (roster != null)
            {
                roster.MatchStarted = true;
                roster.ActiveMatchId = _session.Engine.MatchId;
                for (int i = 0; i < roster.Seats.Count; i++)
                {
                    if (_session.TryGetSeatColor(roster.Seats[i].PlayerId, out var c))
                        roster.Seats[i].Color = c;
                }
                PublishRoster(roster);
            }
        }

        public void PublishRoster(OnlineLobbyRosterPayload roster)
        {
            if (!IsServer || roster == null) return;
            _latestRoster = roster;
            string wire = OnlineProtocolVersion.SerializeRoster(roster);
            BroadcastWireClientRpc(wire);
        }

        public void SendDirectRoster(ulong clientId, OnlineLobbyRosterPayload roster)
        {
            if (!IsServer || roster == null) return;
            string wire = OnlineProtocolVersion.SerializeRoster(roster);
            SendDirectWireClientRpc(wire, RpcTarget.Single(clientId, RpcTargetUse.Temp));
        }

        public void AbortMatchFromServer(string reason)
        {
            if (!IsServer || _session == null) return;
            _session.AbortMatch(reason);
        }

        public void SendClientCommandWire(string wireJson)
        {
            if (!IsSpawned) return;
            SubmitWireServerRpc(wireJson);
        }

        public void RequestSnapshotWire(string matchId)
        {
            if (!IsSpawned) return;
            string wire = OnlineProtocolVersion.SerializeSnapshotRequest(matchId);
            SubmitWireServerRpc(wire);
        }

        public void SendEmojiWire(string matchId, PlayerColor color, int emojiIndex)
        {
            if (!IsSpawned) return;
            string wire = OnlineProtocolVersion.SerializeEmoji(matchId, color, emojiIndex);
            SubmitWireServerRpc(wire);
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        private void SubmitWireServerRpc(string wireJson, RpcParams rpcParams = default)
        {
            if (!IsServer) return;
            ulong senderClientId = rpcParams.Receive.SenderClientId;

            if (!_clientToPlayer.TryGetValue(senderClientId, out string senderPlayerId) || string.IsNullOrEmpty(senderPlayerId))
            {
                Debug.LogWarning($"[LudoVibe.Online] Rejected command from unauthenticated NGO ClientId={senderClientId}.");
                return;
            }

            if (!OnlineProtocolVersion.ValidateAndDeserialize(wireJson, out var msg, out string err))
            {
                Debug.LogWarning($"[LudoVibe.Online] Rejected malformed wire from {senderPlayerId}: {err}");
                return;
            }

            if (msg.Kind == OnlineWireKind.Command)
            {
                var cmd = OnlineProtocolVersion.ExtractCommand(msg);
                _session?.HandleClientCommand(senderPlayerId, cmd);
            }
            else if (msg.Kind == OnlineWireKind.RequestSnapshot)
            {
                if (_session != null)
                {
                    if (_session.IsSeatDisconnectedOrBot(senderPlayerId))
                        _session.HandlePlayerReconnect(senderPlayerId);
                    else if (_session.TryGetSeatColor(senderPlayerId, out _))
                        _session.SendSnapshotToPlayer(senderPlayerId);
                }
            }
            else if (msg.Kind == OnlineWireKind.EmojiReaction)
            {
                if (_session != null && _session.TryGetSeatColor(senderPlayerId, out var ownedColor))
                {
                    string safeEmoji = OnlineProtocolVersion.SerializeEmoji(_session.Engine.MatchId, ownedColor, msg.EmojiIndex);
                    BroadcastWireClientRpc(safeEmoji);
                }
            }
        }

        [Rpc(SendTo.ClientsAndHost)]
        private void BroadcastWireClientRpc(string wireJson)
        {
            ProcessInboundClientWire(wireJson);
        }

        [Rpc(SendTo.SpecifiedInParams)]
        private void SendDirectWireClientRpc(string wireJson, RpcParams rpcParams = default)
        {
            ProcessInboundClientWire(wireJson);
        }

        private void ProcessInboundClientWire(string wireJson)
        {
            if (!OnlineProtocolVersion.ValidateAndDeserialize(wireJson, out var msg, out string err))
            {
                Debug.LogWarning($"[LudoVibe.Online] Dropped invalid server wire payload: {err}");
                return;
            }

            if (msg.Kind == OnlineWireKind.AuthoritativePacket)
            {
                if (OnlineProtocolVersion.TryBuildPacketFromWire(msg, out var pkt, out string pktErr))
                    OnClientPacketReceived?.Invoke(pkt);
                else
                    Debug.LogWarning($"[LudoVibe.Online] Dropped invalid packet: {pktErr}");
            }
            else if (msg.Kind == OnlineWireKind.LobbyRoster)
            {
                try
                {
                    var roster = JsonUtility.FromJson<OnlineLobbyRosterPayload>(msg.RosterJson);
                    if (roster != null)
                    {
                        _latestRoster = roster;
                        OnClientRosterReceived?.Invoke(roster);
                    }
                }
                catch (Exception e)
                {
                    Debug.LogWarning($"[LudoVibe.Online] Failed to parse lobby roster: {e.Message}");
                }
            }
            else if (msg.Kind == OnlineWireKind.EmojiReaction)
            {
                OnClientEmojiReceived?.Invoke((PlayerColor)msg.ActorColor, msg.EmojiIndex);
            }
        }

        private void HandleSessionBroadcast(AuthoritativePacket pkt)
        {
            if (!IsServer || !IsSpawned || pkt == null) return;
            string wire = OnlineProtocolVersion.SerializePacket(pkt);
            if (!string.IsNullOrEmpty(wire))
                BroadcastWireClientRpc(wire);
        }

        private void HandleSessionDirect(string targetPlayerId, AuthoritativePacket pkt)
        {
            if (!IsServer || !IsSpawned || pkt == null || string.IsNullOrEmpty(targetPlayerId)) return;
            if (!_playerToClient.TryGetValue(targetPlayerId, out ulong clientId)) return;

            string wire = OnlineProtocolVersion.SerializePacket(pkt);
            if (!string.IsNullOrEmpty(wire))
                SendDirectWireClientRpc(wire, RpcTarget.Single(clientId, RpcTargetUse.Temp));
        }
    }
}
