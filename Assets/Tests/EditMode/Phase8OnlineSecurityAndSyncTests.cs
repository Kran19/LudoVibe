using System.Collections.Generic;
using System.Threading.Tasks;
using NUnit.Framework;
using UnityEngine;

namespace LudoVibe.Tests
{
    public sealed class Phase8OnlineSecurityAndSyncTests
    {
        [Test]
        public void AuthoritativeSession_HumanOnlySeats_RejectsInvalidCounts_EnforcesPracticeAndLock()
        {
            var session = new AuthoritativeLudoSession();

            Assert.Throws<System.InvalidOperationException>(() =>
                session.CreateSession(
                    new MatchSetupConfig { FeeIndex = 3 },
                    new List<(string, string, int)> { ("p1", "Solo", 0) }));

            Assert.Throws<System.InvalidOperationException>(() =>
                session.CreateSession(
                    new MatchSetupConfig { FeeIndex = 3 },
                    new List<(string, string, int)>
                    {
                        ("p1", "A", 0), ("p2", "B", 1), ("p3", "C", 2), ("p4", "D", 3), ("p5", "E", 0)
                    }));

            session.CreateSession(
                new MatchSetupConfig { PlayerCount = 4, FeeIndex = 3, IsPractice = false },
                new List<(string, string, int)>
                {
                    ("p1", "Host", 0),
                    ("p2", "GuestA", 1),
                    ("p3", "GuestB", 2)
                },
                allowAiFill: false);

            Assert.IsTrue(session.IsSeatsLocked);
            Assert.IsTrue(session.Engine.LastConfig.IsPractice, "Friendly online matches must force IsPractice = true.");
            Assert.AreEqual(0, session.Engine.PotPrize, "Friendly online matches must have zero PotPrize.");
            Assert.AreEqual(3, session.Engine.Players.Count, "Human-only rooms must not fill empty 4th seat with AI.");

            var colors = new HashSet<PlayerColor>();
            foreach (var p in session.Engine.Players)
            {
                Assert.IsTrue(p.IsHuman);
                Assert.IsFalse(p.IsBot);
                Assert.IsFalse(p.IsLocalOwner, "Server session must leave IsLocalOwner false for per-client reconstruction.");
                Assert.IsTrue(colors.Add(p.Color), "Each participant must have a unique PlayerColor.");
            }
        }

        [Test]
        public void OnlineProtocolVersion_RejectsBadVersions_OversizedPayloads_BadSnapshots_AndStripsForcedDice()
        {
            var cmd = GameCommand.CreateRoll("m1", 1, 1, PlayerColor.Red, forcedDice: 6);
            string wire = OnlineProtocolVersion.SerializeCommand(cmd);
            Assert.IsTrue(OnlineProtocolVersion.ValidateAndDeserialize(wire, out var parsedMsg, out string err), err);

            var extracted = OnlineProtocolVersion.ExtractCommand(parsedMsg);
            Assert.IsNull(extracted.ForcedDiceValue, "Wire deserialization must strip client-supplied ForcedDiceValue.");

            // Bad protocol & schema version
            var badProto = new OnlineWireMessage { ProtocolVersion = 99, SchemaVersion = 1, Kind = OnlineWireKind.Ping };
            Assert.IsFalse(OnlineProtocolVersion.ValidateAndDeserialize(JsonUtility.ToJson(badProto), out _, out _));

            var badSchema = new OnlineWireMessage { ProtocolVersion = 1, SchemaVersion = 7, Kind = OnlineWireKind.Ping };
            Assert.IsFalse(OnlineProtocolVersion.ValidateAndDeserialize(JsonUtility.ToJson(badSchema), out _, out _));

            // Oversized payload > MaxWireMessageBytes
            string huge = new string('A', OnlineProtocolVersion.MaxWireMessageBytes + 128);
            Assert.IsFalse(OnlineProtocolVersion.ValidateAndDeserialize(huge, out _, out _));

            // Invalid active snapshot (inactive / ended / out-of-range dice / token)
            var eng = new LudoEngine();
            eng.StartMatch(new MatchSetupConfig { Mode = GameMode.LocalMultiplayer, PlayerCount = 2, IsPractice = true }, "P1", 0, matchId: "m_snap");
            var snap = eng.ExportSnapshot();

            snap.IsActive = false;
            Assert.IsFalse(OnlineProtocolVersion.ValidateSnapshotObject(snap, "m_snap", allowEnded: false, out _));
            Assert.IsTrue(OnlineProtocolVersion.ValidateSnapshotObject(snap, "m_snap", allowEnded: true, out _));

            snap.IsActive = true;
            snap.DiceValue = 9;
            Assert.IsFalse(OnlineProtocolVersion.ValidateSnapshotObject(snap, "m_snap", allowEnded: false, out _));

            snap.DiceValue = 3;
            Assert.IsFalse(OnlineProtocolVersion.ValidateSnapshotObject(snap, "different_match", allowEnded: false, out _));

            snap.Players[0].Tokens[2] = 99;
            Assert.IsFalse(OnlineProtocolVersion.ValidateSnapshotObject(snap, "m_snap", allowEnded: false, out _));
        }

        [Test]
        public void NetworkMatchManager_ReconstructsLocalOwnership_EnforcesInputGate_AndIgnoresLateMatchPackets()
        {
            var server = new AuthoritativeLudoSession { AllowForcedDiceForTesting = true };
            server.CreateSession(
                new MatchSetupConfig { PlayerCount = 2 },
                new List<(string, string, int)> { ("p1", "Host", 0), ("p2", "Guest", 1) },
                matchId: "match_curr");

            var tGuest = new LocalMatchTransport(server, "p2");
            try
            {
                var guestNet = new NetworkMatchManager();
                guestNet.BindTransport(tGuest);
                guestNet.SetAssignedSeat("match_curr", PlayerColor.Yellow);

                Assert.IsTrue(guestNet.HasSyncedSnapshot);
                Assert.AreEqual("match_curr", guestNet.ActiveMatchId);
                Assert.IsFalse(guestNet.LocalMirror.FindPlayer(PlayerColor.Red).IsLocalOwner);
                Assert.IsTrue(guestNet.LocalMirror.FindPlayer(PlayerColor.Yellow).IsLocalOwner);

                int stateVerBefore = guestNet.LocalMirror.StateVersion;
                // Disconnecting must clear HasSyncedSnapshot input gate
                tGuest.SetSimulatedConnectivity(false);
                Assert.IsFalse(guestNet.HasSyncedSnapshot, "Disconnecting must clear HasSyncedSnapshot input gate.");
                tGuest.SetSimulatedConnectivity(true);
                Assert.IsTrue(guestNet.HasSyncedSnapshot);

                // Separate session with different MatchId must not touch guestNet
                var oldServer = new AuthoritativeLudoSession { AllowForcedDiceForTesting = true };
                oldServer.CreateSession(
                    new MatchSetupConfig { PlayerCount = 2 },
                    new List<(string, string, int)> { ("p1", "Host", 0), ("p2", "Guest", 1) },
                    matchId: "match_old");
                var oldRoll = oldServer.HandleClientCommand("p1", GameCommand.CreateRoll("match_old", 1, 1, PlayerColor.Red, 6));
                Assert.AreEqual(AuthoritativePacketType.RollApplied, oldRoll.Type);
                Assert.AreEqual(stateVerBefore, guestNet.LocalMirror.StateVersion);
            }
            finally
            {
                tGuest.Dispose();
            }
        }

        [Test]
        public void AuthoritativeSession_DisconnectGraceExpiry_TakeoverReclaim_AndHostAbort()
        {
            var server = new AuthoritativeLudoSession { AllowForcedDiceForTesting = true, DisconnectGraceSeconds = 30f };
            server.CreateSession(
                new MatchSetupConfig { PlayerCount = 2 },
                new List<(string, string, int)> { ("p1", "Host", 0), ("p2", "Guest", 1) },
                matchId: "match_disc",
                deterministicSeed: 77);

            var tHost = new LocalMatchTransport(server, "p1");
            var tGuest = new LocalMatchTransport(server, "p2");
            try
            {
                var hostNet = new NetworkMatchManager();
                var guestNet = new NetworkMatchManager();
                hostNet.BindTransport(tHost);
                hostNet.SetAssignedSeat("match_disc", PlayerColor.Red);
                guestNet.BindTransport(tGuest);
                guestNet.SetAssignedSeat("match_disc", PlayerColor.Yellow);

                bool sawTakeover = false;
                bool takeoverFlag = false;
                hostNet.OnSeatControlChanged += (col, isBot) =>
                {
                    if (col == PlayerColor.Red) { sawTakeover = true; takeoverFlag = isBot; }
                };

                // Simulate host disconnecting for 30s
                server.HandlePlayerDisconnect("p1");
                server.TickServer(15f);
                Assert.IsFalse(sawTakeover, "Bot takeover must not happen before 30s grace period.");
                server.TickServer(16f);

                Assert.IsTrue(sawTakeover);
                Assert.IsTrue(takeoverFlag, "After 30s grace, SeatControlChanged must broadcast ReplacedByBot=true.");
                Assert.IsTrue(hostNet.LocalMirror.FindPlayer(PlayerColor.Red).IsBot);
                Assert.Greater(server.Engine.StateVersion, 1, "Authoritative bot action must advance match immediately after takeover.");

                // While bot owns seat, p1 command is rejected
                var rejected = server.HandleClientCommand("p1",
                    GameCommand.CreateRoll("match_disc", server.Engine.TurnNumber, server.Engine.StateVersion, PlayerColor.Red, 4));
                Assert.AreEqual(AuthoritativePacketType.CommandRejected, rejected.Type);

                // Reclaim seat on reconnect
                bool sawReclaim = false;
                hostNet.OnSeatControlChanged += (col, isBot) =>
                {
                    if (col == PlayerColor.Red && !isBot) sawReclaim = true;
                };
                server.HandlePlayerReconnect("p1");
                Assert.IsTrue(sawReclaim, "Reconnect must broadcast SeatControlChanged(ReplacedByBot=false).");
                Assert.IsFalse(hostNet.LocalMirror.FindPlayer(PlayerColor.Red).IsBot);

                // Host disconnect abort test
                bool guestAborted = false;
                guestNet.OnMatchAborted += _ => guestAborted = true;
                server.AbortMatch("Host closed private room.");
                Assert.IsTrue(server.IsAborted);
                Assert.IsFalse(server.Engine.IsActive);
                Assert.IsTrue(guestAborted);
                Assert.IsTrue(guestNet.IsAborted);
            }
            finally
            {
                tHost.Dispose();
                tGuest.Dispose();
            }
        }

        [Test]
        public async Task UgsAuthenticationService_RespectsSuppressLiveServicesForTests()
        {
            bool prev = LudoVibeApp.SuppressLiveServicesForTests;
            try
            {
                LudoVibeApp.SuppressLiveServicesForTests = true;
                var auth = new UgsAuthenticationService();
                var res = await auth.EnsureSignedInAsync();
                Assert.IsFalse(res.Succeeded);
                Assert.IsFalse(auth.IsSignedIn);
            }
            finally
            {
                LudoVibeApp.SuppressLiveServicesForTests = prev;
            }
        }
    }
}
