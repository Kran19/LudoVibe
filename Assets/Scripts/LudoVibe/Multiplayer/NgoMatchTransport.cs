using System;
using Unity.Netcode;

namespace LudoVibe
{
    /// <summary>
    /// IMatchTransport adapter backed by Netcode for GameObjects (NetworkLudoAuthorityBehaviour + NetworkManager).
    /// Bridges NetworkMatchManager to the real network layer without changing any board/engine contracts.
    /// </summary>
    public sealed class NgoMatchTransport : IMatchTransport, IDisposable
    {
        private readonly NetworkManager _networkManager;
        private NetworkLudoAuthorityBehaviour _authority;
        private bool _connected;
        private bool _disposed;

        public string LocalPlayerId { get; }
        public bool IsConnected => !_disposed && _connected && _networkManager != null && _networkManager.IsListening && _authority != null && _authority.IsSpawned;

        public event Action<AuthoritativePacket> OnPacketReceived;
        public event Action<bool> OnTransportConnectivityChanged;

        public NgoMatchTransport(NetworkManager networkManager, NetworkLudoAuthorityBehaviour authority, string localPlayerId)
        {
            _networkManager = networkManager ?? throw new ArgumentNullException(nameof(networkManager));
            LocalPlayerId = localPlayerId ?? string.Empty;
            BindAuthority(authority);

            _networkManager.OnClientConnectedCallback += HandleNgoClientConnected;
            _networkManager.OnClientDisconnectCallback += HandleNgoClientDisconnected;
            _connected = _networkManager.IsListening && (_networkManager.IsHost || _networkManager.IsConnectedClient);
        }

        public void BindAuthority(NetworkLudoAuthorityBehaviour authority)
        {
            if (_authority != null)
                _authority.OnClientPacketReceived -= HandleClientPacket;
            _authority = authority;
            if (_authority != null)
                _authority.OnClientPacketReceived += HandleClientPacket;
        }

        public void SendCommand(string senderPlayerId, GameCommand command)
        {
            if (!IsConnected) return;
            command.ForcedDiceValue = null;
            string wire = OnlineProtocolVersion.SerializeCommand(command);
            _authority.SendClientCommandWire(wire);
        }

        public void RequestSnapshot(string senderPlayerId)
        {
            if (!IsConnected) return;
            _authority.RequestSnapshotWire(string.Empty);
        }

        public void SendEmoji(string matchId, PlayerColor color, int emojiIndex)
        {
            if (!IsConnected) return;
            _authority.SendEmojiWire(matchId, color, emojiIndex);
        }

        private void HandleClientPacket(AuthoritativePacket pkt)
        {
            if (_disposed || pkt == null) return;
            OnPacketReceived?.Invoke(pkt);
        }

        private void HandleNgoClientConnected(ulong clientId)
        {
            if (_disposed || _networkManager == null) return;
            if (clientId == _networkManager.LocalClientId)
            {
                _connected = true;
                OnTransportConnectivityChanged?.Invoke(true);
            }
        }

        private void HandleNgoClientDisconnected(ulong clientId)
        {
            if (_disposed || _networkManager == null) return;
            if (clientId == _networkManager.LocalClientId || clientId == NetworkManager.ServerClientId)
            {
                _connected = false;
                OnTransportConnectivityChanged?.Invoke(false);
            }
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            _connected = false;
            if (_authority != null)
            {
                _authority.OnClientPacketReceived -= HandleClientPacket;
                _authority = null;
            }
            if (_networkManager != null)
            {
                _networkManager.OnClientConnectedCallback -= HandleNgoClientConnected;
                _networkManager.OnClientDisconnectCallback -= HandleNgoClientDisconnected;
            }
        }
    }
}
