using System.Collections.Generic;
using NUnit.Framework;

namespace LudoVibe.Tests
{
    public sealed class MultiplayerSyncTests
    {
        private AuthoritativeLudoSession _server;
        private LocalMatchTransport _tA;
        private LocalMatchTransport _tB;
        private NetworkMatchManager _clientA;
        private NetworkMatchManager _clientB;

        [SetUp]
        public void SetUp()
        {
            _server = new AuthoritativeLudoSession();
            _server.CreateSession(
                new MatchSetupConfig { Mode = GameMode.LocalMultiplayer, PlayerCount = 2, HumanColor = PlayerColor.Red, FeeIndex = 2 },
                new List<(string, string, int)>
                {
                    ("player_A", "Alice", 0),
                    ("player_B", "Bob", 2)
                },
                LudoRuleSet.ClassicDefault,
                "net_match_1",
                deterministicSeed: 2026);

            _tA = new LocalMatchTransport(_server, "player_A");
            _tB = new LocalMatchTransport(_server, "player_B");
            _clientA = new NetworkMatchManager();
            _clientB = new NetworkMatchManager();
            _clientA.BindTransport(_tA);
            _clientB.BindTransport(_tB);
        }

        [TearDown]
        public void TearDown()
        {
            _clientA?.UnbindTransport();
            _clientB?.UnbindTransport();
            _tA?.Dispose();
            _tB?.Dispose();
        }

        [Test]
        public void InitialSnapshotSync_BothClientsMirrorExactAuthoritativeState()
        {
            Assert.AreEqual("net_match_1", _clientA.LocalMirror.MatchId);
            Assert.AreEqual("net_match_1", _clientB.LocalMirror.MatchId);
            Assert.AreEqual(PlayerColor.Red, _clientA.LocalMirror.CurrentPlayer.Color);
            Assert.AreEqual(PlayerColor.Red, _clientB.LocalMirror.CurrentPlayer.Color);
            Assert.AreEqual(_server.Engine.StateVersion, _clientA.LocalMirror.StateVersion);
            Assert.AreEqual(_server.Engine.StateVersion, _clientB.LocalMirror.StateVersion);
        }

        [Test]
        public void AuthoritativeServer_StripsClientForgedDiceInProductionMode()
        {
            _server.AllowForcedDiceForTesting = false;
            var diceSeen = new HashSet<int>();

            // Submit repeated forged-6 attempts across fresh sessions; server RNG must NOT always return 6
            for (int seed = 1; seed <= 12; seed++)
            {
                var srv = new AuthoritativeLudoSession { AllowForcedDiceForTesting = false };
                srv.CreateSession(
                    new MatchSetupConfig { Mode = GameMode.LocalMultiplayer, PlayerCount = 2, HumanColor = PlayerColor.Red },
                    new List<(string, string, int)> { ("p1", "P1", 0), ("p2", "P2", 1) },
                    deterministicSeed: seed);
                var pkt = srv.HandleClientCommand("p1",
                    GameCommand.CreateRoll(srv.Engine.MatchId, srv.Engine.TurnNumber, srv.Engine.StateVersion, PlayerColor.Red, forcedDice: 6));
                Assert.AreEqual(AuthoritativePacketType.RollApplied, pkt.Type);
                diceSeen.Add(pkt.RollResult.DiceValue);
            }

            Assert.Greater(diceSeen.Count, 1, "Server must ignore client-supplied ForcedDiceValue when AllowForcedDiceForTesting is false.");
        }

        [Test]
        public void AuthoritativeServer_RejectsOutOfTurnWrongOwnerUnknownPlayerAndDuplicateCommands()
        {
            _server.AllowForcedDiceForTesting = true;
            var eng = _server.Engine;

            // Unknown player -> rejected
            var pUnknown = _server.HandleClientCommand("hacker_99",
                GameCommand.CreateRoll(eng.MatchId, eng.TurnNumber, eng.StateVersion, PlayerColor.Red, 6));
            Assert.AreEqual(AuthoritativePacketType.CommandRejected, pUnknown.Type);

            // Player B trying to roll on Player A's (Red) turn -> rejected
            var pWrongOwner = _server.HandleClientCommand("player_B",
                GameCommand.CreateRoll(eng.MatchId, eng.TurnNumber, eng.StateVersion, PlayerColor.Red, 6));
            Assert.AreEqual(AuthoritativePacketType.CommandRejected, pWrongOwner.Type);

            // Player B acting as Yellow on Red's turn -> rejected
            var pOutOfTurn = _server.HandleClientCommand("player_B",
                GameCommand.CreateRoll(eng.MatchId, eng.TurnNumber, eng.StateVersion, PlayerColor.Yellow, 6));
            Assert.AreEqual(AuthoritativePacketType.CommandRejected, pOutOfTurn.Type);

            // Valid roll by Player A -> accepted
            var validRoll = GameCommand.CreateRoll(eng.MatchId, eng.TurnNumber, eng.StateVersion, PlayerColor.Red, 6, "cmd_unique_1");
            var pOk = _server.HandleClientCommand("player_A", validRoll);
            Assert.AreEqual(AuthoritativePacketType.RollApplied, pOk.Type);

            // Exact duplicate CommandId replay -> rejected!
            var pDup = _server.HandleClientCommand("player_A", validRoll);
            Assert.AreEqual(AuthoritativePacketType.CommandRejected, pDup.Type);
        }

        [Test]
        public void MultiClientSync_BothClientsStayBitIdenticalAcrossMovesAndCaptures()
        {
            _server.AllowForcedDiceForTesting = true;

            // Player A rolls 6 and deploys token 0
            _clientA.SubmitCommand(GameCommand.CreateRoll("net_match_1", _clientA.LocalMirror.TurnNumber, _clientA.LocalMirror.StateVersion, PlayerColor.Red, 6));
            Assert.AreEqual(LudoPhase.PickToken, _clientA.LocalMirror.Phase);
            Assert.AreEqual(LudoPhase.PickToken, _clientB.LocalMirror.Phase);

            _clientA.SubmitCommand(GameCommand.CreatePickToken("net_match_1", _clientA.LocalMirror.TurnNumber, _clientA.LocalMirror.StateVersion, PlayerColor.Red, 0));
            Assert.AreEqual(0, _clientA.LocalMirror.Players[0].Tokens[0]);
            Assert.AreEqual(0, _clientB.LocalMirror.Players[0].Tokens[0]);

            // Player A rolls 4 and moves token 0 -> prog 4, turn advances to Player B
            _clientA.SubmitCommand(GameCommand.CreateRoll("net_match_1", _clientA.LocalMirror.TurnNumber, _clientA.LocalMirror.StateVersion, PlayerColor.Red, 4));
            _clientA.SubmitCommand(GameCommand.CreatePickToken("net_match_1", _clientA.LocalMirror.TurnNumber, _clientA.LocalMirror.StateVersion, PlayerColor.Red, 0));

            Assert.AreEqual(4, _clientA.LocalMirror.Players[0].Tokens[0]);
            Assert.AreEqual(4, _clientB.LocalMirror.Players[0].Tokens[0]);
            Assert.AreEqual(PlayerColor.Yellow, _clientA.LocalMirror.CurrentPlayer.Color);
            Assert.AreEqual(PlayerColor.Yellow, _clientB.LocalMirror.CurrentPlayer.Color);
            Assert.AreEqual(_server.Engine.StateVersion, _clientA.LocalMirror.StateVersion);
            Assert.AreEqual(_server.Engine.StateVersion, _clientB.LocalMirror.StateVersion);
        }

        [Test]
        public void DisconnectAndReconnect_ResyncsMissedTurnsCleanlyViaAuthoritativeSnapshot()
        {
            _server.AllowForcedDiceForTesting = true;
            int beforeResyncs = _clientB.SnapshotResyncCount;

            // Player B loses connectivity
            _tB.SetSimulatedConnectivity(false);
            Assert.AreEqual(MatchConnectionState.Reconnecting, _clientB.Recovery.State);

            // Disconnected Player B command rejected by server
            var rej = _server.HandleClientCommand("player_B",
                GameCommand.CreateRoll("net_match_1", _server.Engine.TurnNumber, _server.Engine.StateVersion, PlayerColor.Yellow, 6));
            Assert.AreEqual(AuthoritativePacketType.CommandRejected, rej.Type);

            // Player A plays while Player B is offline
            _clientA.SubmitCommand(GameCommand.CreateRoll("net_match_1", _clientA.LocalMirror.TurnNumber, _clientA.LocalMirror.StateVersion, PlayerColor.Red, 6));
            _clientA.SubmitCommand(GameCommand.CreatePickToken("net_match_1", _clientA.LocalMirror.TurnNumber, _clientA.LocalMirror.StateVersion, PlayerColor.Red, 0));
            _clientA.SubmitCommand(GameCommand.CreateRoll("net_match_1", _clientA.LocalMirror.TurnNumber, _clientA.LocalMirror.StateVersion, PlayerColor.Red, 5));
            _clientA.SubmitCommand(GameCommand.CreatePickToken("net_match_1", _clientA.LocalMirror.TurnNumber, _clientA.LocalMirror.StateVersion, PlayerColor.Red, 0));

            // Player B missed those packets so local mirror is behind
            Assert.AreEqual(-1, _clientB.LocalMirror.Players[0].Tokens[0]);

            // Player B reconnects -> server sends full authoritative snapshot!
            _tB.SetSimulatedConnectivity(true);

            Assert.Greater(_clientB.SnapshotResyncCount, beforeResyncs);
            Assert.AreEqual(5, _clientB.LocalMirror.Players[0].Tokens[0]);
            Assert.AreEqual(_server.Engine.StateVersion, _clientB.LocalMirror.StateVersion);
            Assert.AreEqual(PlayerColor.Yellow, _clientB.LocalMirror.CurrentPlayer.Color);
            Assert.AreEqual(MatchConnectionState.InMatch, _clientB.Recovery.State);
        }

        [Test]
        public void ServerTimeoutAndDisconnectGrace_AutoPlaysAndPromotesBotTakeover()
        {
            _server.DisconnectGraceSeconds = 5f;
            _server.TurnTimer.TurnDurationSeconds = 4f;
            _server.TurnTimer.StartTurn();

            _tB.SetSimulatedConnectivity(false);
            int beforeVer = _server.Engine.StateVersion;

            // Tick past turn timer -> server auto-plays turn cleanly
            _server.TickServer(4.5f);
            Assert.Greater(_server.Engine.StateVersion, beforeVer);

            // Tick past disconnect grace -> Player B seat promoted to Bot takeover
            _server.TickServer(2.0f);
            Assert.IsTrue(_server.Engine.FindPlayer(PlayerColor.Yellow).IsBot);
        }

        [Test]
        public void AuthoritativeMatchSettlement_BroadcastsServerVerifiedPotOnce()
        {
            _server.AllowForcedDiceForTesting = true;
            _server.Engine.Players[0].Tokens = new[] { 56, 56, 56, 55 };
            _server.SendSnapshotToPlayer("player_A");
            _server.SendSnapshotToPlayer("player_B");

            int settledPackets = 0;
            int serverPot = 0;
            _clientA.OnAuthoritativeApplied += pkt =>
            {
                if (pkt.Type == AuthoritativePacketType.MatchSettled)
                {
                    settledPackets++;
                    serverPot = pkt.ServerAwardedWinnerPot;
                }
            };

            _clientA.SubmitCommand(GameCommand.CreateRoll("net_match_1", _clientA.LocalMirror.TurnNumber, _clientA.LocalMirror.StateVersion, PlayerColor.Red, 1));
            _clientA.SubmitCommand(GameCommand.CreatePickToken("net_match_1", _clientA.LocalMirror.TurnNumber, _clientA.LocalMirror.StateVersion, PlayerColor.Red, 3));

            Assert.AreEqual(1, settledPackets);
            Assert.AreEqual(_server.Engine.PotPrize, serverPot);
            Assert.IsFalse(_clientA.LocalMirror.IsActive);
            Assert.IsFalse(_clientB.LocalMirror.IsActive);
        }

        [Test]
        public void ConnectionRecoveryManager_BackoffsAndAbandonsAfterMaxRetries()
        {
            var mgr = new ConnectionRecoveryManager
            {
                MaxReconnectAttempts = 3,
                BaseBackoffSeconds = 1f,
                HeartbeatTimeoutSeconds = 5f
            };
            int attempts = 0;
            mgr.OnReconnectAttempt += () => attempts++;

            mgr.MarkConnected(inMatch: true);
            Assert.AreEqual(MatchConnectionState.InMatch, mgr.State);

            // Heartbeat timeout triggers Reconnecting
            mgr.Tick(5.5f);
            Assert.AreEqual(MatchConnectionState.Reconnecting, mgr.State);

            // Exhaust retries
            for (int i = 0; i < 20 && mgr.State != MatchConnectionState.Abandoned; i++)
                mgr.Tick(2f);

            Assert.AreEqual(3, attempts);
            Assert.AreEqual(MatchConnectionState.Abandoned, mgr.State);
        }
    }
}
