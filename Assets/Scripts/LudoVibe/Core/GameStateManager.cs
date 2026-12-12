using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;

namespace LudoVibe
{
    /// <summary>
    /// Owns persistent player progression, local PlayerPrefs save, revision-based per-field Cloud Save merge,
    /// serialized cloud write queue (preventing concurrent out-of-order HTTP writes), UTC cooldowns/expiries,
    /// transaction idempotency ledger, and Remote Config liveops_enabled gating.
    /// </summary>
    public sealed class GameStateManager
    {
        private const string PrefsKey = "ludo_vibe_unity_save_v1";
        private const int MaxTransactionIds = 96;
        private static readonly TimeSpan DailySpinCooldown = TimeSpan.FromHours(3);
        private static readonly TimeSpan DailyRewardCooldown = TimeSpan.FromHours(20);
        private static readonly TimeSpan FreeShopCoinCooldown = TimeSpan.FromMinutes(2);
        private static readonly TimeSpan MatchSetupBonusCooldown = TimeSpan.FromMinutes(15);

        private readonly bool _usePlayerPrefs;
        private readonly Func<DateTime> _utcNow;

        private bool _cloudSyncInFlight;
        private bool _cloudSyncDirty;

        public PlayerSaveData Data { get; private set; }
        public bool LiveOpsEnabled { get; private set; } = true;
        public bool CloudReady { get; private set; }
        public int CloudSyncAttempts { get; private set; }

        public event Action OnStateChanged;
        public event Action<int> OnCoinsChanged;
        public event Action<ArenaTheme> OnThemeChanged;

        public GameStateManager(bool usePlayerPrefs = true, Func<DateTime> utcNow = null)
        {
            _usePlayerPrefs = usePlayerPrefs;
            _utcNow = utcNow ?? (() => DateTime.UtcNow);
            if (_usePlayerPrefs)
                LoadLocal();
            else
            {
                Data = new PlayerSaveData();
                Sanitize();
            }
        }

        public ArenaTheme CurrentArenaTheme =>
            (ArenaTheme)Mathf.Clamp(Data.ArenaThemeIndex, 0, 2);

        public BotDifficulty CurrentBotDifficulty =>
            (BotDifficulty)Mathf.Clamp(Data.BotDifficultyIndex, 0, 2);

        public bool IsNoAdsActive
        {
            get
            {
                RefreshNoAdsDerivedDays();
                return Data.NoAdsExpiryUtcTicks > _utcNow().Ticks;
            }
        }

        public int RemainingNoAdsDays
        {
            get
            {
                RefreshNoAdsDerivedDays();
                return Data.NoAdsDays;
            }
        }

        public void LoadLocal()
        {
            try
            {
                string json = PlayerPrefs.GetString(PrefsKey, string.Empty);
                if (!string.IsNullOrEmpty(json))
                    Data = JsonUtility.FromJson<PlayerSaveData>(json) ?? new PlayerSaveData();
                else
                    Data = new PlayerSaveData();
            }
            catch
            {
                Data = new PlayerSaveData();
            }

            Sanitize();
        }

        public void Sanitize()
        {
            if (Data == null) Data = new PlayerSaveData();
            if (Data.SaveSchemaVersion < 2) Data.SaveSchemaVersion = 2;
            if (string.IsNullOrWhiteSpace(Data.PlayerName)) Data.PlayerName = "SUPER PLAYER";
            if (Data.Coins < 0) Data.Coins = 0;
            if (Data.OwnedTokens == null || Data.OwnedTokens.Count == 0)
                Data.OwnedTokens = new List<string> { "pin", "pawn" };
            if (Data.OwnedDice == null || Data.OwnedDice.Count == 0)
                Data.OwnedDice = new List<string> { "white" };
            if (Data.AdProgress == null)
                Data.AdProgress = new List<AdProgressEntry>();
            if (Data.RewardRushClaimed == null)
                Data.RewardRushClaimed = new List<int> { 0 };
            if (Data.DailyClaimed == null)
                Data.DailyClaimed = new List<int>();
            if (Data.CompletedTransactionIds == null)
                Data.CompletedTransactionIds = new List<string>();
            if (Data.MatchTransactions == null)
                Data.MatchTransactions = new List<MatchTransactionRecord>();
            if (!Data.OwnedTokens.Contains(Data.EquippedToken)) Data.EquippedToken = "pin";
            if (!Data.OwnedDice.Contains(Data.EquippedDice)) Data.EquippedDice = "white";

            // Migrate legacy integer NoAdsDays into real UTC expiry timestamp
            if (Data.NoAdsExpiryUtcTicks <= 0 && Data.NoAdsDays > 0)
            {
                Data.NoAdsExpiryUtcTicks = _utcNow().AddDays(Data.NoAdsDays).Ticks;
            }
            RefreshNoAdsDerivedDays();
        }

        private void RefreshNoAdsDerivedDays()
        {
            if (Data == null) return;
            long nowTicks = _utcNow().Ticks;
            if (Data.NoAdsExpiryUtcTicks > nowTicks)
            {
                double remDays = TimeSpan.FromTicks(Data.NoAdsExpiryUtcTicks - nowTicks).TotalDays;
                Data.NoAdsDays = Mathf.Max(1, Mathf.CeilToInt((float)remDays));
            }
            else
            {
                Data.NoAdsDays = 0;
            }
        }

        public void Save()
        {
            Sanitize();
            Data.SaveRevision++;
            Data.LastUpdatedUtcTicks = _utcNow().Ticks;

            if (_usePlayerPrefs)
            {
                try
                {
                    string json = JsonUtility.ToJson(Data);
                    PlayerPrefs.SetString(PrefsKey, json);
                    PlayerPrefs.Save();
                }
                catch (Exception e)
                {
                    Debug.LogWarning($"[LudoVibe] Local save failed: {e.Message}");
                }
            }

            if (Application.isPlaying && LiveOpsEnabled && CloudReady)
            {
                EnqueueCloudSync();
            }

            OnStateChanged?.Invoke();
        }

        private void EnqueueCloudSync()
        {
            _cloudSyncDirty = true;
            if (!_cloudSyncInFlight)
                _ = DrainCloudSyncQueueAsync();
        }

        private async Task DrainCloudSyncQueueAsync()
        {
            if (_cloudSyncInFlight) return;
            _cloudSyncInFlight = true;
            try
            {
                while (_cloudSyncDirty)
                {
                    _cloudSyncDirty = false;
                    await SyncToCloudAsync();
                }
            }
            finally
            {
                _cloudSyncInFlight = false;
            }
        }

        public async Task InitializeLiveServicesAsync()
        {
            if (!Application.isPlaying) return;
            try
            {
                bool signedIn = await PlayerAuthentication.SignedIn;
                CloudReady = signedIn;
                await RefreshLiveOpsFlagAsync();

                if (CloudReady && LiveOpsEnabled)
                {
                    string cloudJson = await PlayerSave.LoadAsync<string>(null);
                    if (!string.IsNullOrEmpty(cloudJson))
                    {
                        var cloud = JsonUtility.FromJson<PlayerSaveData>(cloudJson);
                        if (cloud != null && ApplyCloudMerge(cloud))
                        {
                            if (_usePlayerPrefs)
                            {
                                PlayerPrefs.SetString(PrefsKey, JsonUtility.ToJson(Data));
                                PlayerPrefs.Save();
                            }
                            EnqueueCloudSync();
                            OnStateChanged?.Invoke();
                            OnCoinsChanged?.Invoke(Data.Coins);
                        }
                    }
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[LudoVibe] Live services fallback to local: {e.Message}");
            }
        }

        /// <summary>
        /// Deterministic per-field conflict resolution between local and cloud saves.
        /// Never discards valid cloud progress when Matches are equal; unions unlocked cosmetics and
        /// transaction ledgers, takes max monotonic counters/expiries, and picks mutable preferences/balance
        /// from the higher (SaveRevision, LastUpdatedUtcTicks) record.
        /// </summary>
        public bool ApplyCloudMerge(PlayerSaveData cloud)
        {
            if (cloud == null) return false;
            var merged = MergeSaveData(Data, cloud);
            Data = merged;
            Sanitize();
            return true;
        }

        public static PlayerSaveData MergeSaveData(PlayerSaveData local, PlayerSaveData cloud)
        {
            if (local == null) return cloud ?? new PlayerSaveData();
            if (cloud == null) return local;

            bool cloudIsNewer =
                cloud.SaveRevision > local.SaveRevision ||
                (cloud.SaveRevision == local.SaveRevision && cloud.LastUpdatedUtcTicks > local.LastUpdatedUtcTicks);

            var primary = cloudIsNewer ? cloud : local;
            var secondary = cloudIsNewer ? local : cloud;

            var merged = new PlayerSaveData
            {
                SaveSchemaVersion = Math.Max(2, Math.Max(local.SaveSchemaVersion, cloud.SaveSchemaVersion)),
                SaveRevision = Math.Max(local.SaveRevision, cloud.SaveRevision) + 1,
                LastUpdatedUtcTicks = Math.Max(local.LastUpdatedUtcTicks, cloud.LastUpdatedUtcTicks),

                // Mutable preferences & balance from newer revision
                PlayerName = primary.PlayerName,
                AvatarIndex = primary.AvatarIndex,
                Coins = primary.Coins,
                EquippedToken = primary.EquippedToken,
                EquippedDice = primary.EquippedDice,
                SoundOn = primary.SoundOn,
                MusicVolume = primary.MusicVolume,
                SfxVolume = primary.SfxVolume,
                ArenaThemeIndex = primary.ArenaThemeIndex,
                BotDifficultyIndex = primary.BotDifficultyIndex,

                // Monotonic progression counters & expiries: take maximum
                NoAdsAdProgress = Math.Max(local.NoAdsAdProgress, cloud.NoAdsAdProgress),
                NoAdsExpiryUtcTicks = Math.Max(local.NoAdsExpiryUtcTicks, cloud.NoAdsExpiryUtcTicks),
                NoAdsDays = Math.Max(local.NoAdsDays, cloud.NoAdsDays),
                RewardRushUnlocked = Math.Max(local.RewardRushUnlocked, cloud.RewardRushUnlocked),
                FbClaimed = local.FbClaimed || cloud.FbClaimed,
                Wins = Math.Max(local.Wins, cloud.Wins),
                Matches = Math.Max(local.Matches, cloud.Matches),
                LastDailySpinUtcTicks = Math.Max(local.LastDailySpinUtcTicks, cloud.LastDailySpinUtcTicks),
                LastDailyRewardUtcTicks = Math.Max(local.LastDailyRewardUtcTicks, cloud.LastDailyRewardUtcTicks),
                LastFreeShopCoinsUtcTicks = Math.Max(local.LastFreeShopCoinsUtcTicks, cloud.LastFreeShopCoinsUtcTicks),
                LastMatchSetupBonusUtcTicks = Math.Max(local.LastMatchSetupBonusUtcTicks, cloud.LastMatchSetupBonusUtcTicks),

                // Unions so unlocked skins, dice, claimed tiers, and completed transactions are never lost
                OwnedTokens = UnionStrings(local.OwnedTokens, cloud.OwnedTokens),
                OwnedDice = UnionStrings(local.OwnedDice, cloud.OwnedDice),
                RewardRushClaimed = UnionInts(local.RewardRushClaimed, cloud.RewardRushClaimed),
                DailyClaimed = UnionInts(local.DailyClaimed, cloud.DailyClaimed),
                AdProgress = MergeAdProgress(local.AdProgress, cloud.AdProgress),
                CompletedTransactionIds = UnionStringsBounded(primary.CompletedTransactionIds, secondary.CompletedTransactionIds, MaxTransactionIds),
                MatchTransactions = MergeMatchTransactions(primary.MatchTransactions, secondary.MatchTransactions)
            };

            return merged;
        }

        private static List<string> UnionStrings(List<string> a, List<string> b)
        {
            var res = new List<string>();
            var set = new HashSet<string>();
            if (a != null) foreach (var s in a) if (!string.IsNullOrEmpty(s) && set.Add(s)) res.Add(s);
            if (b != null) foreach (var s in b) if (!string.IsNullOrEmpty(s) && set.Add(s)) res.Add(s);
            return res;
        }

        private static List<string> UnionStringsBounded(List<string> primary, List<string> secondary, int limit)
        {
            var merged = UnionStrings(primary, secondary);
            if (merged.Count > limit)
                merged.RemoveRange(0, merged.Count - limit);
            return merged;
        }

        private static List<int> UnionInts(List<int> a, List<int> b)
        {
            var res = new List<int>();
            var set = new HashSet<int>();
            if (a != null) foreach (var v in a) if (set.Add(v)) res.Add(v);
            if (b != null) foreach (var v in b) if (set.Add(v)) res.Add(v);
            res.Sort();
            return res;
        }

        private static List<AdProgressEntry> MergeAdProgress(List<AdProgressEntry> a, List<AdProgressEntry> b)
        {
            var map = new Dictionary<string, int>();
            if (a != null)
                foreach (var e in a)
                    if (!string.IsNullOrEmpty(e.Key))
                        map[e.Key] = map.TryGetValue(e.Key, out int cur) ? Math.Max(cur, e.Count) : e.Count;
            if (b != null)
                foreach (var e in b)
                    if (!string.IsNullOrEmpty(e.Key))
                        map[e.Key] = map.TryGetValue(e.Key, out int cur) ? Math.Max(cur, e.Count) : e.Count;

            var list = new List<AdProgressEntry>(map.Count);
            foreach (var kv in map) list.Add(new AdProgressEntry { Key = kv.Key, Count = kv.Value });
            return list;
        }

        private static List<MatchTransactionRecord> MergeMatchTransactions(List<MatchTransactionRecord> primary, List<MatchTransactionRecord> secondary)
        {
            var map = new Dictionary<string, MatchTransactionRecord>();
            void Ingest(List<MatchTransactionRecord> src)
            {
                if (src == null) return;
                foreach (var tx in src)
                {
                    if (tx == null || string.IsNullOrEmpty(tx.MatchId)) continue;
                    if (!map.TryGetValue(tx.MatchId, out var existing) || tx.Status > existing.Status)
                        map[tx.MatchId] = tx;
                }
            }
            Ingest(secondary);
            Ingest(primary);

            var list = new List<MatchTransactionRecord>(map.Values);
            list.Sort((x, y) => x.CreatedUtcTicks.CompareTo(y.CreatedUtcTicks));
            if (list.Count > 24) list.RemoveRange(0, list.Count - 24);
            return list;
        }

        public async Task RefreshLiveOpsFlagAsync()
        {
            if (!Application.isPlaying) return;
            try
            {
                LiveOpsEnabled = await LiveOps.IsEnabledAsync();
            }
            catch
            {
                LiveOpsEnabled = true;
            }
        }

        public void SetLiveOpsEnabled(bool enabled)
        {
            if (LiveOpsEnabled == enabled) return;
            LiveOpsEnabled = enabled;
            OnStateChanged?.Invoke();
        }

        public async Task SyncToCloudAsync()
        {
            if (!Application.isPlaying || !LiveOpsEnabled) return;
            CloudSyncAttempts++;
            try
            {
                await PlayerSave.SaveAsync(JsonUtility.ToJson(Data));
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[LudoVibe] Cloud save sync skipped: {e.Message}");
            }
        }

        public bool HasTransactionId(string txId) =>
            !string.IsNullOrEmpty(txId) && Data.CompletedTransactionIds != null && Data.CompletedTransactionIds.Contains(txId);

        public bool RecordTransactionId(string txId)
        {
            if (string.IsNullOrEmpty(txId)) return false;
            Data.CompletedTransactionIds ??= new List<string>();
            if (Data.CompletedTransactionIds.Contains(txId)) return false;
            Data.CompletedTransactionIds.Add(txId);
            while (Data.CompletedTransactionIds.Count > MaxTransactionIds)
                Data.CompletedTransactionIds.RemoveAt(0);
            return true;
        }

        public void AddCoins(int delta, string idempotencyTxId = null)
        {
            if (delta < 0) return;
            if (!string.IsNullOrEmpty(idempotencyTxId) && !RecordTransactionId(idempotencyTxId))
                return;
            Data.Coins = Mathf.Max(0, Data.Coins + delta);
            Save();
            OnCoinsChanged?.Invoke(Data.Coins);
        }

        public bool SpendCoins(int cost, string idempotencyTxId = null)
        {
            if (cost < 0 || Data.Coins < cost) return false;
            if (!string.IsNullOrEmpty(idempotencyTxId) && !RecordTransactionId(idempotencyTxId))
                return false;
            Data.Coins -= cost;
            Save();
            OnCoinsChanged?.Invoke(Data.Coins);
            return true;
        }

        public void GrantNoAdsHours(double hours, string idempotencyTxId = null)
        {
            if (hours <= 0) return;
            if (!string.IsNullOrEmpty(idempotencyTxId) && !RecordTransactionId(idempotencyTxId))
                return;
            DateTime baseUtc = Data.NoAdsExpiryUtcTicks > _utcNow().Ticks
                ? new DateTime(Data.NoAdsExpiryUtcTicks, DateTimeKind.Utc)
                : _utcNow();
            Data.NoAdsExpiryUtcTicks = baseUtc.AddHours(hours).Ticks;
            RefreshNoAdsDerivedDays();
            Save();
        }

        public bool CanSpinDailyNow(out TimeSpan remaining)
        {
            if (Data.LastDailySpinUtcTicks <= 0)
            {
                remaining = TimeSpan.Zero;
                return true;
            }
            var elapsed = _utcNow() - new DateTime(Data.LastDailySpinUtcTicks, DateTimeKind.Utc);
            if (elapsed >= DailySpinCooldown)
            {
                remaining = TimeSpan.Zero;
                return true;
            }
            remaining = DailySpinCooldown - elapsed;
            return false;
        }

        public void MarkDailySpinClaimedNow()
        {
            Data.LastDailySpinUtcTicks = _utcNow().Ticks;
            Save();
        }

        /// <summary>
        /// Enforces sequential Day 1..7 progression with real UTC cooldown between daily reward claims.
        /// </summary>
        public int GetNextClaimableDailyDay(out TimeSpan cooldownRemaining)
        {
            cooldownRemaining = TimeSpan.Zero;
            int nextDay = 1;
            for (int d = 1; d <= 7; d++)
            {
                if (!Data.DailyClaimed.Contains(d)) { nextDay = d; break; }
                if (d == 7) return 0; // All 7 days claimed
            }

            if (Data.LastDailyRewardUtcTicks > 0 && Data.DailyClaimed.Count > 0)
            {
                var elapsed = _utcNow() - new DateTime(Data.LastDailyRewardUtcTicks, DateTimeKind.Utc);
                if (elapsed < DailyRewardCooldown)
                {
                    cooldownRemaining = DailyRewardCooldown - elapsed;
                    return -nextDay; // Negative indicates locked by cooldown
                }
            }
            return nextDay;
        }

        public bool TryClaimDailyDay(int day, out string reason)
        {
            reason = null;
            if (day < 1 || day > 7) { reason = "Invalid day."; return false; }
            if (Data.DailyClaimed.Contains(day)) { reason = "Already claimed this day!"; return false; }

            int next = GetNextClaimableDailyDay(out TimeSpan wait);
            if (next < 0)
            {
                reason = $"Next reward ready in {(int)wait.TotalHours}h {wait.Minutes:00}m!";
                return false;
            }
            if (day != next)
            {
                reason = $"Claim Day 0{next} first!";
                return false;
            }

            Data.DailyClaimed.Add(day);
            Data.LastDailyRewardUtcTicks = _utcNow().Ticks;
            Save();
            return true;
        }

        public bool CanClaimFreeShopCoins(out TimeSpan remaining)
        {
            if (Data.LastFreeShopCoinsUtcTicks <= 0)
            {
                remaining = TimeSpan.Zero;
                return true;
            }
            var elapsed = _utcNow() - new DateTime(Data.LastFreeShopCoinsUtcTicks, DateTimeKind.Utc);
            if (elapsed >= FreeShopCoinCooldown)
            {
                remaining = TimeSpan.Zero;
                return true;
            }
            remaining = FreeShopCoinCooldown - elapsed;
            return false;
        }

        public void MarkFreeShopCoinsClaimedNow()
        {
            Data.LastFreeShopCoinsUtcTicks = _utcNow().Ticks;
            Save();
        }

        public bool CanClaimMatchSetupBonus(out TimeSpan remaining)
        {
            if (Data.LastMatchSetupBonusUtcTicks <= 0)
            {
                remaining = TimeSpan.Zero;
                return true;
            }
            var elapsed = _utcNow() - new DateTime(Data.LastMatchSetupBonusUtcTicks, DateTimeKind.Utc);
            if (elapsed >= MatchSetupBonusCooldown)
            {
                remaining = TimeSpan.Zero;
                return true;
            }
            remaining = MatchSetupBonusCooldown - elapsed;
            return false;
        }

        public bool TryConsumeMatchSetupBonus(string verificationToken, int coins, out string reason)
        {
            reason = null;
            if (string.IsNullOrEmpty(verificationToken))
            {
                reason = "Ad verification failed.";
                return false;
            }
            if (!CanClaimMatchSetupBonus(out TimeSpan rem))
            {
                reason = $"Bonus coins ready in {(int)rem.TotalMinutes}m {rem.Seconds:00}s!";
                return false;
            }
            if (!RecordTransactionId($"setup_bonus_{verificationToken}"))
            {
                reason = "Reward already claimed.";
                return false;
            }
            Data.LastMatchSetupBonusUtcTicks = _utcNow().Ticks;
            Data.Coins = Mathf.Max(0, Data.Coins + Mathf.Max(0, coins));
            Save();
            OnCoinsChanged?.Invoke(Data.Coins);
            return true;
        }

        public int GetAdProgress(string key)
        {
            foreach (var entry in Data.AdProgress)
                if (entry.Key == key) return entry.Count;
            return 0;
        }

        public int IncrementAdProgress(string key)
        {
            foreach (var entry in Data.AdProgress)
            {
                if (entry.Key == key)
                {
                    entry.Count++;
                    Save();
                    return entry.Count;
                }
            }
            Data.AdProgress.Add(new AdProgressEntry { Key = key, Count = 1 });
            Save();
            return 1;
        }

        public bool OwnsToken(string id) => Data.OwnedTokens.Contains(id);
        public bool OwnsDice(string id) => Data.OwnedDice.Contains(id);

        public void UnlockAndEquipToken(string id)
        {
            if (!Data.OwnedTokens.Contains(id)) Data.OwnedTokens.Add(id);
            Data.EquippedToken = id;
            Save();
        }

        public void EquipToken(string id)
        {
            if (!Data.OwnedTokens.Contains(id)) return;
            Data.EquippedToken = id;
            Save();
        }

        public void UnlockAndEquipDice(string id)
        {
            if (!Data.OwnedDice.Contains(id)) Data.OwnedDice.Add(id);
            Data.EquippedDice = id;
            Save();
        }

        public void EquipDice(string id)
        {
            if (!Data.OwnedDice.Contains(id)) return;
            Data.EquippedDice = id;
            Save();
        }

        public void SetArenaTheme(ArenaTheme theme)
        {
            Data.ArenaThemeIndex = (int)theme;
            Save();
            OnThemeChanged?.Invoke(theme);
        }

        public void SetBotDifficulty(BotDifficulty difficulty)
        {
            Data.BotDifficultyIndex = (int)difficulty;
            Save();
        }

        public void SetProfile(string name, int avatarIndex)
        {
            string cleaned = string.IsNullOrWhiteSpace(name) ? "SUPER PLAYER" : name.Trim().ToUpperInvariant();
            if (cleaned.Length > 16) cleaned = cleaned.Substring(0, 16);
            Data.PlayerName = cleaned;
            Data.AvatarIndex = Mathf.Clamp(avatarIndex, 0, 3);
            Save();
        }

        public void RecordMatchResult(bool humanWon)
        {
            Data.Matches++;
            if (humanWon) Data.Wins++;
            Save();
        }
    }
}
