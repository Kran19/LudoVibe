using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Unity.Netcode;
using Unity.Services.Multiplayer;
using UnityEngine;

namespace LudoVibe
{
    public enum RoomJoinErrorKind
    {
        None = 0,
        InvalidCode = 1,
        RoomFull = 2,
        RoomClosed = 3,
        ConnectionError = 4,
        AuthFailed = 5,
        NotEnoughReadyPlayers = 6
    }

    public readonly struct RoomOperationResult
    {
        public readonly bool Succeeded;
        public readonly RoomJoinErrorKind ErrorKind;
        public readonly string Message;
        public readonly string RoomCode;

        public RoomOperationResult(bool succeeded, RoomJoinErrorKind errorKind = RoomJoinErrorKind.None, string message = null, string roomCode = null)
        {
            Succeeded = succeeded;
            ErrorKind = errorKind;
            Message = message ?? string.Empty;
            RoomCode = roomCode ?? string.Empty;
        }
    }

    /// <summary>
    /// Manages private 2-4 player Relay rooms via Unity Multiplayer Services Sessions (v2.4.1).
    /// Enforces human-only seats, server-side connection approval, ready checks, and safe cleanup.
    /// </summary>
    public sealed class MultiplayerSessionService
    {
        private const string PropName = "name";
        private const string PropAvatar = "avatar";
        private const string PropSkin = "skin";
        private const string PropReady = "ready";

        private readonly UgsAuthenticationService _auth;
        private ISession _session;
        private NetworkLudoAuthorityBehaviour _authority;
        private OnlineLobbyRosterPayload _roster = new OnlineLobbyRosterPayload();
        private bool _isTransitioningMatchStart;
        private bool _isShuttingDown;

        public bool IsInSession => _session != null;
        public bool IsHost => _session != null && _session.IsHost;
        public string RoomCode => _session?.Code ?? _roster?.RoomCode ?? string.Empty;
        public string SessionId => _session?.Id ?? string.Empty;
        public OnlineLobbyRosterPayload CurrentRoster => _roster;
        public NetworkLudoAuthorityBehaviour Authority => _authority;

        public event Action<OnlineLobbyRosterPayload> OnRosterUpdated;
        public event Action<string> OnSessionClosed;
        public event Action<string> OnSessionConnectionLost;

        public MultiplayerSessionService(UgsAuthenticationService auth)
        {
            _auth = auth ?? throw new ArgumentNullException(nameof(auth));
        }

        public bool CanHostStartMatch(out string reason)
        {
            if (!IsHost)
            {
                reason = "Only the room host can start the match.";
                return false;
            }
            if (_roster == null || _roster.Seats == null || _roster.Seats.Count < 2)
            {
                reason = "Waiting for at least 2 human players to join.";
                return false;
            }
            int connectedReady = 0;
            for (int i = 0; i < _roster.Seats.Count; i++)
            {
                var s = _roster.Seats[i];
                if (!s.IsConnected)
                {
                    reason = $"{s.DisplayName} is currently disconnected.";
                    return false;
                }
                if (!s.IsReady)
                {
                    reason = $"Waiting for {s.DisplayName} to tap Ready.";
                    return false;
                }
                connectedReady++;
            }
            if (connectedReady < 2)
            {
                reason = "Need at least 2 connected ready players.";
                return false;
            }
            reason = string.Empty;
            return true;
        }

        public async Task<RoomOperationResult> CreatePrivateRoomAsync(int capacity, string displayName, int avatarIndex, string tokenSkin)
        {
            int cap = Mathf.Clamp(capacity, 2, 4);
            var authRes = await _auth.EnsureSignedInAsync();
            if (!authRes.Succeeded)
                return new RoomOperationResult(false, RoomJoinErrorKind.AuthFailed, authRes.FailureReason);

            await LeaveRoomInternalAsync(silent: true);

            try
            {
                var nm = MultiplayerBootstrap.EnsureNetworkManager(ValidateClientApproval);
                MultiplayerBootstrap.SetConnectionPayload(nm, authRes.PlayerId, "CREATE");

                var opts = new SessionOptions
                {
                    Name = $"LudoVibe_{cap}P",
                    MaxPlayers = cap,
                    IsPrivate = true,
                    IsLocked = false,
                    PlayerProperties = BuildPlayerProps(displayName, avatarIndex, tokenSkin, ready: false)
                }.WithRelayNetwork();

                IHostSession hostSession = await MultiplayerService.Instance.CreateSessionAsync(opts);
                _session = hostSession;
                _isShuttingDown = false;
                SubscribeSessionEvents(_session);

                _authority = MultiplayerBootstrap.SpawnAuthorityOnServer(nm);
                if (_authority == null)
                {
                    await LeaveRoomInternalAsync(silent: true);
                    return new RoomOperationResult(false, RoomJoinErrorKind.ConnectionError, "Failed to spawn network authority.");
                }

                _authority.BindClientIdentity(NetworkManager.ServerClientId, authRes.PlayerId);
                BindServerTransportEvents(nm);
                RebuildHostRoster(cap, matchStarted: false, activeMatchId: string.Empty);

                return new RoomOperationResult(true, RoomJoinErrorKind.None, string.Empty, _session.Code);
            }
            catch (SessionException ex)
            {
                await LeaveRoomInternalAsync(silent: true);
                return ClassifySessionException(ex);
            }
            catch (Exception ex)
            {
                await LeaveRoomInternalAsync(silent: true);
                return new RoomOperationResult(false, RoomJoinErrorKind.ConnectionError, $"Unable to create room: {ex.Message}");
            }
        }

        public async Task<RoomOperationResult> JoinPrivateRoomAsync(string roomCode, string displayName, int avatarIndex, string tokenSkin)
        {
            string cleanCode = (roomCode ?? string.Empty).Trim().ToUpperInvariant();
            if (string.IsNullOrEmpty(cleanCode) || cleanCode.Length < 4 || cleanCode.Length > OnlineProtocolVersion.MaxRoomCodeLength)
            {
                return new RoomOperationResult(false, RoomJoinErrorKind.InvalidCode, "Enter a valid room code.");
            }

            var authRes = await _auth.EnsureSignedInAsync();
            if (!authRes.Succeeded)
                return new RoomOperationResult(false, RoomJoinErrorKind.AuthFailed, authRes.FailureReason);

            await LeaveRoomInternalAsync(silent: true);

            try
            {
                var nm = MultiplayerBootstrap.EnsureNetworkManager(null);
                MultiplayerBootstrap.SetConnectionPayload(nm, authRes.PlayerId, cleanCode);

                var joinOpts = new JoinSessionOptions
                {
                    PlayerProperties = BuildPlayerProps(displayName, avatarIndex, tokenSkin, ready: false)
                };

                _session = await MultiplayerService.Instance.JoinSessionByCodeAsync(cleanCode, joinOpts);
                _isShuttingDown = false;
                SubscribeSessionEvents(_session);

                // Wait briefly for NetworkLudoAuthorityBehaviour to replicate from Host
                int waitedMs = 0;
                while (NetworkLudoAuthorityBehaviour.ActiveInstance == null && waitedMs < 6000)
                {
                    await Task.Delay(50);
                    waitedMs += 50;
                }

                _authority = NetworkLudoAuthorityBehaviour.ActiveInstance;
                if (_authority == null)
                {
                    await LeaveRoomInternalAsync(silent: true);
                    return new RoomOperationResult(false, RoomJoinErrorKind.ConnectionError, "Connected to room, but host authority timed out.");
                }

                BindClientAuthorityEvents(_authority);
                SyncRosterFromSessionSnapshot();
                return new RoomOperationResult(true, RoomJoinErrorKind.None, string.Empty, _session.Code);
            }
            catch (SessionException ex)
            {
                await LeaveRoomInternalAsync(silent: true);
                return ClassifySessionException(ex);
            }
            catch (Exception ex)
            {
                await LeaveRoomInternalAsync(silent: true);
                return new RoomOperationResult(false, RoomJoinErrorKind.ConnectionError, $"Failed to join room: {ex.Message}");
            }
        }

        public async Task<RoomOperationResult> SetReadyAsync(bool ready)
        {
            if (_session == null || _session.CurrentPlayer == null)
                return new RoomOperationResult(false, RoomJoinErrorKind.RoomClosed, "Not currently in a room.");
            if (_roster != null && _roster.MatchStarted)
                return new RoomOperationResult(false, RoomJoinErrorKind.RoomClosed, "Match already started.");

            try
            {
                _session.CurrentPlayer.SetProperty(PropReady, new PlayerProperty(ready ? "1" : "0"));
                await _session.SaveCurrentPlayerDataAsync();
                if (IsHost)
                    RebuildHostRoster(_session.MaxPlayers, matchStarted: false, activeMatchId: string.Empty);
                else
                    SyncRosterFromSessionSnapshot();

                return new RoomOperationResult(true);
            }
            catch (Exception e)
            {
                return new RoomOperationResult(false, RoomJoinErrorKind.ConnectionError, $"Unable to update ready status: {e.Message}");
            }
        }

        public async Task<RoomOperationResult> StartOnlineMatchAsync()
        {
            if (!IsHost || _session == null || _authority == null)
                return new RoomOperationResult(false, RoomJoinErrorKind.RoomClosed, "Host session is not active.");
            if (_isTransitioningMatchStart)
                return new RoomOperationResult(false, RoomJoinErrorKind.ConnectionError, "Match start already in progress.");

            if (!CanHostStartMatch(out string gateReason))
                return new RoomOperationResult(false, RoomJoinErrorKind.NotEnoughReadyPlayers, gateReason);

            _isTransitioningMatchStart = true;
            try
            {
                // Refresh from UGS and lock room so nobody joins or drops unseen during start transition
                await _session.RefreshAsync();
                RebuildHostRoster(_session.MaxPlayers, matchStarted: false, activeMatchId: string.Empty);
                if (!CanHostStartMatch(out string recheckReason))
                    return new RoomOperationResult(false, RoomJoinErrorKind.NotEnoughReadyPlayers, recheckReason);

                var host = _session.AsHost();
                host.IsLocked = true;
                await host.SavePropertiesAsync();

                // Final safety check right before locking seats into LudoEngine
                RebuildHostRoster(_session.MaxPlayers, matchStarted: false, activeMatchId: string.Empty);
                if (!CanHostStartMatch(out string finalReason))
                {
                    host.IsLocked = false;
                    await host.SavePropertiesAsync();
                    return new RoomOperationResult(false, RoomJoinErrorKind.NotEnoughReadyPlayers, finalReason);
                }

                var participants = new List<(string PlayerId, string DisplayName, int AvatarIdx)>(_roster.Seats.Count);
                for (int i = 0; i < _roster.Seats.Count; i++)
                {
                    var s = _roster.Seats[i];
                    participants.Add((s.PlayerId, s.DisplayName, s.AvatarIndex));
                }

                var cfg = new MatchSetupConfig
                {
                    Mode = GameMode.LocalMultiplayer,
                    PlayerCount = participants.Count,
                    HumanColor = PlayerColor.Red,
                    FeeIndex = 0,
                    IsPractice = true
                };

                _authority.StartAuthoritativeMatch(cfg, participants, _roster);
                return new RoomOperationResult(true);
            }
            catch (Exception e)
            {
                return new RoomOperationResult(false, RoomJoinErrorKind.ConnectionError, $"Failed to start online match: {e.Message}");
            }
            finally
            {
                _isTransitioningMatchStart = false;
            }
        }

        public async Task<bool> TryReconnectSessionAsync()
        {
            if (_session == null) return false;
            try
            {
                await _session.ReconnectAsync();
                return true;
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[LudoVibe.Online] Session ReconnectAsync failed: {e.Message}");
                return false;
            }
        }

        public Task LeaveRoomAsync() => LeaveRoomInternalAsync(silent: false);

        private async Task LeaveRoomInternalAsync(bool silent)
        {
            if (_isShuttingDown) return;
            _isShuttingDown = true;
            try
            {
                var nm = MultiplayerBootstrap.ActiveNetworkManager;
                UnbindServerTransportEvents(nm);
                if (_authority != null)
                    _authority.OnClientRosterReceived -= HandleAuthorityRosterReceived;

                if (_session != null)
                {
                    UnsubscribeSessionEvents(_session);
                    if (_session.IsHost && _authority != null && _authority.IsSpawned && _roster != null && _roster.MatchStarted)
                        _authority.AbortMatchFromServer("Host ended the room.");

                    try
                    {
                        if (_session.IsHost) await _session.AsHost().DeleteAsync();
                        else await _session.LeaveAsync();
                    }
                    catch { /* Best-effort leave on network drop */ }
                    _session = null;
                }

                _authority = null;
                _roster = new OnlineLobbyRosterPayload();
                MultiplayerBootstrap.ShutdownNetwork();
                if (!silent) OnSessionClosed?.Invoke("Left the room.");
            }
            finally
            {
                _isShuttingDown = false;
            }
        }

        private bool ValidateClientApproval(byte[] payload, ulong clientNetworkId)
        {
            if (clientNetworkId == NetworkManager.ServerClientId)
                return true;

            if (!MultiplayerBootstrap.TryParseConnectionPayload(payload, out _, out string playerId, out string roomCode))
                return false;
            if (_session == null)
                return false;
            if (!string.IsNullOrEmpty(_session.Code) && !string.Equals(roomCode, _session.Code, StringComparison.OrdinalIgnoreCase))
                return false;
            if (_roster != null && _roster.MatchStarted)
            {
                // Allow ONLY original seated human players to reconnect during an active match
                bool seated = _roster.Seats.Exists(s => s.PlayerId == playerId);
                if (!seated) return false;
            }
            else if (!_session.HasPlayer(playerId))
            {
                return false;
            }

            if (_authority != null)
            {
                if (_roster != null && _roster.MatchStarted)
                    _authority.NotifyClientReconnectedOnServer(clientNetworkId, playerId);
                else
                    _authority.BindClientIdentity(clientNetworkId, playerId);
            }
            return true;
        }

        private void BindServerTransportEvents(NetworkManager nm)
        {
            if (nm == null) return;
            nm.OnClientConnectedCallback -= OnServerNgoClientConnected;
            nm.OnClientConnectedCallback += OnServerNgoClientConnected;
            nm.OnClientDisconnectCallback -= OnServerNgoClientDisconnected;
            nm.OnClientDisconnectCallback += OnServerNgoClientDisconnected;
        }

        private void UnbindServerTransportEvents(NetworkManager nm)
        {
            if (nm == null) return;
            nm.OnClientConnectedCallback -= OnServerNgoClientConnected;
            nm.OnClientDisconnectCallback -= OnServerNgoClientDisconnected;
        }

        private void OnServerNgoClientConnected(ulong clientId)
        {
            if (!IsHost || _authority == null) return;
            if (_roster != null && _roster.MatchStarted)
            {
                if (_authority.TryGetPlayerId(clientId, out string pid))
                    _authority.NotifyClientReconnectedOnServer(clientId, pid);
            }
            else
            {
                RebuildHostRoster(_session != null ? _session.MaxPlayers : 4, matchStarted: false, activeMatchId: string.Empty);
                _authority.SendDirectRoster(clientId, _roster);
            }
        }

        private void OnServerNgoClientDisconnected(ulong clientId)
        {
            if (!IsHost || _authority == null) return;
            if (_roster != null && _roster.MatchStarted)
            {
                _authority.NotifyClientDisconnectedOnServer(clientId);
                if (_authority.TryGetPlayerId(clientId, out string pid))
                {
                    var seat = _roster.Seats.Find(s => s.PlayerId == pid);
                    if (seat != null) seat.IsConnected = false;
                    OnRosterUpdated?.Invoke(_roster);
                }
            }
            else if (_session != null)
            {
                RebuildHostRoster(_session.MaxPlayers, matchStarted: false, activeMatchId: string.Empty);
            }
        }

        private void BindClientAuthorityEvents(NetworkLudoAuthorityBehaviour authBeh)
        {
            if (authBeh == null) return;
            authBeh.OnClientRosterReceived -= HandleAuthorityRosterReceived;
            authBeh.OnClientRosterReceived += HandleAuthorityRosterReceived;
            if (authBeh.LatestRoster != null)
                HandleAuthorityRosterReceived(authBeh.LatestRoster);
        }

        private void HandleAuthorityRosterReceived(OnlineLobbyRosterPayload roster)
        {
            if (roster == null) return;
            _roster = roster;
            OnRosterUpdated?.Invoke(_roster);
        }

        private void RebuildHostRoster(int capacity, bool matchStarted, string activeMatchId)
        {
            if (_session == null) return;
            var seats = new List<OnlineSeatRosterEntry>(4);
            var players = _session.Players;
            PlayerColor[] assignedOrder = GetSeatColors(Mathf.Clamp(players.Count, 2, 4));

            for (int i = 0; i < players.Count && i < 4; i++)
            {
                var p = players[i];
                string disp = GetProp(p, PropName, $"PLAYER {i + 1}");
                int av = int.TryParse(GetProp(p, PropAvatar, "0"), out int parsedAv) ? parsedAv : 0;
                string skin = GetProp(p, PropSkin, "pin");
                bool isReady = GetProp(p, PropReady, "0") == "1";

                bool isConnected = true;
                if (matchStarted && _roster != null)
                {
                    var prev = _roster.Seats.Find(s => s.PlayerId == p.Id);
                    if (prev != null) isConnected = prev.IsConnected;
                }

                seats.Add(new OnlineSeatRosterEntry
                {
                    PlayerId = p.Id,
                    DisplayName = disp,
                    AvatarIndex = av,
                    TokenSkinId = skin,
                    Color = i < assignedOrder.Length ? assignedOrder[i] : PlayerColor.Red,
                    IsHost = p.Id == _session.Host,
                    IsReady = isReady,
                    IsConnected = isConnected,
                    ReplacedByBot = false
                });
            }

            _roster = new OnlineLobbyRosterPayload
            {
                RoomCode = _session.Code ?? string.Empty,
                Capacity = Mathf.Clamp(capacity, 2, 4),
                MatchStarted = matchStarted,
                ActiveMatchId = activeMatchId ?? string.Empty,
                Seats = seats
            };

            if (IsHost && _authority != null && _authority.IsSpawned)
                _authority.PublishRoster(_roster);

            OnRosterUpdated?.Invoke(_roster);
        }

        private void SyncRosterFromSessionSnapshot()
        {
            if (_session == null) return;
            if (_authority != null && _authority.LatestRoster != null && _authority.LatestRoster.MatchStarted)
            {
                _roster = _authority.LatestRoster;
                OnRosterUpdated?.Invoke(_roster);
                return;
            }
            RebuildHostRoster(_session.MaxPlayers, matchStarted: false, activeMatchId: string.Empty);
        }

        private void SubscribeSessionEvents(ISession s)
        {
            s.Changed += HandleSessionChanged;
            s.PlayerJoined += HandlePlayerChanged;
            s.PlayerHasLeft += HandlePlayerChanged;
            s.PlayerPropertiesChanged += HandleSessionChanged;
            s.Deleted += HandleSessionDeleted;
            s.RemovedFromSession += HandleRemovedFromSession;
            s.SessionHostChanged += HandleHostChanged;
        }

        private void UnsubscribeSessionEvents(ISession s)
        {
            s.Changed -= HandleSessionChanged;
            s.PlayerJoined -= HandlePlayerChanged;
            s.PlayerHasLeft -= HandlePlayerChanged;
            s.PlayerPropertiesChanged -= HandleSessionChanged;
            s.Deleted -= HandleSessionDeleted;
            s.RemovedFromSession -= HandleRemovedFromSession;
            s.SessionHostChanged -= HandleHostChanged;
        }

        private void HandleSessionChanged()
        {
            if (_isShuttingDown || _session == null) return;
            if (IsHost)
                RebuildHostRoster(_session.MaxPlayers, _roster != null && _roster.MatchStarted, _roster?.ActiveMatchId);
            else
                SyncRosterFromSessionSnapshot();
        }

        private void HandlePlayerChanged(string playerId) => HandleSessionChanged();

        private void HandleSessionDeleted()
        {
            if (_isShuttingDown) return;
            OnSessionClosed?.Invoke("The room was closed by the host.");
        }

        private void HandleRemovedFromSession()
        {
            if (_isShuttingDown) return;
            OnSessionClosed?.Invoke("You were disconnected from the room.");
        }

        private void HandleHostChanged(string newHostId)
        {
            // Host migration is intentionally disabled in v1 — abort safely if host left during match
            if (_isShuttingDown) return;
            OnSessionConnectionLost?.Invoke("Original host disconnected. Host migration is not enabled in this release.");
        }

        public static PlayerColor[] GetSeatColors(int playerCount)
        {
            if (playerCount <= 2) return new[] { PlayerColor.Red, PlayerColor.Yellow };
            if (playerCount == 3) return new[] { PlayerColor.Red, PlayerColor.Green, PlayerColor.Yellow };
            return new[] { PlayerColor.Red, PlayerColor.Green, PlayerColor.Yellow, PlayerColor.Blue };
        }

        private static Dictionary<string, PlayerProperty> BuildPlayerProps(string displayName, int avatarIdx, string skin, bool ready)
        {
            return new Dictionary<string, PlayerProperty>
            {
                [PropName]   = new PlayerProperty(string.IsNullOrWhiteSpace(displayName) ? "PLAYER" : displayName.Trim()),
                [PropAvatar] = new PlayerProperty(avatarIdx.ToString()),
                [PropSkin]   = new PlayerProperty(string.IsNullOrEmpty(skin) ? "pin" : skin),
                [PropReady]  = new PlayerProperty(ready ? "1" : "0")
            };
        }

        private static string GetProp(IReadOnlyPlayer player, string key, string fallback)
        {
            if (player?.Properties != null && player.Properties.TryGetValue(key, out var prop) && !string.IsNullOrEmpty(prop?.Value))
                return prop.Value;
            return fallback;
        }

        private static RoomOperationResult ClassifySessionException(SessionException ex)
        {
            string msg = ex.Message ?? string.Empty;
            string lower = msg.ToLowerInvariant();

            if (ex.Error == SessionError.SessionNotFound || ex.Error == SessionError.InvalidSessionIdentifier || lower.Contains("not found") || lower.Contains("invalid code"))
                return new RoomOperationResult(false, RoomJoinErrorKind.InvalidCode, "Room code not found or expired.");
            if (lower.Contains("full") || lower.Contains("max player"))
                return new RoomOperationResult(false, RoomJoinErrorKind.RoomFull, "This room is already full.");
            if (ex.Error == SessionError.SessionDeleted || lower.Contains("locked") || lower.Contains("closed"))
                return new RoomOperationResult(false, RoomJoinErrorKind.RoomClosed, "This room is closed or match already started.");
            if (ex.Error == SessionError.NotAuthorized)
                return new RoomOperationResult(false, RoomJoinErrorKind.AuthFailed, "Authentication failed. Please retry.");
            return new RoomOperationResult(false, RoomJoinErrorKind.ConnectionError, $"Connection error ({ex.Error}): {msg}");
        }
    }
}
