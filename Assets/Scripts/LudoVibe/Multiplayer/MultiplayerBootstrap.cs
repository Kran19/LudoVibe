using System;
using System.Text;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;

namespace LudoVibe
{
    /// <summary>
    /// Ensures a single DontDestroyOnLoad NetworkManager + UnityTransport + pre-registered NetworkLudoAuthority
    /// prefab without modifying Main.unity. Supports both Unity Multiplayer Services (Relay) and direct loopback.
    /// </summary>
    public static class MultiplayerBootstrap
    {
        public const string AuthorityPrefabResourcePath = "LudoVibe/NetworkLudoAuthority";

        private static GameObject _networkRoot;
        private static GameObject _cachedAuthorityPrefab;
        private static bool _prefabRegistered;

        public static NetworkManager ActiveNetworkManager => NetworkManager.Singleton;

        public static NetworkManager EnsureNetworkManager(Func<byte[], ulong, bool> approvalValidator = null)
        {
            var nm = NetworkManager.Singleton;
            if (nm == null)
            {
                _networkRoot = new GameObject("LudoVibeNetworkManager");
                UnityEngine.Object.DontDestroyOnLoad(_networkRoot);
                nm = _networkRoot.AddComponent<NetworkManager>();
                var utp = _networkRoot.AddComponent<UnityTransport>();

                nm.NetworkConfig = new NetworkConfig
                {
                    NetworkTransport = utp,
                    EnableSceneManagement = false,
                    ConnectionApproval = true,
                    ProtocolVersion = (ushort)OnlineProtocolVersion.WireProtocolVersion,
                    PlayerPrefab = null,
                    ForceSamePrefabs = true
                };
                _prefabRegistered = false;
            }
            else
            {
                if (nm.GetComponent<UnityTransport>() == null)
                    nm.gameObject.AddComponent<UnityTransport>();
                if (nm.NetworkConfig == null)
                    nm.NetworkConfig = new NetworkConfig();
                nm.NetworkConfig.NetworkTransport = nm.GetComponent<UnityTransport>();
                nm.NetworkConfig.EnableSceneManagement = false;
                nm.NetworkConfig.ConnectionApproval = true;
            }

            RegisterAuthorityPrefabIfNeeded(nm);

            nm.ConnectionApprovalCallback = (req, res) =>
            {
                bool ok = approvalValidator == null || approvalValidator(req.Payload, req.ClientNetworkId);
                res.Approved = ok;
                res.CreatePlayerObject = false;
                if (!ok) res.Reason = "Invalid protocol version or unauthorized room member.";
            };

            return nm;
        }

        public static void SetConnectionPayload(NetworkManager nm, string playerId, string roomCode)
        {
            if (nm == null || nm.NetworkConfig == null) return;
            string token = $"{OnlineProtocolVersion.WireProtocolVersion}|{playerId ?? string.Empty}|{roomCode ?? string.Empty}";
            nm.NetworkConfig.ConnectionData = Encoding.UTF8.GetBytes(token);
        }

        public static bool TryParseConnectionPayload(byte[] payload, out int protocolVersion, out string playerId, out string roomCode)
        {
            protocolVersion = 0;
            playerId = string.Empty;
            roomCode = string.Empty;
            if (payload == null || payload.Length == 0 || payload.Length > 512) return false;
            try
            {
                string raw = Encoding.UTF8.GetString(payload);
                string[] parts = raw.Split('|');
                if (parts.Length < 2) return false;
                if (!int.TryParse(parts[0], out protocolVersion)) return false;
                playerId = parts[1] ?? string.Empty;
                roomCode = parts.Length >= 3 ? (parts[2] ?? string.Empty) : string.Empty;
                return protocolVersion == OnlineProtocolVersion.WireProtocolVersion && !string.IsNullOrEmpty(playerId);
            }
            catch
            {
                return false;
            }
        }

        public static NetworkLudoAuthorityBehaviour SpawnAuthorityOnServer(NetworkManager nm)
        {
            if (nm == null || !nm.IsServer) return null;
            var prefab = LoadAuthorityPrefab();
            if (prefab == null)
            {
                Debug.LogError($"[LudoVibe.Online] Missing NetworkLudoAuthority prefab at Resources/{AuthorityPrefabResourcePath}");
                return null;
            }
            RegisterAuthorityPrefabIfNeeded(nm);

            var existing = UnityEngine.Object.FindAnyObjectByType<NetworkLudoAuthorityBehaviour>();
            if (existing != null && existing.IsSpawned)
                return existing;

            var inst = UnityEngine.Object.Instantiate(prefab);
            var netObj = inst.GetComponent<NetworkObject>();
            netObj.Spawn(destroyWithScene: false);
            return inst.GetComponent<NetworkLudoAuthorityBehaviour>();
        }

        public static GameObject LoadAuthorityPrefab()
        {
            if (_cachedAuthorityPrefab == null)
                _cachedAuthorityPrefab = Resources.Load<GameObject>(AuthorityPrefabResourcePath);
            return _cachedAuthorityPrefab;
        }

        private static void RegisterAuthorityPrefabIfNeeded(NetworkManager nm)
        {
            if (_prefabRegistered || nm == null) return;
            var prefab = LoadAuthorityPrefab();
            if (prefab == null) return;

            bool alreadyInList = false;
            if (nm.NetworkConfig?.Prefabs?.Prefabs != null)
            {
                for (int i = 0; i < nm.NetworkConfig.Prefabs.Prefabs.Count; i++)
                {
                    if (nm.NetworkConfig.Prefabs.Prefabs[i].Prefab == prefab)
                    {
                        alreadyInList = true;
                        break;
                    }
                }
            }
            if (!alreadyInList)
                nm.AddNetworkPrefab(prefab);
            _prefabRegistered = true;
        }

        public static void ShutdownNetwork()
        {
            var nm = NetworkManager.Singleton;
            if (nm != null)
            {
                if (nm.IsListening) nm.Shutdown();
                nm.ConnectionApprovalCallback = null;
            }
            _prefabRegistered = false;
        }

        public static void DestroyForTests()
        {
            ShutdownNetwork();
            if (_networkRoot != null)
            {
                UnityEngine.Object.DestroyImmediate(_networkRoot);
                _networkRoot = null;
            }
            _prefabRegistered = false;
        }
    }
}
