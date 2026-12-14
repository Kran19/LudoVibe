using System;
using System.Threading.Tasks;
using UnityEngine;

namespace LudoVibe
{
    public enum OnlineMatchState
    {
        Idle = 0,
        Authenticating = 1,
        InRoomLobby = 2,
        Starting = 3,
        Playing = 4,
        Reconnecting = 5,
        Aborted = 6,
        Completed = 7
    }

    /// <summary>
    /// Orchestrates the complete online Ludo lifecycle:
    /// UGS Auth -> Private Relay Room Lobby -> NgoMatchTransport -> NetworkMatchManager -> LudoBoardView.
    /// Guarantees host and guests execute the identical packet pipeline with zero wallet mutation.
    /// </summary>
    public sealed class OnlineMatchCoordinator
    {
        private readonly LudoVibeApp _app;
        private readonly UgsAuthenticationService _auth = new UgsAuthenticationService();
        private readonly MultiplayerSessionService _sessions;
        private readonly NetworkMatchManager _netManager;

        private IMatchTransport _activeTransport;
        private bool _navigatedToBoardForMatch;

        public UgsAuthenticationService Auth => _auth;
        public MultiplayerSessionService Sessions => _sessions;
        public NetworkMatchManager NetManager => _netManager;
        public OnlineMatchState State { get; private set; } = OnlineMatchState.Idle;
        public PlayerColor? LocalSeatColor { get; private set; }
        public string LastStatusMessage { get; private set; } = string.Empty;

        public event Action<OnlineMatchState> OnStateChanged;
        public event Action<OnlineLobbyRosterPayload> OnRosterUpdated;
        public event Action<string> OnOnlineError;

        public OnlineMatchCoordinator(LudoVibeApp app)
        {
            _app = app;
            _sessions = new MultiplayerSessionService(_auth);
            _netManager = new NetworkMatchManager(app != null ? app.Events : new MatchEventDispatcher());

            _sessions.OnRosterUpdated += HandleRosterUpdated;
            _sessions.OnSessionClosed += HandleSessionClosed;
            _sessions.OnSessionConnectionLost += HandleSessionConnectionLost;

            _netManager.OnAuthoritativeApplied += HandleAuthoritativeApplied;
            _netManager.OnMatchAborted += HandleMatchAborted;
            _netManager.Recovery.OnStateChanged += HandleConnectionRecoveryStateChanged;
            _netManager.Recovery.OnReconnectAttempt += HandleReconnectAttempt;
        }

        public async Task<RoomOperationResult> CreatePrivateRoomAsync(int capacity)
        {
            SetState(OnlineMatchState.Authenticating);
            var res = await _sessions.CreatePrivateRoomAsync(
                capacity,
                _app.State.Data.PlayerName,
                _app.State.Data.AvatarIndex,
                _app.State.Data.EquippedToken);

            if (!res.Succeeded)
            {
                SetState(OnlineMatchState.Idle);
                LastStatusMessage = res.Message;
                OnOnlineError?.Invoke(res.Message);
                return res;
            }

            BindNgoTransport(_sessions.Authority, _auth.PlayerId);
            SetState(OnlineMatchState.InRoomLobby);
            return res;
        }

        public async Task<RoomOperationResult> JoinPrivateRoomAsync(string roomCode)
        {
            SetState(OnlineMatchState.Authenticating);
            var res = await _sessions.JoinPrivateRoomAsync(
                roomCode,
                _app.State.Data.PlayerName,
                _app.State.Data.AvatarIndex,
                _app.State.Data.EquippedToken);

            if (!res.Succeeded)
            {
                SetState(OnlineMatchState.Idle);
                LastStatusMessage = res.Message;
                OnOnlineError?.Invoke(res.Message);
                return res;
            }

            BindNgoTransport(_sessions.Authority, _auth.PlayerId);
            SetState(OnlineMatchState.InRoomLobby);
            return res;
        }

        public Task<RoomOperationResult> SetReadyAsync(bool ready) => _sessions.SetReadyAsync(ready);

        public async Task<RoomOperationResult> StartOnlineMatchAsync()
        {
            SetState(OnlineMatchState.Starting);
            var res = await _sessions.StartOnlineMatchAsync();
            if (!res.Succeeded)
            {
                SetState(OnlineMatchState.InRoomLobby);
                LastStatusMessage = res.Message;
                OnOnlineError?.Invoke(res.Message);
            }
            return res;
        }

        public void BindCustomTransportForTests(IMatchTransport transport, PlayerColor localSeatColor, string matchId = null)
        {
            UnbindActiveTransport();
            _navigatedToBoardForMatch = false;
            LocalSeatColor = localSeatColor;
            _activeTransport = transport;
            _netManager.BindTransport(transport);
            if (!string.IsNullOrEmpty(matchId))
                _netManager.SetAssignedSeat(matchId, localSeatColor);
            SetState(OnlineMatchState.Starting);
        }

        public async Task LeaveOnlineAsync()
        {
            UnbindActiveTransport();
            _navigatedToBoardForMatch = false;
            LocalSeatColor = null;
            await _sessions.LeaveRoomAsync();
            SetState(OnlineMatchState.Idle);
        }

        public void Tick(float deltaTime)
        {
            if (State == OnlineMatchState.Playing || State == OnlineMatchState.Reconnecting)
                _netManager.Recovery.Tick(deltaTime);
        }

        public void OnApplicationPause(bool paused)
        {
            if (!paused && State == OnlineMatchState.Reconnecting && _sessions.IsInSession && !_sessions.IsHost)
                _ = AttemptGuestReconnectAsync();
        }

        private void BindNgoTransport(NetworkLudoAuthorityBehaviour authBeh, string localPlayerId)
        {
            UnbindActiveTransport();
            _navigatedToBoardForMatch = false;
            var nm = MultiplayerBootstrap.ActiveNetworkManager;
            if (nm == null || authBeh == null) return;

            var ngoTransport = new NgoMatchTransport(nm, authBeh, localPlayerId);
            _activeTransport = ngoTransport;
            _netManager.BindTransport(ngoTransport);

            authBeh.OnClientEmojiReceived -= HandleClientEmoji;
            authBeh.OnClientEmojiReceived += HandleClientEmoji;
        }

        private void UnbindActiveTransport()
        {
            if (_sessions.Authority != null)
                _sessions.Authority.OnClientEmojiReceived -= HandleClientEmoji;

            _netManager.UnbindTransport();
            if (_activeTransport is IDisposable disp) disp.Dispose();
            _activeTransport = null;
        }

        private void HandleRosterUpdated(OnlineLobbyRosterPayload roster)
        {
            if (roster == null) return;
            string myId = _activeTransport?.LocalPlayerId ?? _auth.PlayerId;
            if (!string.IsNullOrEmpty(myId))
            {
                var mySeat = roster.Seats.Find(s => s.PlayerId == myId);
                if (mySeat != null)
                {
                    LocalSeatColor = mySeat.Color;
                    _netManager.SetAssignedSeat(roster.ActiveMatchId, mySeat.Color);
                }
            }
            OnRosterUpdated?.Invoke(roster);
        }

        private void HandleAuthoritativeApplied(AuthoritativePacket pkt)
        {
            if (pkt == null) return;

            if (pkt.Type == AuthoritativePacketType.SnapshotSync && !_navigatedToBoardForMatch && LocalSeatColor.HasValue)
            {
                _navigatedToBoardForMatch = true;
                SetState(OnlineMatchState.Playing);
                _app?.EnterOnlineLudoMatch(_netManager, LocalSeatColor.Value);
            }
            else if (pkt.Type == AuthoritativePacketType.MatchSettled)
            {
                SetState(OnlineMatchState.Completed);
            }
        }

        private void HandleConnectionRecoveryStateChanged(MatchConnectionState connState)
        {
            if (connState == MatchConnectionState.Reconnecting || connState == MatchConnectionState.SyncingSnapshot)
            {
                if (State == OnlineMatchState.Playing)
                    SetState(OnlineMatchState.Reconnecting);
            }
            else if (connState == MatchConnectionState.InMatch)
            {
                if (State == OnlineMatchState.Reconnecting)
                    SetState(OnlineMatchState.Playing);
            }
            else if (connState == MatchConnectionState.Abandoned)
            {
                HandleMatchAborted("Lost connection to room host.");
            }
        }

        private async void HandleReconnectAttempt()
        {
            if (_sessions.IsInSession && !_sessions.IsHost)
                await AttemptGuestReconnectAsync();
        }

        private async Task AttemptGuestReconnectAsync()
        {
            bool ok = await _sessions.TryReconnectSessionAsync();
            if (ok && _activeTransport != null && _activeTransport.IsConnected)
                _activeTransport.RequestSnapshot(_activeTransport.LocalPlayerId);
        }

        private void HandleSessionClosed(string reason)
        {
            if (State == OnlineMatchState.Playing || State == OnlineMatchState.Reconnecting || State == OnlineMatchState.Starting)
            {
                HandleMatchAborted(reason);
            }
            else if (State != OnlineMatchState.Idle)
            {
                SetState(OnlineMatchState.Idle);
                LastStatusMessage = reason;
                OnOnlineError?.Invoke(reason);
            }
        }

        private void HandleSessionConnectionLost(string reason) => HandleMatchAborted(reason);

        private void HandleMatchAborted(string reason)
        {
            if (State == OnlineMatchState.Aborted || State == OnlineMatchState.Idle) return;
            SetState(OnlineMatchState.Aborted);
            LastStatusMessage = string.IsNullOrEmpty(reason) ? "Match aborted: host disconnected." : reason;
            OnOnlineError?.Invoke(LastStatusMessage);
            _app?.OnOnlineMatchAborted(LastStatusMessage);
        }

        private void HandleClientEmoji(PlayerColor color, int emojiIndex)
        {
            _app?.LudoView?.ShowEmojiBubble(color, emojiIndex, fromRemoteSync: true);
        }

        private void SetState(OnlineMatchState next)
        {
            if (State == next) return;
            State = next;
            OnStateChanged?.Invoke(next);
        }
    }
}
