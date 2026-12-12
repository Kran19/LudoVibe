using System;
using System.Collections.Generic;
using UnityEngine;

namespace LudoVibe
{
    public enum ProviderAvailabilityStatus
    {
        Unavailable = 0,
        Available = 1,
        SandboxDevelopmentOnly = 2
    }

    public readonly struct AdRewardResult
    {
        public readonly bool Completed;
        public readonly ProviderAvailabilityStatus Status;
        public readonly string VerificationToken;
        public readonly string FailureReason;

        public AdRewardResult(bool completed, ProviderAvailabilityStatus status, string verificationToken, string failureReason)
        {
            Completed = completed;
            Status = status;
            VerificationToken = verificationToken ?? string.Empty;
            FailureReason = failureReason ?? string.Empty;
        }

        public static AdRewardResult Success(ProviderAvailabilityStatus status, string token) =>
            new AdRewardResult(true, status, token, string.Empty);

        public static AdRewardResult Failed(ProviderAvailabilityStatus status, string reason) =>
            new AdRewardResult(false, status, string.Empty, reason);
    }

    public readonly struct IapPurchaseResult
    {
        public readonly bool Succeeded;
        public readonly ProviderAvailabilityStatus Status;
        public readonly string VerifiedReceiptId;
        public readonly string FailureReason;

        public IapPurchaseResult(bool succeeded, ProviderAvailabilityStatus status, string verifiedReceiptId, string failureReason)
        {
            Succeeded = succeeded;
            Status = status;
            VerifiedReceiptId = verifiedReceiptId ?? string.Empty;
            FailureReason = failureReason ?? string.Empty;
        }

        public static IapPurchaseResult Success(ProviderAvailabilityStatus status, string receiptId) =>
            new IapPurchaseResult(true, status, receiptId, string.Empty);

        public static IapPurchaseResult Failed(ProviderAvailabilityStatus status, string reason) =>
            new IapPurchaseResult(false, status, string.Empty, reason);
    }

    public interface IAdService
    {
        string ProviderName { get; }
        ProviderAvailabilityStatus Availability { get; }
        bool IsRewardedReady(string placement);
        void ShowRewarded(string placement, Action<bool> onCompleted);
        void ShowRewardedVerified(string placement, Action<AdRewardResult> onCompleted);
    }

    public interface IIapService
    {
        string ProviderName { get; }
        ProviderAvailabilityStatus Availability { get; }
        bool IsStoreAvailable { get; }
        void PurchaseProduct(string productId, Action<bool, string> onCompleted);
        void PurchaseProductVerified(string productId, Action<IapPurchaseResult> onCompleted);
    }

    /// <summary>
    /// Fail-closed production ad provider used whenever no real ad SDK is integrated (always used in Release builds).
    /// Strictly refuses all rewarded placements and never grants coins or progress.
    /// </summary>
    public sealed class UnavailableAdService : IAdService
    {
        public string ProviderName => nameof(UnavailableAdService);
        public ProviderAvailabilityStatus Availability => ProviderAvailabilityStatus.Unavailable;
        public bool IsRewardedReady(string placement) => false;

        public void ShowRewarded(string placement, Action<bool> onCompleted)
        {
            onCompleted?.Invoke(false);
        }

        public void ShowRewardedVerified(string placement, Action<AdRewardResult> onCompleted)
        {
            onCompleted?.Invoke(AdRewardResult.Failed(
                ProviderAvailabilityStatus.Unavailable,
                "Rewarded ads are currently unavailable."));
        }
    }

    /// <summary>
    /// Fail-closed production IAP provider used whenever no real store SDK / receipt verifier is integrated
    /// (always used in Release builds). Strictly refuses all purchases and never grants items or coins.
    /// </summary>
    public sealed class UnavailableIapService : IIapService
    {
        public string ProviderName => nameof(UnavailableIapService);
        public ProviderAvailabilityStatus Availability => ProviderAvailabilityStatus.Unavailable;
        public bool IsStoreAvailable => false;

        public void PurchaseProduct(string productId, Action<bool, string> onCompleted)
        {
            onCompleted?.Invoke(false, "In-app purchases are currently unavailable.");
        }

        public void PurchaseProductVerified(string productId, Action<IapPurchaseResult> onCompleted)
        {
            onCompleted?.Invoke(IapPurchaseResult.Failed(
                ProviderAvailabilityStatus.Unavailable,
                "In-app purchases are currently unavailable."));
        }
    }

#if UNITY_EDITOR || DEBUG
    /// <summary>
    /// Editor / Development-build-only sandbox ad provider. Compiled out completely from non-Development Release builds.
    /// </summary>
    public sealed class SandboxAdService : IAdService
    {
        public bool SimulateFailure { get; set; }
        public string ProviderName => nameof(SandboxAdService);
        public ProviderAvailabilityStatus Availability => SimulateFailure
            ? ProviderAvailabilityStatus.Unavailable
            : ProviderAvailabilityStatus.SandboxDevelopmentOnly;

        public bool IsRewardedReady(string placement) => !SimulateFailure;

        public void ShowRewarded(string placement, Action<bool> onCompleted)
        {
            ShowRewardedVerified(placement, res => onCompleted?.Invoke(res.Completed));
        }

        public void ShowRewardedVerified(string placement, Action<AdRewardResult> onCompleted)
        {
            if (SimulateFailure)
            {
                onCompleted?.Invoke(AdRewardResult.Failed(ProviderAvailabilityStatus.Unavailable, "Simulated ad failure."));
                return;
            }
            string token = $"sandbox_ad_{placement}_{Guid.NewGuid():N}";
            onCompleted?.Invoke(AdRewardResult.Success(ProviderAvailabilityStatus.SandboxDevelopmentOnly, token));
        }
    }

    /// <summary>
    /// Editor / Development-build-only sandbox IAP provider. Compiled out completely from non-Development Release builds.
    /// </summary>
    public sealed class SandboxIapService : IIapService
    {
        public bool SimulateFailure { get; set; }
        public string ProviderName => nameof(SandboxIapService);
        public ProviderAvailabilityStatus Availability => SimulateFailure
            ? ProviderAvailabilityStatus.Unavailable
            : ProviderAvailabilityStatus.SandboxDevelopmentOnly;

        public bool IsStoreAvailable => !SimulateFailure;

        public void PurchaseProduct(string productId, Action<bool, string> onCompleted)
        {
            PurchaseProductVerified(productId, res =>
                onCompleted?.Invoke(res.Succeeded, res.Succeeded ? res.VerifiedReceiptId : res.FailureReason));
        }

        public void PurchaseProductVerified(string productId, Action<IapPurchaseResult> onCompleted)
        {
            if (SimulateFailure)
            {
                onCompleted?.Invoke(IapPurchaseResult.Failed(ProviderAvailabilityStatus.Unavailable, "Simulated store failure."));
                return;
            }
            string receiptTxId = $"sandbox_iap_{productId}_{Guid.NewGuid():N}";
            onCompleted?.Invoke(IapPurchaseResult.Success(ProviderAvailabilityStatus.SandboxDevelopmentOnly, receiptTxId));
        }
    }
#endif

    /// <summary>
    /// Central compile-time guarded provider factory: Release builds unconditionally receive fail-closed
    /// UnavailableAdService and UnavailableIapService; sandbox providers exist only in Editor or Development builds.
    /// </summary>
    public static class ServiceProviderFactory
    {
        public static bool IsSandboxPermitted
        {
            get
            {
#if UNITY_EDITOR
                return true;
#elif DEBUG
                return Debug.isDebugBuild;
#else
                return false;
#endif
            }
        }

        public static IAdService CreateDefaultAdService()
        {
#if UNITY_EDITOR
            return new SandboxAdService();
#elif DEBUG
            return Debug.isDebugBuild ? (IAdService)new SandboxAdService() : new UnavailableAdService();
#else
            return new UnavailableAdService();
#endif
        }

        public static IIapService CreateDefaultIapService()
        {
#if UNITY_EDITOR
            return new SandboxIapService();
#elif DEBUG
            return Debug.isDebugBuild ? (IIapService)new SandboxIapService() : new UnavailableIapService();
#else
            return new UnavailableIapService();
#endif
        }
    }

    public enum RecoveryDisposition
    {
        IgnoreAndClear = 0,
        ResumeActive = 1,
        RefundPendingAndClear = 2,
        AbandonCorruptActive = 3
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
        /// Evaluates how startup recovery should handle a saved match snapshot against its authoritative transaction record.
        /// Guarantees a match is NEVER both refunded and resumed, and settled/abandoned matches are NEVER resumed.
        /// </summary>
        public RecoveryDisposition EvaluateMatchRecovery(string matchId, bool snapshotValid)
        {
            var tx = FindTransaction(matchId);
            if (tx == null)
                return RecoveryDisposition.IgnoreAndClear;

            if (tx.Status == MatchTransactionStatus.SettledWin ||
                tx.Status == MatchTransactionStatus.SettledLoss ||
                tx.Status == MatchTransactionStatus.Refunded ||
                tx.Status == MatchTransactionStatus.Abandoned)
            {
                return RecoveryDisposition.IgnoreAndClear;
            }

            if (tx.Status == MatchTransactionStatus.PendingEntry)
                return RecoveryDisposition.RefundPendingAndClear;

            // tx.Status == MatchTransactionStatus.Active
            return snapshotValid
                ? RecoveryDisposition.ResumeActive
                : RecoveryDisposition.AbandonCorruptActive;
        }

        public bool BeginMatchEntry(
            GameMode mode,
            int playerCount,
            int entryFee,
            out MatchTransactionRecord record,
            out string error,
            string explicitMatchId = null,
            bool isPractice = false)
        {
            record = null;
            error = null;
            int clampedPlayers = Mathf.Clamp(playerCount, 2, 4);
            // Practice matches never charge an entry fee, whatever fee the caller passes
            int fee = isPractice ? 0 : Mathf.Max(0, entryFee);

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
                CreatedUtcTicks = _utcNow().Ticks,
                IsPractice = isPractice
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

        public bool AttachResumedActiveMatch(string matchId)
        {
            var tx = FindTransaction(matchId);
            if (tx == null || tx.Status != MatchTransactionStatus.Active) return false;
            ActiveMatchId = matchId;
            return true;
        }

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

        public bool SettleMatch(string matchId, bool localOwnerWon, out int awardedCoins)
        {
            awardedCoins = 0;
            var tx = FindTransaction(matchId);
            if (tx == null) return false;

            if (tx.Status != MatchTransactionStatus.Active && tx.Status != MatchTransactionStatus.PendingEntry)
                return false;

            string rewardTxId = $"settle_{matchId}";
            if (!_state.RecordTransactionId(rewardTxId))
                return false;

            tx.RewardTransactionId = rewardTxId;
            tx.SettledUtcTicks = _utcNow().Ticks;
            tx.Status = localOwnerWon ? MatchTransactionStatus.SettledWin : MatchTransactionStatus.SettledLoss;
            // Practice: never award coins (pot is always 0) and never touch Wins/Matches
            tx.AwardedCoins = (localOwnerWon && !tx.IsPractice) ? tx.PotPrize : 0;
            awardedCoins = tx.AwardedCoins;

            if (ActiveMatchId == matchId) ActiveMatchId = string.Empty;

            if (tx.IsPractice)
            {
                _state.Save();
                return true;
            }

            _state.RecordMatchResult(localOwnerWon);
            if (awardedCoins > 0)
                _state.AddCoins(awardedCoins);
            else
                _state.Save();

            return true;
        }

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