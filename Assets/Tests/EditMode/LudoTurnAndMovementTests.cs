using System.Collections.Generic;
using NUnit.Framework;

namespace LudoVibe.Tests
{
    public sealed class LudoTurnAndMovementTests
    {
        private static LudoEngine CreateEngine(int players = 4, int seed = 77)
        {
            var eng = new LudoEngine();
            eng.SetDeterministicSeed(seed);
            eng.StartMatch(new MatchSetupConfig
            {
                Mode = GameMode.VsComputer,
                PlayerCount = players,
                HumanColor = PlayerColor.Red,
                FeeIndex = 2
            }, "HERO", 0);
            return eng;
        }

        [TestCase(-5, 1)][TestCase(0, 1)][TestCase(1, 1)][TestCase(3, 3)][TestCase(6, 6)][TestCase(99, 6)]
        public void ExecuteRoll_ClampsForcedDiceToValidRange1To6(int input, int expected)
        {
            var eng = CreateEngine();
            eng.CurrentPlayer.Tokens[0] = 5;
            var res = eng.ExecuteRoll(input);
            Assert.IsTrue(res.Valid);
            Assert.AreEqual(expected, res.DiceValue);
        }

        [Test]
        public void ExecuteRoll_RejectsWhenNotInRollPhaseOrInactive()
        {
            var eng = CreateEngine();
            eng.CurrentPlayer.Tokens[0] = 5;
            var r1 = eng.ExecuteRoll(4);
            Assert.IsTrue(r1.Valid);
            Assert.AreEqual(LudoPhase.PickToken, eng.Phase);

            var r2 = eng.ExecuteRoll(3);
            Assert.IsFalse(r2.Valid);

            eng.Stop();
            var r3 = eng.ExecuteRoll(6);
            Assert.IsFalse(r3.Valid);
        }

        [Test]
        public void ExecuteMove_GeneratesExactStepPathAndCommitsAtomically()
        {
            var eng = CreateEngine();
            var p = eng.CurrentPlayer;
            p.Tokens[0] = 48; // 48 -> 49 -> 50 -> 51 (home lane!) -> 52

            eng.ExecuteRoll(4);
            var move = eng.ExecuteMove(0);

            Assert.IsTrue(move.Valid);
            Assert.AreEqual(48, move.StartProgress);
            Assert.AreEqual(52, move.EndProgress);
            Assert.AreEqual(52, p.Tokens[0]); // Already committed atomically!
            CollectionAssert.AreEqual(new[] { 49, 50, 51, 52 }, move.StepProgressPath);
            Assert.AreEqual(4, move.StepGridCoords.Count);
            Assert.IsTrue(move.TurnAdvanced);
        }

        [Test]
        public void ExecuteMove_YardExitGeneratesSingleStepToStartCellZero()
        {
            var eng = CreateEngine();
            var p = eng.CurrentPlayer;

            eng.ExecuteRoll(6);
            var move = eng.ExecuteMove(2);

            Assert.IsTrue(move.Valid);
            Assert.AreEqual(-1, move.StartProgress);
            Assert.AreEqual(0, move.EndProgress);
            CollectionAssert.AreEqual(new[] { 0 }, move.StepProgressPath);
            Assert.IsTrue(move.BonusTurn);
            Assert.IsFalse(move.TurnAdvanced);
        }

        [Test]
        public void ExecuteMove_FinishTokenGrantsBonusTurnWithoutAdvancingTurn()
        {
            var eng = CreateEngine();
            var p = eng.CurrentPlayer;
            p.Tokens[0] = 53;

            eng.ExecuteRoll(3);
            var move = eng.ExecuteMove(0);

            Assert.IsTrue(move.Valid && move.FinishedToken && move.BonusTurn && !move.TurnAdvanced && !move.WonMatch);
            Assert.AreEqual(56, p.Tokens[0]);
            Assert.AreEqual(0, eng.TurnIndex);
            Assert.AreEqual(LudoPhase.Roll, eng.Phase);
        }

        [Test]
        public void ExecuteMove_RejectsInvalidIndicesAndIneligibleTokens()
        {
            var eng = CreateEngine();
            eng.CurrentPlayer.Tokens[0] = 5;
            eng.ExecuteRoll(3);

            Assert.IsFalse(eng.ExecuteMove(-1).Valid);
            Assert.IsFalse(eng.ExecuteMove(4).Valid);
            Assert.IsFalse(eng.ExecuteMove(1).Valid); // Still in yard on roll 3
            Assert.IsTrue(eng.ExecuteMove(0).Valid);
        }

        [Test]
        public void CommandValidator_BlocksPausedModalAnimatingDuplicateOutOfTurnAndStaleState()
        {
            var eng = CreateEngine();
            eng.CurrentPlayer.Tokens[0] = 5;
            var validator = new GameCommandValidator();

            var cmd = GameCommand.CreateRoll(eng.MatchId, eng.TurnNumber, eng.StateVersion, eng.CurrentPlayer.Color, 3, "cmd_1");

            // Paused -> rejected
            Assert.IsFalse(validator.ValidateLudoCommand(eng, cmd, GameRunState.Paused, ModalId.None, false).IsValid);
            // Modal open -> rejected
            Assert.IsFalse(validator.ValidateLudoCommand(eng, cmd, GameRunState.Playing, ModalId.Settings, false).IsValid);
            // Animating -> rejected
            Assert.IsFalse(validator.ValidateLudoCommand(eng, cmd, GameRunState.Playing, ModalId.None, true).IsValid);
            // Wrong actor -> rejected
            var wrongActor = GameCommand.CreateRoll(eng.MatchId, eng.TurnNumber, eng.StateVersion, PlayerColor.Green, 3, "cmd_wrong");
            Assert.IsFalse(validator.ValidateLudoCommand(eng, wrongActor, GameRunState.Playing, ModalId.None, false).IsValid);
            // Stale state version -> rejected
            var stale = GameCommand.CreateRoll(eng.MatchId, eng.TurnNumber, eng.StateVersion + 99, eng.CurrentPlayer.Color, 3, "cmd_stale");
            Assert.IsFalse(validator.ValidateLudoCommand(eng, stale, GameRunState.Playing, ModalId.None, false, false, true).IsValid);
            // Wrong MatchId -> rejected
            var wrongMatch = GameCommand.CreateRoll("other_match", eng.TurnNumber, eng.StateVersion, eng.CurrentPlayer.Color, 3, "cmd_m");
            Assert.IsFalse(validator.ValidateLudoCommand(eng, wrongMatch, GameRunState.Playing, ModalId.None, false).IsValid);

            // Valid -> accepted, then duplicate CommandId rejected
            Assert.IsTrue(validator.ValidateLudoCommand(eng, cmd, GameRunState.Playing, ModalId.None, false, true, true).IsValid);
            validator.MarkProcessed(cmd.CommandId);
            Assert.IsFalse(validator.ValidateLudoCommand(eng, cmd, GameRunState.Playing, ModalId.None, false, true, true).IsValid);
        }

        [Test]
        public void CommandValidator_RejectsHumanInputDuringBotTurn()
        {
            var eng = CreateEngine(2);
            eng.AdvanceTurn(); // Now Bot's turn
            Assert.IsTrue(eng.CurrentPlayer.IsBot);

            var validator = new GameCommandValidator();
            var cmd = GameCommand.CreateRoll(eng.MatchId, eng.TurnNumber, eng.StateVersion, eng.CurrentPlayer.Color);
            Assert.IsFalse(validator.ValidateLudoCommand(eng, cmd, GameRunState.Playing, ModalId.None, false, enforceHumanOnly: true).IsValid);
            Assert.IsTrue(validator.ValidateLudoCommand(eng, cmd, GameRunState.Playing, ModalId.None, false, enforceHumanOnly: false).IsValid);
        }

        [Test]
        public void TurnTimerManager_TicksPausesWarnsAndFiresOnceOnExpiry()
        {
            var timer = new TurnTimerManager { TurnDurationSeconds = 10f, WarningThresholdSeconds = 3f };
            int expiredCount = 0;
            timer.OnTurnExpired += () => expiredCount++;

            timer.StartTurn();
            Assert.IsTrue(timer.IsRunning);
            Assert.IsFalse(timer.IsWarning);

            // Paused ticks do nothing
            Assert.IsFalse(timer.Tick(5f, paused: true));
            Assert.AreEqual(10f, timer.RemainingSeconds, 0.001f);

            // Advance into warning zone
            Assert.IsFalse(timer.Tick(7.5f, paused: false));
            Assert.IsTrue(timer.IsWarning);

            // Expire
            Assert.IsTrue(timer.Tick(3f, paused: false));
            Assert.AreEqual(1, expiredCount);
            Assert.IsFalse(timer.IsRunning);

            // Extra tick after expiry does not double-fire
            Assert.IsFalse(timer.Tick(2f, paused: false));
            Assert.AreEqual(1, expiredCount);
        }

        [Test]
        public void SnapshotExportAndApply_RestoresExactDeterminism()
        {
            var eng = CreateEngine(4, seed: 42);
            eng.Players[0].Tokens = new[] { 12, 54, -1, 56 };
            eng.Players[1].Tokens = new[] { 0, 27, 41, -1 };
            eng.ExecuteRoll(6);

            var snap = eng.ExportSnapshot();
            var clone = new LudoEngine();
            Assert.IsTrue(clone.ApplySnapshot(snap));

            Assert.AreEqual(eng.MatchId, clone.MatchId);
            Assert.AreEqual(eng.Phase, clone.Phase);
            Assert.AreEqual(eng.TurnIndex, clone.TurnIndex);
            Assert.AreEqual(eng.DiceValue, clone.DiceValue);
            Assert.AreEqual(eng.SixStreak, clone.SixStreak);
            Assert.AreEqual(eng.StateVersion, clone.StateVersion);
            CollectionAssert.AreEqual(eng.Players[0].Tokens, clone.Players[0].Tokens);
            CollectionAssert.AreEqual(eng.Players[1].Tokens, clone.Players[1].Tokens);

            // Ensure deep clone isolation
            clone.Players[0].Tokens[0] = 99;
            Assert.AreEqual(12, eng.Players[0].Tokens[0]);
        }

        [TestCase(101)][TestCase(202)][TestCase(303)][TestCase(404)][TestCase(505)]
        public void FullMatchSimulation_CompletesDeterministicallyWithValidWinner(int seed)
        {
            var eng = CreateEngine(4, seed);
            var recorder = new MatchReplayRecorder();
            recorder.BeginMatch(eng.MatchId);

            int guard = 0;
            while (eng.IsActive && guard++ < 6000)
            {
                var cur = eng.CurrentPlayer;
                var rollCmd = GameCommand.CreateRoll(eng.MatchId, eng.TurnNumber, eng.StateVersion, cur.Color);
                var r = eng.ExecuteRoll();
                Assert.IsTrue(r.Valid, $"Roll failed on step {guard}: {r.RejectionReason}");
                recorder.Record(rollCmd, r.DiceValue, -1, r.StateVersion);

                if (eng.Phase == LudoPhase.PickToken)
                {
                    int pick = eng.ChooseBotToken(cur, r.EligibleTokens, r.DiceValue);
                    Assert.GreaterOrEqual(pick, 0);
                    var moveCmd = GameCommand.CreatePickToken(eng.MatchId, eng.TurnNumber, eng.StateVersion, cur.Color, pick);
                    var m = eng.ExecuteMove(pick);
                    Assert.IsTrue(m.Valid, $"Move failed on step {guard}: {m.RejectionReason}");
                    recorder.Record(moveCmd, r.DiceValue, pick, m.StateVersion);
                }
            }

            Assert.IsFalse(eng.IsActive, "Match failed to terminate within 6000 turns.");
            Assert.AreEqual(LudoPhase.Over, eng.Phase);
            Assert.Greater(recorder.Entries.Count, 20);

            int winners = 0;
            foreach (var p in eng.Players) if (p.AllFinished) winners++;
            Assert.AreEqual(1, winners);
        }
    }
}
