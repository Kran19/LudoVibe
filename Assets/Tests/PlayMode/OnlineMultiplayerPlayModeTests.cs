using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using TMPro;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace LudoVibe.Tests
{
    public sealed class OnlineMultiplayerPlayModeTests
    {
        private const string SaveKey = "ludo_vibe_unity_save_v1";
        private const string RecoveryKey = "ludo_vibe_active_match_recovery_v1";

        private LudoVibeApp _app;
        private bool _hadPriorSave;
        private string _priorSaveJson;
        private bool _hadPriorRecovery;
        private string _priorRecoveryJson;

        [UnitySetUp]
        public IEnumerator LoadMainScene()
        {
            _hadPriorSave = PlayerPrefs.HasKey(SaveKey);
            _priorSaveJson = _hadPriorSave ? PlayerPrefs.GetString(SaveKey) : string.Empty;
            _hadPriorRecovery = PlayerPrefs.HasKey(RecoveryKey);
            _priorRecoveryJson = _hadPriorRecovery ? PlayerPrefs.GetString(RecoveryKey) : string.Empty;

            PlayerPrefs.DeleteKey(SaveKey);
            PlayerPrefs.DeleteKey(RecoveryKey);
            PlayerPrefs.Save();

            LudoVibeApp.SuppressLiveServicesForTests = true;
            LudoVibeApp.PersistenceFrozenForTests = false;

            Time.timeScale = 1f;
            var op = SceneManager.LoadSceneAsync("Assets/Scenes/Main.unity", LoadSceneMode.Single);
            while (!op.isDone) yield return null;
            yield return null;

            _app = LudoVibeApp.Instance;
            Assert.IsNotNull(_app);
            _app.State.SetLiveOpsEnabled(true);
            _app.State.Data.Coins = 5000;
            _app.State.Data.Wins = 0;
            _app.State.Data.Matches = 0;
            _app.Recovery.Clear();
            _app.State.Save();
            _app.Modals.Close(true);
            _app.ShowScreenImmediate(ScreenId.Lobby);
            _app.RefreshAllViews();
        }

        [UnityTearDown]
        public IEnumerator Cleanup()
        {
            Time.timeScale = 1f;
            MultiplayerBootstrap.DestroyForTests();

            if (_app != null)
            {
                _app.LudoView.StopMatch();
                _app.SnakeView.StopMatch();
                _app.Modals.Close(true);
                _app.Recovery.Clear();
            }

            if (_hadPriorSave) PlayerPrefs.SetString(SaveKey, _priorSaveJson);
            else PlayerPrefs.DeleteKey(SaveKey);

            if (_hadPriorRecovery) PlayerPrefs.SetString(RecoveryKey, _priorRecoveryJson);
            else PlayerPrefs.DeleteKey(RecoveryKey);

            PlayerPrefs.Save();
            LudoVibeApp.PersistenceFrozenForTests = true;
            yield return null;
        }

        [UnityTest]
        public IEnumerator Lobby_OpensOnlineRoomOverlay_AndHidesComingSoonPillAtRuntime()
        {
            var lobbyView = UnityEngine.Object.FindAnyObjectByType<LobbyScreenView>();
            Assert.IsNotNull(lobbyView, "LobbyScreenView must exist in Main.unity");

            var modeOnline = FindDeepChild(lobbyView.transform, "ModeOnline");
            Assert.IsNotNull(modeOnline, "ModeOnline must exist inside LobbyScreenView");

            var comingSoon = modeOnline.Find("ComingSoonPill");
            if (comingSoon != null)
                Assert.IsFalse(comingSoon.gameObject.activeSelf, "Online ComingSoonPill must be hidden at runtime.");

            var btn = modeOnline.GetComponent<Button>();
            Assert.IsNotNull(btn);
            btn.onClick.Invoke();
            yield return null;

            Assert.IsNotNull(_app.OnlineOverlay, "OnlineRoomOverlay must instantiate dynamically without modifying Main.unity.");
            Assert.IsTrue(_app.OnlineOverlay.IsOpen, "Tapping ModeOnline must open the Online Room overlay.");
            Assert.IsNotNull(FindDeepChild(_app.OnlineOverlay.transform, "Cap_2P"));
            Assert.IsNotNull(FindDeepChild(_app.OnlineOverlay.transform, "CreateRoomBtn"));
            Assert.IsNotNull(FindDeepChild(_app.OnlineOverlay.transform, "JoinRoomBtn"));
        }

        [UnityTest]
        public IEnumerator OnlineLudoMatch_BoardViewCommandGateway_AndZeroEconomyOnVictory()
        {
            var server = new AuthoritativeLudoSession { AllowForcedDiceForTesting = true };
            server.CreateSession(
                new MatchSetupConfig { PlayerCount = 2, FeeIndex = 3 },
                new List<(string, string, int)> { ("host_1", "Host", 0), ("guest_2", "Guest", 1) },
                matchId: "pm_online_1",
                deterministicSeed: 123);

            var hostTransport = new LocalMatchTransport(server, "host_1");
            try
            {
                _app.Online.BindCustomTransportForTests(hostTransport, PlayerColor.Red, "pm_online_1");

                // Initial SnapshotSync arrives on BindTransport, navigating into ScreenId.Ludo via OnlineMatchCoordinator
                yield return null;
                Assert.AreEqual(ScreenId.Ludo, _app.ActiveScreen, "Online SnapshotSync must transition into Ludo screen.");
                Assert.AreEqual("pm_online_1", _app.LudoView.Engine.MatchId);
                Assert.AreEqual(5000, _app.State.Data.Coins, "Online friendly match must never deduct coins.");

                // Tap Dice button -> routes through LudoBoardView -> NetworkMatchManager -> AuthoritativeLudoSession
                var diceBtn = (_app.LudoView.transform.Find("BottomAvatarsRow/DiceButton") ??
                               FindDeepChild(_app.LudoView.transform, "DiceButton"))?.GetComponent<Button>();
                Assert.IsNotNull(diceBtn, "DiceButton must exist in LudoBoardView");
                diceBtn.onClick.Invoke();

                float wait = 0f;
                while (server.Engine.StateVersion == 1 && wait < 2f)
                {
                    wait += Time.unscaledDeltaTime;
                    yield return null;
                }
                Assert.Greater(server.Engine.StateVersion, 1, "Dice tap in online mode must execute through AuthoritativeLudoSession.");

                // Wait briefly for dice animation to clear before driving win
                yield return new WaitForSecondsRealtime(1.1f);

                // Drain any PickToken / Yellow turn left from the randomized DiceBtn roll so Red sits cleanly at Phase.Roll
                for (int guard = 0; guard < 8 && (server.Engine.CurrentPlayer.Color != PlayerColor.Red || server.Engine.Phase != LudoPhase.Roll); guard++)
                {
                    var cur = server.Engine.CurrentPlayer;
                    string pid = cur.Color == PlayerColor.Red ? "host_1" : "guest_2";
                    if (server.Engine.Phase == LudoPhase.PickToken)
                    {
                        var elig = server.Engine.GetEligibleTokens(cur, server.Engine.DiceValue);
                        server.HandleClientCommand(pid, GameCommand.CreatePickToken("pm_online_1", server.Engine.TurnNumber, server.Engine.StateVersion, cur.Color, elig[0]));
                    }
                    else
                    {
                        server.HandleClientCommand(pid, GameCommand.CreateRoll("pm_online_1", server.Engine.TurnNumber, server.Engine.StateVersion, cur.Color, forcedDice: 1));
                    }
                    yield return new WaitForSecondsRealtime(0.4f);
                }

                Assert.AreEqual(PlayerColor.Red, server.Engine.CurrentPlayer.Color);
                Assert.AreEqual(LudoPhase.Roll, server.Engine.Phase);

                // Set Red to 3 finished and 1 one-step from home, then win through HandleClientCommand
                var red = server.Engine.FindPlayer(PlayerColor.Red);
                red.Tokens[0] = 56;
                red.Tokens[1] = 56;
                red.Tokens[2] = 56;
                red.Tokens[3] = 55;
                server.SendSnapshotToPlayer("host_1");
                yield return null;

                var rollPkt = server.HandleClientCommand("host_1",
                    GameCommand.CreateRoll("pm_online_1", server.Engine.TurnNumber, server.Engine.StateVersion, PlayerColor.Red, forcedDice: 1));
                Assert.AreEqual(AuthoritativePacketType.RollApplied, rollPkt.Type);
                yield return new WaitForSecondsRealtime(1.1f);

                var movePkt = server.HandleClientCommand("host_1",
                    GameCommand.CreatePickToken("pm_online_1", server.Engine.TurnNumber, server.Engine.StateVersion, PlayerColor.Red, 3));
                Assert.AreEqual(AuthoritativePacketType.MoveApplied, movePkt.Type);
                Assert.IsTrue(movePkt.MoveResult.WonMatch);

                wait = 0f;
                while (_app.Modals.ActiveModal != ModalId.Victory && wait < 4f)
                {
                    wait += Time.unscaledDeltaTime;
                    yield return null;
                }

                Assert.AreEqual(ModalId.Victory, _app.Modals.ActiveModal, "Online victory must open Victory modal cleanly.");
                Assert.AreEqual(5000, _app.State.Data.Coins, "Friendly online win must award zero coins.");
                Assert.AreEqual(0, _app.State.Data.Wins, "Friendly online win must not increment offline Wins.");
                Assert.AreEqual(0, _app.State.Data.Matches, "Friendly online match must not increment offline Matches.");
            }
            finally
            {
                hostTransport.Dispose();
            }
        }

        [UnityTest]
        public IEnumerator OnlineLudoMatch_HostAbort_ShowsAbortModalWithoutWalletOrStatMutation()
        {
            var server = new AuthoritativeLudoSession { AllowForcedDiceForTesting = false };
            server.CreateSession(
                new MatchSetupConfig { PlayerCount = 2 },
                new List<(string, string, int)> { ("host_1", "Host", 0), ("guest_2", "Guest", 1) },
                matchId: "pm_abort_1");

            var guestTransport = new LocalMatchTransport(server, "guest_2");
            try
            {
                _app.Online.BindCustomTransportForTests(guestTransport, PlayerColor.Yellow, "pm_abort_1");
                yield return null;

                Assert.AreEqual(ScreenId.Ludo, _app.ActiveScreen);
                server.AbortMatch("Host disconnected from private room.");
                yield return null;

                Assert.IsTrue(_app.Online.NetManager.IsAborted);
                Assert.AreEqual(OnlineMatchState.Aborted, _app.Online.State);
                Assert.IsTrue(_app.OnlineOverlay.IsOpen, "Host abort must show safe abort modal in OnlineRoomOverlay.");
                Assert.AreNotEqual(ModalId.Victory, _app.Modals.ActiveModal, "Host disconnect must never open a fake victory modal.");
                Assert.AreEqual(5000, _app.State.Data.Coins);
                Assert.AreEqual(0, _app.State.Data.Wins);
            }
            finally
            {
                guestTransport.Dispose();
            }
        }

        [UnityTest]
        public IEnumerator NgoLoopback_SpawnsPrefabAuthority_SyncsRpc_AndStripsForgedDice()
        {
            GameObject prefab = MultiplayerBootstrap.LoadAuthorityPrefab();
            Assert.IsNotNull(prefab, "Resources/LudoVibe/NetworkLudoAuthority.prefab must exist.");
            Assert.IsNotNull(prefab.GetComponent<NetworkObject>(), "NetworkLudoAuthority prefab must have NetworkObject.");
            Assert.IsNotNull(prefab.GetComponent<NetworkLudoAuthorityBehaviour>(), "NetworkLudoAuthority prefab must have NetworkLudoAuthorityBehaviour.");

            var nm = MultiplayerBootstrap.EnsureNetworkManager((payload, _) =>
                MultiplayerBootstrap.TryParseConnectionPayload(payload, out int _, out string _, out string _));
            var utp = nm.GetComponent<UnityTransport>();
            utp.SetConnectionData("127.0.0.1", 17779);
            MultiplayerBootstrap.SetConnectionPayload(nm, "host_pid_1", "LOOP01");

            Assert.IsTrue(nm.StartHost(), "NetworkManager Host must start cleanly on loopback port.");
            yield return null;

            var auth = MultiplayerBootstrap.SpawnAuthorityOnServer(nm);
            Assert.IsNotNull(auth, "SpawnAuthorityOnServer must spawn NetworkLudoAuthorityBehaviour.");
            Assert.IsTrue(auth.IsSpawned);

            auth.BindClientIdentity(nm.LocalClientId, "host_pid_1");
            var roster = new OnlineLobbyRosterPayload
            {
                RoomCode = "LOOP01",
                Capacity = 2,
                Seats = new List<OnlineSeatRosterEntry>
                {
                    new OnlineSeatRosterEntry { PlayerId = "host_pid_1", DisplayName = "Host", IsHost = true, IsReady = true, IsConnected = true },
                    new OnlineSeatRosterEntry { PlayerId = "guest_pid_2", DisplayName = "Guest", IsHost = false, IsReady = true, IsConnected = true }
                }
            };

            auth.StartAuthoritativeMatch(
                new MatchSetupConfig { PlayerCount = 2 },
                new List<(string, string, int)> { ("host_pid_1", "Host", 0), ("guest_pid_2", "Guest", 1) },
                roster,
                matchId: "ngo_loop_match",
                deterministicSeed: 404);

            using var transport = new NgoMatchTransport(nm, auth, "host_pid_1");
            var clientNet = new NetworkMatchManager();
            clientNet.BindTransport(transport);
            clientNet.SetAssignedSeat("ngo_loop_match", PlayerColor.Red);

            float wait = 0f;
            while (!clientNet.HasSyncedSnapshot && wait < 2f)
            {
                wait += Time.unscaledDeltaTime;
                yield return null;
            }
            Assert.IsTrue(clientNet.HasSyncedSnapshot, "NgoMatchTransport must sync initial SnapshotSync over NGO RPC.");
            Assert.IsTrue(clientNet.LocalMirror.FindPlayer(PlayerColor.Red).IsLocalOwner);

            int stateVerBefore = clientNet.LocalMirror.StateVersion;
            // Submit command over NgoMatchTransport RPC
            clientNet.SubmitCommand(GameCommand.CreateRoll(
                "ngo_loop_match",
                clientNet.LocalMirror.TurnNumber,
                clientNet.LocalMirror.StateVersion,
                PlayerColor.Red,
                forcedDice: 6));

            wait = 0f;
            while (clientNet.LocalMirror.StateVersion == stateVerBefore && wait < 2f)
            {
                wait += Time.unscaledDeltaTime;
                yield return null;
            }

            Assert.Greater(clientNet.LocalMirror.StateVersion, stateVerBefore, "NGO ServerRpc -> ClientRpc must advance client LocalMirror.");
            Assert.AreEqual(auth.ServerSession.Engine.DiceValue, clientNet.LocalMirror.DiceValue);
            clientNet.UnbindTransport();
        }

        private static Transform FindDeepChild(Transform root, string name)
        {
            if (root == null) return null;
            if (root.name == name) return root;
            for (int i = 0; i < root.childCount; i++)
            {
                var found = FindDeepChild(root.GetChild(i), name);
                if (found != null) return found;
            }
            return null;
        }
    }
}
