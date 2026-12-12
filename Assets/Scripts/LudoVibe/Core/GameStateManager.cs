using System;
using System.Threading.Tasks;
using UnityEngine;

namespace LudoVibe
{
    /// <summary>
    /// Owns persistent player progression, local PlayerPrefs save, and UGS Cloud Save + Remote Config liveops_enabled gating.
    /// </summary>
    public sealed class GameStateManager
    {
        private const string PrefsKey = "ludo_vibe_unity_save_v1";

        public PlayerSaveData Data { get; private set; }
        public bool LiveOpsEnabled { get; private set; } = true;
        public bool CloudReady { get; private set; }

        public event Action OnStateChanged;
        public event Action<int> OnCoinsChanged;
        public event Action<ArenaTheme> OnThemeChanged;

        public GameStateManager()
        {
            LoadLocal();
        }

        public ArenaTheme CurrentArenaTheme =>
            (ArenaTheme)Mathf.Clamp(Data.ArenaThemeIndex, 0, 2);

        public void LoadLocal()
        {
            try
            {
                string json = PlayerPrefs.GetString(PrefsKey, string.Empty);
                if (!string.IsNullOrEmpty(json))
                {
                    Data = JsonUtility.FromJson<PlayerSaveData>(json) ?? new PlayerSaveData();
                }
                else
                {
                    Data = new PlayerSaveData();
                }
            }
            catch
            {
                Data = new PlayerSaveData();
            }

            Sanitize();
        }

        private void Sanitize()
        {
            if (string.IsNullOrWhiteSpace(Data.PlayerName)) Data.PlayerName = "SUPER PLAYER";
            if (Data.OwnedTokens == null || Data.OwnedTokens.Count == 0)
                Data.OwnedTokens = new System.Collections.Generic.List<string> { "pin", "pawn" };
            if (Data.OwnedDice == null || Data.OwnedDice.Count == 0)
                Data.OwnedDice = new System.Collections.Generic.List<string> { "white" };
            if (Data.AdProgress == null)
                Data.AdProgress = new System.Collections.Generic.List<AdProgressEntry>();
            if (Data.RewardRushClaimed == null)
                Data.RewardRushClaimed = new System.Collections.Generic.List<int> { 0 };
            if (Data.DailyClaimed == null)
                Data.DailyClaimed = new System.Collections.Generic.List<int>();
            if (!Data.OwnedTokens.Contains(Data.EquippedToken)) Data.EquippedToken = "pin";
            if (!Data.OwnedDice.Contains(Data.EquippedDice)) Data.EquippedDice = "white";
        }

        public void Save()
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

            if (Application.isPlaying && LiveOpsEnabled && CloudReady)
            {
                _ = SyncToCloudAsync();
            }

            OnStateChanged?.Invoke();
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
                        if (cloud != null && cloud.Matches > Data.Matches)
                        {
                            Data = cloud;
                            Sanitize();
                            PlayerPrefs.SetString(PrefsKey, JsonUtility.ToJson(Data));
                            PlayerPrefs.Save();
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

        public async Task SyncToCloudAsync()
        {
            if (!Application.isPlaying || !LiveOpsEnabled) return;
            try
            {
                await PlayerSave.SaveAsync(JsonUtility.ToJson(Data));
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[LudoVibe] Cloud save sync skipped: {e.Message}");
            }
        }

        public void AddCoins(int delta)
        {
            Data.Coins = Mathf.Max(0, Data.Coins + delta);
            Save();
            OnCoinsChanged?.Invoke(Data.Coins);
        }

        public bool SpendCoins(int cost)
        {
            if (Data.Coins < cost) return false;
            Data.Coins -= cost;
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
