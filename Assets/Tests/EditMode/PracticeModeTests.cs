using System;
using NUnit.Framework;
using UnityEngine;

namespace LudoVibe.Tests
{
    public sealed class PracticeModeTests
    {
        private DateTime _fakeUtc = new DateTime(2026, 12, 12, 12, 0, 0, DateTimeKind.Utc);

        private GameStateManager CreateState(int coins)
        {
            var s = new GameStateManager(usePlayerPrefs: false, utcNow: () => _fakeUtc);
            s.Data.Coins = coins;
            return s;
        }

        [TestCase(0)][TestCase(2)][TestCase(5)][TestCase(99)]
        public void PracticeConfig_EntryFeeIsAlwaysZero(int feeIndex)
        {
            var cfg = new MatchSetupConfig { FeeIndex = feeIndex, IsPractice = true };
            Assert.AreEqual(0, cfg.EntryFee);
            cfg.IsPractice = false;
            Assert.Greater(cfg.EntryFee, 0);
        }

        [Test]
        public void PracticeEntry_SucceedsWithZeroCoinsAndIgnoresAnyPassedFee()
        {
            var state = CreateState(0);
            var tx = new MatchTransactionManager(state, () => _fakeUtc);

            // Even if a caller passes a real fee, practice must not charge it
            Assert.IsTrue(tx.BeginMatchEntry(GameMode.VsComputer, 4, 5000, out var rec, out _, null, isPractice: true));
            Assert.AreEqual(0, state.Data.Coins);
            Assert.IsTrue(rec.IsPractice);
            Assert.AreEqual(0, rec.EntryFee);
            Assert.AreEqual(0, rec.PotPrize);
        }

        [Test]
        public void PaidEntry_StillRejectedWithZeroCoins()
        {
            var state = CreateState(0);
            var tx = new MatchTransactionManager(state, () => _fakeUtc);
            Assert.IsFalse(tx.BeginMatchEntry(GameMode.VsComputer, 2, 100, out _, out _));
        }

        [TestCase(true)][TestCase(false)]
        public void PracticeSettlement_AwardsNothingAndLeavesStatsUntouched(bool localOwnerWon)
        {
            var state = CreateState(0);
            state.Data.Wins = 7;
            state.Data.Matches = 20;
            var tx = new MatchTransactionManager(state, () => _fakeUtc);

            tx.BeginMatchEntry(GameMode.VsComputer, 2, 0, out var rec, out _, null, isPractice: true);
            tx.MarkMatchActive(rec.MatchId);

            Assert.IsTrue(tx.SettleMatch(rec.MatchId, localOwnerWon, out int awarded));
            Assert.AreEqual(0, awarded);
            Assert.AreEqual(0, state.Data.Coins);
            Assert.AreEqual(7, state.Data.Wins, "Practice must not count toward Wins");
            Assert.AreEqual(20, state.Data.Matches, "Practice must not count toward Matches");
            Assert.AreEqual(localOwnerWon ? MatchTransactionStatus.SettledWin : MatchTransactionStatus.SettledLoss, rec.Status);

            // No victory multiplier, and no second settlement
            Assert.IsFalse(tx.TryClaimDoubleReward(rec.MatchId, out _));
            Assert.IsFalse(tx.SettleMatch(rec.MatchId, localOwnerWon, out _));
            Assert.AreEqual(0, state.Data.Coins);
        }

        [Test]
        public void PaidSettlement_StillCountsStatsAndPaysPot()
        {
            var state = CreateState(1000);
            var tx = new MatchTransactionManager(state, () => _fakeUtc);
            tx.BeginMatchEntry(GameMode.VsComputer, 2, 500, out var rec, out _);
            tx.MarkMatchActive(rec.MatchId);
            tx.SettleMatch(rec.MatchId, true, out int awarded);
            Assert.AreEqual(1000, awarded);
            Assert.AreEqual(1500, state.Data.Coins);
            Assert.AreEqual(1, state.Data.Wins);
            Assert.AreEqual(1, state.Data.Matches);
        }

        [Test]
        public void LudoEngine_PracticeHasZeroPotAndSurvivesSnapshotRoundTrip()
        {
            var eng = new LudoEngine();
            eng.StartMatch(new MatchSetupConfig { Mode = GameMode.VsComputer, PlayerCount = 4, FeeIndex = 5, IsPractice = true }, "P1", 0);
            Assert.AreEqual(0, eng.PotPrize);
            Assert.IsTrue(eng.LastConfig.IsPractice);

            var restored = new LudoEngine();
            Assert.IsTrue(restored.ApplySnapshot(eng.ExportSnapshot()));
            Assert.IsTrue(restored.LastConfig.IsPractice);
            Assert.AreEqual(0, restored.LastConfig.EntryFee);
            Assert.AreEqual(0, restored.PotPrize);
        }

        [Test]
        public void SnakeEngine_PracticeHasZeroFeeAndPotAndSurvivesSnapshotRoundTrip()
        {
            var eng = new SnakeLadderEngine();
            eng.StartMatch(2, true, 2500, "P1", 0, PlayerColor.Red, null, null, isPractice: true);
            Assert.IsTrue(eng.LastIsPractice);
            Assert.AreEqual(0, eng.LastEntryFee);
            Assert.AreEqual(0, eng.PotPrize);

            var restored = new SnakeLadderEngine();
            Assert.IsTrue(restored.ApplySnapshot(eng.ExportSnapshot()));
            Assert.IsTrue(restored.LastIsPractice);
            Assert.AreEqual(0, restored.LastEntryFee);
        }

        [Test]
        public void PracticeFlag_SurvivesSaveJsonAndCloudMerge()
        {
            var state = CreateState(0);
            var tx = new MatchTransactionManager(state, () => _fakeUtc);
            tx.BeginMatchEntry(GameMode.SnakeLadder, 2, 0, out var rec, out _, null, isPractice: true);

            var reloaded = JsonUtility.FromJson<PlayerSaveData>(JsonUtility.ToJson(state.Data));
            Assert.IsTrue(reloaded.MatchTransactions.Find(t => t.MatchId == rec.MatchId).IsPractice);

            var merged = GameStateManager.MergeSaveData(reloaded, new PlayerSaveData());
            Assert.IsTrue(merged.MatchTransactions.Find(t => t.MatchId == rec.MatchId).IsPractice);
        }
    }
}
