using System;
using System.Collections.Generic;
using UnityEngine;

namespace LudoVibe
{
    public interface IAdService
    {
        bool IsRewardedReady(string placement);
        void ShowRewarded(string placement, Action<bool> onCompleted);
    }

    public interface IIapService
    {
        bool IsStoreAvailable { get; }
        void PurchaseProduct(string productId, Action<bool, string> onCompleted);
    }

    /// <summary>
    /// Offline / Development sandbox ad service. Replace with Unity LevelPlay / AdMob in store builds
    /// while keeping all reward eligibility and cooldown checks enforced inside GameStateManager.
    /// </summary>
    public sealed class SandboxAdService : IAdService
    {
        public bool SimulateFailure { get; set; }
        public bool IsRewardedReady(string placement) => !SimulateFailure;

        public void ShowRewarded(string placement, Action<bool> onCompleted)
        {
            onCompleted?.Invoke(!SimulateFailure);
        }
    }

    /// <summary>
    /// Offline / Development sandbox IAP service. Replace with Unity Purchasing + server receipt validation
    /// before production store release.
    /// </summary>
    public sealed class SandboxIapService : IIapService
    {
        public bool SimulateFailure { get; set; }
        public bool IsStoreAvailable => !SimulateFailure;

        public void PurchaseProduct(string productId, Action<bool, string> onCompleted)
        {
            if (SimulateFailure)
            {
                onCompleted?.Invoke(false, "Simulated store failure");
                return;
            }
            string receiptTxId = $"sandbox_iap_{productId}_{Guid.NewGuid():N}";
            onCompleted?.Invoke(true, receiptTxId);
        }
    }

    /// <summary>
    /// Owns match economy integrity: unique MatchId, atomic entry-fee escrow, idempotent one-time reward
    /// settlement (never trusting client-supplied payout amounts), 1x double-reward idempotency, and recovery/refund
    /// of matches interrupted before gameplay starts.
    /// </summary>
    public sealed class MatchTransactionManager
    {
        private const int MaxStoredTransactions = 24;
        private readonly GameStateManager _state;
        private readonly Func<DateTime> _utcNow;

        public string ActiveMatchId { get; private set; } = string.Empty;

        public MatchTransactionManager(GameStateManager state, Func<DateTime> utcNow = null)
        {
            _state = state ?? throw new ArgumentNullException(nameof(state));
            _utcNow = utcNow ?? (() => DateTime.UtcNow);
        }

        public MatchTransactionRecord FindTransaction(string matchId)
        {
            if (string.IsNullOrEmpty(matchId) || _state.Data.MatchTransactions == null) return null;
            var list = _state.Data.MatchTransactions;
            for (int i = list.Count - 1; i >= 0; i--)
                if (list[i].MatchId == matchId) return list[i];
            return null;
        }

        /// <summary>
        /// Deducts entry fee once with a unique MatchId and EntryTransactionId BEFORE transition starts.
        /// If transition or startup fails before gameplay begins, RefundPendingMatch restores the exact fee once.
        /// </summary>
        public bool BeginMatchEntry(
            GameMode mode,
            int playerCount,
            int entryFee,
            out MatchTransactionRecord record,
            out string error,
            string explicitMatchId = null)
        {
            record = null;
            error = null;
            int clampedPlayers = Mathf.Clamp(playerCount, 2, 4);
            int fee = Mathf.Max(0, entryFee);

            if (fee > 0 && _state.Data.Coins < fee)
            {
                error = "Not enough coins! Lower Entry Fee or collect bonus coins.";
                return false;
            }

            string matchId = string.IsNullOrEmpty(explicitMatchId) ? Guid.NewGuid().ToString("N") : explicitMatchId;
            string entryTxId = $"entry_{matchId}";

            if (_state.HasTransactionId(entryTxId))
            {
                record = FindTransaction(matchId);
                error = "Duplicate match entry rejected.";
                return false;
            }

            if (fee > 0 && !_state.SpendCoins(fee, entryTxId))
            {
                error = "Unable to deduct entry fee.";
                return false;
            }

            record = new MatchTransactionRecord
            {
                MatchId = matchId,
                EntryTransactionId = entryTxId,
                Mode = mode,
                PlayerCount = clampedPlayers,
                EntryFee = fee,
                PotPrize = fee * clampedPlayers,
                Status = MatchTransactionStatus.PendingEntry,
                CreatedUtcTicks = _utcNow().Ticks
            };

            _state.Data.MatchTransactions ??= new List<MatchTransactionRecord>();
            _state.Data.MatchTransactions.Add(record);
            TrimHistory();
            ActiveMatchId = matchId;
            _state.Save();
            return true;
        }

        public bool MarkMatchActive(string matchId)
        {
            var tx = FindTransaction(matchId);
            if (tx == null || tx.Status != MatchTransactionStatus.PendingEntry) return false;
            tx.Status = MatchTransactionStatus.Active;
            ActiveMatchId = matchId;
            _state.Save();
            return true;
        }

        /// <summary>
        /// Idempotently refunds an entry fee ONLY when the match never transitioned into active gameplay.
        /// </summary>
        public bool RefundPendingMatch(string matchId)
        {
            var tx = FindTransaction(matchId);
            if (tx == null || tx.Status != MatchTransactionStatus.PendingEntry) return false;

            string refundTxId = $"refund_{matchId}";
            if (!_state.RecordTransactionId(refundTxId)) return false;

            tx.Status = MatchTransactionStatus.Refunded;
            tx.SettledUtcTicks = _utcNow().Ticks;
            if (ActiveMatchId == matchId) ActiveMatchId = string.Empty;
            if (tx.EntryFee > 0)
                _state.AddCoins(tx.EntryFee);
            else
                _state.Save();
            return true;
        }

        /// <summary>
        /// Marks an active match as abandoned when the player explicitly leaves mid-match (no refund, no double-settle).
        /// </summary>
        public bool MarkMatchAbandoned(string matchId)
        {
            var tx = FindTransaction(matchId);
            if (tx == null) return false;
            if (tx.Status == MatchTransactionStatus.PendingEntry)
                return RefundPendingMatch(matchId);
            if (tx.Status != MatchTransactionStatus.Active) return false;

            tx.Status = MatchTransactionStatus.Abandoned;
            tx.SettledUtcTicks = _utcNow().Ticks;
            if (ActiveMatchId == matchId) ActiveMatchId = string.Empty;
            _state.Save();
            return true;
        }

        /// <summary>
        /// Idempotent one-time match settlement. Derives payout strictly from the locked transaction record
        /// (never trusts a client-passed prize value). Returns false on duplicate settlement calls.
        /// </summary>
        public bool SettleMatch(string matchId, bool localOwnerWon, out int awardedCoins)
        {
            awardedCoins = 0;
            var tx = FindTransaction(matchId);
            if (tx == null) return false;

            // Reject duplicate settlement on already settled / refunded / abandoned matches
            if (tx.Status != MatchTransactionStatus.Active && tx.Status != MatchTransactionStatus.PendingEntry)
                return false;

            string rewardTxId = $"settle_{matchId}";
            if (!_state.RecordTransactionId(rewardTxId))
                return false;

            tx.RewardTransactionId = rewardTxId;
            tx.SettledUtcTicks = _utcNow().Ticks;
            tx.Status = localOwnerWon ? MatchTransactionStatus.SettledWin : MatchTransactionStatus.SettledLoss;
            tx.AwardedCoins = localOwnerWon ? tx.PotPrize : 0;
            awardedCoins = tx.AwardedCoins;

            if (ActiveMatchId == matchId) ActiveMatchId = string.Empty;

            _state.RecordMatchResult(localOwnerWon);
            if (awardedCoins > 0)
                _state.AddCoins(awardedCoins);
            else
                _state.Save();

            return true;
        }

        /// <summary>
        /// One-time idempotent 2X bonus claim bound to a specific settled winning MatchId.
        /// </summary>
        public bool TryClaimDoubleReward(string matchId, out int bonusCoins)
        {
            bonusCoins = 0;
            var tx = FindTransaction(matchId);
            if (tx == null || tx.Status != MatchTransactionStatus.SettledWin || tx.AwardedCoins <= 0)
                return false;

            string dblTxId = $"double_{matchId}";
            if (!string.IsNullOrEmpty(tx.DoubleRewardTransactionId) || !_state.RecordTransactionId(dblTxId))
                return false;

            tx.DoubleRewardTransactionId = dblTxId;
            bonusCoins = tx.AwardedCoins;
            _state.AddCoins(bonusCoins);
            return true;
        }

        /// <summary>
        /// Called at startup: refunds any PendingEntry transaction interrupted before the match started.
        /// Active matches remain Active so MatchRecoveryManager can resume or cleanly settle them.
        /// </summary>
        public int RecoverInterruptedPendingEntries()
        {
            if (_state.Data.MatchTransactions == null) return 0;
            int refunded = 0;
            for (int i = 0; i < _state.Data.MatchTransactions.Count; i++)
            {
                var tx = _state.Data.MatchTransactions[i];
                if (tx.Status == MatchTransactionStatus.PendingEntry)
                {
                    if (RefundPendingMatch(tx.MatchId))
                        refunded++;
                }
            }
            return refunded;
        }

        private void TrimHistory()
        {
            var list = _state.Data.MatchTransactions;
            while (list.Count > MaxStoredTransactions)
            {
                // Never evict PendingEntry or Active records
                int removeIdx = -1;
                for (int i = 0; i < list.Count; i++)
                {
                    if (list[i].Status != MatchTransactionStatus.PendingEntry &&
                        list[i].Status != MatchTransactionStatus.Active)
                    {
                        removeIdx = i;
                        break;
                    }
                }
                if (removeIdx < 0) break;
                list.RemoveAt(removeIdx);
            }
        }
    }
}
