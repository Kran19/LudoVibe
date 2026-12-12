using System;
using System.Collections.Generic;
using NUnit.Framework;

namespace LudoVibe.Tests
{
    public sealed class EconomyAndSaveSyncTests
    {
        private DateTime _fakeUtc;

        [SetUp]
        public void Setup()
        {
            _fakeUtc = new DateTime(2026, 12, 12, 12, 0, 0, DateTimeKind.Utc);
        }

        private GameStateManager CreateState(int initialCoins = 5000)
        {
            var state = new GameStateManager(usePlayerPrefs: false, utcNow: () => _fakeUtc);
            state.Data.Coins = initialCoins;
            return state;
        }

        [Test]
        public void MatchTransaction_EntryDeductionAndIdempotentWinSettlement()
        {
            var state = CreateState(2000);
            var txMgr = new MatchTransactionManager(state, () => _fakeUtc);

            Assert.IsTrue(txMgr.BeginMatchEntry(GameMode.VsComputer, 4, 500, out var tx, out _));
            Assert.AreEqual(1500, state.Data.Coins);
            Assert.AreEqual(2000, tx.PotPrize);
            Assert.AreEqual(MatchTransactionStatus.PendingEntry, tx.Status);

            Assert.IsTrue(txMgr.MarkMatchActive(tx.MatchId));
            Assert.AreEqual(MatchTransactionStatus.Active, tx.Status);

            // First settlement credits exact PotPrize (2000)
            Assert.IsTrue(txMgr.SettleMatch(tx.MatchId, localOwnerWon: true, out int awarded));
            Assert.AreEqual(2000, awarded);
            Assert.AreEqual(3500, state.Data.Coins);
            Assert.AreEqual(1, state.Data.Wins);
            Assert.AreEqual(1, state.Data.Matches);

            // Second duplicate settlement MUST be rejected!
            Assert.IsFalse(txMgr.SettleMatch(tx.MatchId, localOwnerWon: true, out int dupAward));
            Assert.AreEqual(0, dupAward);
            Assert.AreEqual(3500, state.Data.Coins);
            Assert.AreEqual(1, state.Data.Wins);
            Assert.AreEqual(1, state.Data.Matches);
        }

        [Test]
        public void MatchTransaction_RematchRequiresFreshEntryFee_BlocksFreeCoinExploit()
        {
            var state = CreateState(500);
            var txMgr = new MatchTransactionManager(state, () => _fakeUtc);

            // Enter 500-coin match -> coins drop to 0
            Assert.IsTrue(txMgr.BeginMatchEntry(GameMode.VsComputer, 2, 500, out var tx1, out _));
            Assert.AreEqual(0, state.Data.Coins);
            txMgr.MarkMatchActive(tx1.MatchId);
            txMgr.SettleMatch(tx1.MatchId, localOwnerWon: false, out _);
            Assert.AreEqual(0, state.Data.Coins);

            // Rematch with 0 coins MUST fail!
            Assert.IsFalse(txMgr.BeginMatchEntry(GameMode.VsComputer, 2, 500, out _, out string err));
            Assert.IsNotEmpty(err);
        }

        [Test]
        public void MatchTransaction_PendingRefundIsIdempotentAndBlockedOnceActive()
        {
            var state = CreateState(1000);
            var txMgr = new MatchTransactionManager(state, () => _fakeUtc);

            txMgr.BeginMatchEntry(GameMode.VsComputer, 2, 500, out var tx, out _);
            Assert.AreEqual(500, state.Data.Coins);

            // Simulate crash during fade before gameplay started -> recover refunds once
            Assert.AreEqual(1, txMgr.RecoverInterruptedPendingEntries());
            Assert.AreEqual(1000, state.Data.Coins);
            Assert.AreEqual(MatchTransactionStatus.Refunded, tx.Status);

            // Second refund attempt does nothing
            Assert.IsFalse(txMgr.RefundPendingMatch(tx.MatchId));
            Assert.AreEqual(1000, state.Data.Coins);

            // Active match cannot be refunded
            txMgr.BeginMatchEntry(GameMode.VsComputer, 2, 500, out var tx2, out _);
            txMgr.MarkMatchActive(tx2.MatchId);
            Assert.IsFalse(txMgr.RefundPendingMatch(tx2.MatchId));
            Assert.AreEqual(500, state.Data.Coins);
        }

        [Test]
        public void MatchTransaction_DoubleRewardIsStrictlyOneTimePerSettledWin()
        {
            var state = CreateState(1000);
            var txMgr = new MatchTransactionManager(state, () => _fakeUtc);

            txMgr.BeginMatchEntry(GameMode.VsComputer, 2, 500, out var tx, out _);
            txMgr.MarkMatchActive(tx.MatchId);
            txMgr.SettleMatch(tx.MatchId, localOwnerWon: true, out int winCoins); // +1000 -> 1500
            Assert.AreEqual(1000, winCoins);

            // First 2X claim succeeds (+1000 -> 2500)
            Assert.IsTrue(txMgr.TryClaimDoubleReward(tx.MatchId, out int bonus));
            Assert.AreEqual(1000, bonus);
            Assert.AreEqual(2500, state.Data.Coins);

            // Second 2X claim MUST fail!
            Assert.IsFalse(txMgr.TryClaimDoubleReward(tx.MatchId, out int bonus2));
            Assert.AreEqual(0, bonus2);
            Assert.AreEqual(2500, state.Data.Coins);
        }

        [Test]
        public void MatchTransaction_DoubleRewardRejectedOnLossOrAbandoned()
        {
            var state = CreateState(1000);
            var txMgr = new MatchTransactionManager(state, () => _fakeUtc);

            txMgr.BeginMatchEntry(GameMode.VsComputer, 2, 250, out var tx, out _);
            txMgr.MarkMatchActive(tx.MatchId);
            txMgr.SettleMatch(tx.MatchId, localOwnerWon: false, out _);

            Assert.IsFalse(txMgr.TryClaimDoubleReward(tx.MatchId, out _));
        }

        [Test]
        public void CloudMerge_EqualMatchesButNewerCloudRevisionAppliesNewerCoinsAndUnionsCosmetics()
        {
            // Exact audit failure case: Local 50 matches / 1000 coins vs Cloud 50 matches / 2000 coins!
            var local = new PlayerSaveData
            {
                SaveRevision = 10,
                LastUpdatedUtcTicks = _fakeUtc.Ticks,
                Matches = 50,
                Wins = 22,
                Coins = 1000,
                OwnedTokens = new List<string> { "pin", "pawn", "cat" },
                OwnedDice = new List<string> { "white" },
                AdProgress = new List<AdProgressEntry> { new() { Key = "t_crown", Count = 3 } },
                CompletedTransactionIds = new List<string> { "tx_a" }
            };

            var cloud = new PlayerSaveData
            {
                SaveRevision = 12,
                LastUpdatedUtcTicks = _fakeUtc.AddMinutes(5).Ticks,
                Matches = 50,
                Wins = 25,
                Coins = 2000,
                OwnedTokens = new List<string> { "pin", "pawn", "crown" },
                OwnedDice = new List<string> { "white", "star" },
                AdProgress = new List<AdProgressEntry> { new() { Key = "t_crown", Count = 1 }, new() { Key = "t_bear", Count = 4 } },
                CompletedTransactionIds = new List<string> { "tx_b" }
            };

            var merged = GameStateManager.MergeSaveData(local, cloud);

            Assert.AreEqual(2000, merged.Coins);
            Assert.AreEqual(25, merged.Wins);
            Assert.AreEqual(13, merged.SaveRevision);
            CollectionAssert.IsSubsetOf(new[] { "pin", "pawn", "cat", "crown" }, merged.OwnedTokens);
            CollectionAssert.IsSubsetOf(new[] { "white", "star" }, merged.OwnedDice);
            CollectionAssert.Contains(merged.CompletedTransactionIds, "tx_a");
            CollectionAssert.Contains(merged.CompletedTransactionIds, "tx_b");

            var state = CreateState();
            state.ApplyCloudMerge(merged);
            Assert.AreEqual(3, state.GetAdProgress("t_crown"));
            Assert.AreEqual(4, state.GetAdProgress("t_bear"));
        }

        [Test]
        public void NoAdsExpiry_UsesRealUtcTimestampAndExpiresCleanly()
        {
            var state = CreateState();
            Assert.IsFalse(state.IsNoAdsActive);
            Assert.AreEqual(0, state.RemainingNoAdsDays);

            state.GrantNoAdsHours(16.0);
            Assert.IsTrue(state.IsNoAdsActive);
            Assert.AreEqual(1, state.RemainingNoAdsDays);

            // Advance 17 hours -> expired!
            _fakeUtc = _fakeUtc.AddHours(17);
            Assert.IsFalse(state.IsNoAdsActive);
            Assert.AreEqual(0, state.RemainingNoAdsDays);
        }

        [Test]
        public void DailySpin_EnforcesRealUtcCooldown()
        {
            var state = CreateState();
            Assert.IsTrue(state.CanSpinDailyNow(out _));

            state.MarkDailySpinClaimedNow();
            Assert.IsFalse(state.CanSpinDailyNow(out var rem));
            Assert.Greater(rem.TotalHours, 2.9);

            _fakeUtc = _fakeUtc.AddHours(3).AddSeconds(1);
            Assert.IsTrue(state.CanSpinDailyNow(out _));
        }

        [Test]
        public void DailyRewards_EnforcesSequentialDay1To7AndCooldown()
        {
            var state = CreateState();

            // Cannot jump straight to Day 7 on Day 1!
            Assert.IsFalse(state.TryClaimDailyDay(7, out _));
            Assert.IsFalse(state.TryClaimDailyDay(2, out _));

            // Day 1 succeeds
            Assert.IsTrue(state.TryClaimDailyDay(1, out _));

            // Immediately claiming Day 2 blocked by cooldown
            Assert.IsFalse(state.TryClaimDailyDay(2, out _));

            // Advance 21 hours -> Day 2 unlocks, Day 3 still blocked
            _fakeUtc = _fakeUtc.AddHours(21);
            Assert.IsFalse(state.TryClaimDailyDay(3, out _));
            Assert.IsTrue(state.TryClaimDailyDay(2, out _));
        }

        [Test]
        public void FreeShopCoins_EnforcesCooldownAndIdempotencyLedger()
        {
            var state = CreateState(100);
            Assert.IsTrue(state.CanClaimFreeShopCoins(out _));
            state.MarkFreeShopCoinsClaimedNow();
            Assert.IsFalse(state.CanClaimFreeShopCoins(out _));

            _fakeUtc = _fakeUtc.AddMinutes(3);
            Assert.IsTrue(state.CanClaimFreeShopCoins(out _));

            // Idempotent coin add ignores duplicate txId
            state.AddCoins(500, "reward_unique_1");
            state.AddCoins(500, "reward_unique_1");
            Assert.AreEqual(600, state.Data.Coins);
        }

        [Test]
        public void MatchRecoveryManager_SavesLoadsAndClearsLudoAndSnakeSnapshots()
        {
            var recovery = new MatchRecoveryManager(usePlayerPrefs: false);
            var ludo = new LudoEngine();
            ludo.StartMatch(new MatchSetupConfig { Mode = GameMode.VsComputer, PlayerCount = 2 }, "P1", 0);
            ludo.Players[0].Tokens[0] = 24;

            recovery.SaveLudoSnapshot(ludo);
            Assert.IsTrue(recovery.TryLoad(out var rec));
            Assert.AreEqual(ludo.MatchId, rec.MatchId);
            Assert.AreEqual(24, rec.LudoSnapshot.Players[0].Tokens[0]);

            recovery.Clear();
            Assert.IsFalse(recovery.TryLoad(out _));

            var snake = new SnakeLadderEngine();
            snake.StartMatch(2, true, 100, "P1", 0);
            snake.Players[0].Tile = 67;
            recovery.SaveSnakeSnapshot(snake);
            Assert.IsTrue(recovery.TryLoad(out var sRec));
            Assert.AreEqual(67, sRec.SnakeSnapshot.Players[0].Tile);
        }

        [Test]
        public void UnavailableProviders_NeverReportSuccessOrGrantTokens()
        {
            IAdService ad = new UnavailableAdService();
            IIapService iap = new UnavailableIapService();

            Assert.AreEqual(ProviderAvailabilityStatus.Unavailable, ad.Availability);
            Assert.IsFalse(ad.IsRewardedReady("match_setup_500"));
            bool adBool = true;
            ad.ShowRewarded("match_setup_500", ok => adBool = ok);
            Assert.IsFalse(adBool);

            AdRewardResult adRes = default;
            ad.ShowRewardedVerified("match_setup_500", r => adRes = r);
            Assert.IsFalse(adRes.Completed);
            Assert.AreEqual(ProviderAvailabilityStatus.Unavailable, adRes.Status);
            Assert.IsEmpty(adRes.VerificationToken);

            Assert.AreEqual(ProviderAvailabilityStatus.Unavailable, iap.Availability);
            Assert.IsFalse(iap.IsStoreAvailable);
            bool iapBool = true;
            iap.PurchaseProduct("starter", (ok, _) => iapBool = ok);
            Assert.IsFalse(iapBool);

            IapPurchaseResult iapRes = default;
            iap.PurchaseProductVerified("starter", r => iapRes = r);
            Assert.IsFalse(iapRes.Succeeded);
            Assert.AreEqual(ProviderAvailabilityStatus.Unavailable, iapRes.Status);
            Assert.IsEmpty(iapRes.VerifiedReceiptId);
        }

        [Test]
        public void MatchSetupBonus_RequiresVerifiedTokenEnforcesCooldownAndBlocksReplay()
        {
            var state = CreateState(100);

            // Empty token rejected
            Assert.IsFalse(state.TryConsumeMatchSetupBonus(string.Empty, 500, out _));
            Assert.AreEqual(100, state.Data.Coins);

            // Verified token succeeds once
            Assert.IsTrue(state.TryConsumeMatchSetupBonus("tok_verified_1", 500, out _));
            Assert.AreEqual(600, state.Data.Coins);

            // Immediate repeat blocked by 15-minute cooldown
            Assert.IsFalse(state.CanClaimMatchSetupBonus(out var rem));
            Assert.Greater(rem.TotalMinutes, 14.0);
            Assert.IsFalse(state.TryConsumeMatchSetupBonus("tok_verified_2", 500, out _));
            Assert.AreEqual(600, state.Data.Coins);

            // After 16 minutes, replaying the OLD verification token is still blocked by idempotency ledger!
            _fakeUtc = _fakeUtc.AddMinutes(16);
            Assert.IsTrue(state.CanClaimMatchSetupBonus(out _));
            Assert.IsFalse(state.TryConsumeMatchSetupBonus("tok_verified_1", 500, out _));
            Assert.AreEqual(600, state.Data.Coins);

            // Fresh verified token after cooldown succeeds
            Assert.IsTrue(state.TryConsumeMatchSetupBonus("tok_verified_3", 500, out _));
            Assert.AreEqual(1100, state.Data.Coins);
        }

        [Test]
        public void RecoveryDisposition_EnforcesExactTransactionRulesWithoutDoubleRefundOrResume()
        {
            var state = CreateState(2000);
            var txMgr = new MatchTransactionManager(state, () => _fakeUtc);

            // Unknown MatchId -> IgnoreAndClear
            Assert.AreEqual(RecoveryDisposition.IgnoreAndClear, txMgr.EvaluateMatchRecovery("unknown_id", true));

            // PendingEntry -> RefundPendingAndClear (never ResumeActive)
            txMgr.BeginMatchEntry(GameMode.VsComputer, 2, 500, out var txPending, out _);
            Assert.AreEqual(RecoveryDisposition.RefundPendingAndClear, txMgr.EvaluateMatchRecovery(txPending.MatchId, true));

            // Active + valid snapshot -> ResumeActive; Active + corrupt snapshot -> AbandonCorruptActive
            txMgr.BeginMatchEntry(GameMode.VsComputer, 2, 500, out var txActive, out _);
            txMgr.MarkMatchActive(txActive.MatchId);
            Assert.AreEqual(RecoveryDisposition.ResumeActive, txMgr.EvaluateMatchRecovery(txActive.MatchId, snapshotValid: true));
            Assert.AreEqual(RecoveryDisposition.AbandonCorruptActive, txMgr.EvaluateMatchRecovery(txActive.MatchId, snapshotValid: false));

            // Settled -> IgnoreAndClear (never resumed!)
            txMgr.SettleMatch(txActive.MatchId, localOwnerWon: true, out _);
            Assert.AreEqual(RecoveryDisposition.IgnoreAndClear, txMgr.EvaluateMatchRecovery(txActive.MatchId, snapshotValid: true));
        }

        [Test]
        public void MatchRecoveryValidator_RejectsCorruptEndedMismatchedAndOutOfRangeSnapshots()
        {
            var ludo = new LudoEngine();
            ludo.StartMatch(new MatchSetupConfig { Mode = GameMode.VsComputer, PlayerCount = 2 }, "P1", 0);
            var validRec = new ActiveMatchRecoveryRecord
            {
                MatchId = ludo.MatchId,
                Mode = GameMode.VsComputer,
                LudoSnapshot = ludo.ExportSnapshot()
            };
            Assert.IsTrue(MatchRecoveryManager.ValidateRecord(validRec, out _));

            // Mismatched MatchId
            validRec.LudoSnapshot.MatchId = "wrong_id";
            Assert.IsFalse(MatchRecoveryManager.ValidateRecord(validRec, out _));
            validRec.LudoSnapshot.MatchId = ludo.MatchId;

            // Out-of-range token progress
            validRec.LudoSnapshot.Players[0].Tokens[0] = 99;
            Assert.IsFalse(MatchRecoveryManager.ValidateRecord(validRec, out _));
            validRec.LudoSnapshot.Players[0].Tokens[0] = 10;

            // Already ended match
            validRec.LudoSnapshot.IsActive = false;
            Assert.IsFalse(MatchRecoveryManager.ValidateRecord(validRec, out _));
        }
    }
}
