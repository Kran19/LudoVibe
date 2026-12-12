using System;
using System.Collections.Generic;
using UnityEngine;

namespace LudoVibe
{
    public enum PlayerColor
    {
        Red = 0,
        Green = 1,
        Yellow = 2,
        Blue = 3
    }

    public enum ArenaTheme
    {
        RoyalBlue = 0,
        Crimson = 1,
        Emerald = 2
    }

    public enum GameMode
    {
        VsComputer = 0,
        LocalMultiplayer = 1,
        SnakeLadder = 2
    }

    public enum ScreenId
    {
        Lobby = 0,
        Inventory = 1,
        Shop = 2,
        Ludo = 3,
        SnakeLadder = 4
    }

    public enum ModalId
    {
        None = 0,
        MatchSetup,
        RewardRush,
        DailyRewards,
        DiwaliSpecial,
        RenewNoAds,
        FacebookGroup,
        CoinOffer,
        DailySpin,
        ItemPreview,
        Congrats,
        Profile,
        Settings,
        Victory
    }

    public enum GameRunState
    {
        Title = 0,
        Playing = 1,
        Paused = 2,
        Ended = 3
    }

    public enum CardHeaderStyle
    {
        Orange = 0,
        Green = 1,
        Purple = 2
    }

    public sealed class TokenSkinDef
    {
        public string Id;
        public string DisplayName;
        public CardHeaderStyle Header;
        public int AdsRequired;

        public TokenSkinDef(string id, string displayName, CardHeaderStyle header, int adsRequired)
        {
            Id = id;
            DisplayName = displayName;
            Header = header;
            AdsRequired = adsRequired;
        }
    }

    public sealed class DiceSkinDef
    {
        public string Id;
        public string DisplayName;
        public CardHeaderStyle Header;
        public int AdsRequired;

        public DiceSkinDef(string id, string displayName, CardHeaderStyle header, int adsRequired)
        {
            Id = id;
            DisplayName = displayName;
            Header = header;
            AdsRequired = adsRequired;
        }
    }

    [Serializable]
    public sealed class AdProgressEntry
    {
        public string Key;
        public int Count;
    }

    public enum MatchTransactionStatus
    {
        PendingEntry = 0,
        Active = 1,
        SettledWin = 2,
        SettledLoss = 3,
        Refunded = 4,
        Abandoned = 5
    }

    [Serializable]
    public sealed class MatchTransactionRecord
    {
        public string MatchId;
        public string EntryTransactionId;
        public string RewardTransactionId;
        public string DoubleRewardTransactionId;
        public GameMode Mode;
        public int PlayerCount;
        public int EntryFee;
        public int PotPrize;
        public MatchTransactionStatus Status;
        public long CreatedUtcTicks;
        public long SettledUtcTicks;
        public int AwardedCoins;
        public bool IsPractice;
    }

    [Serializable]
    public sealed class PlayerSaveData
    {
        // Schema & optimistic conflict metadata (backward-compatible additions)
        public int SaveSchemaVersion = 2;
        public int SaveRevision = 0;
        public long LastUpdatedUtcTicks = 0;

        // Existing serialized fields (NEVER rename!)
        public string PlayerName = "SUPER PLAYER";
        public int AvatarIndex = 0;
        public int Coins = 5000;
        public int NoAdsDays = 0;
        public int NoAdsAdProgress = 0;
        public string EquippedToken = "pin";
        public string EquippedDice = "white";
        public List<string> OwnedTokens = new List<string> { "pin", "pawn" };
        public List<string> OwnedDice = new List<string> { "white" };
        public List<AdProgressEntry> AdProgress = new List<AdProgressEntry>();
        public int RewardRushUnlocked = 1;
        public List<int> RewardRushClaimed = new List<int> { 0 };
        public List<int> DailyClaimed = new List<int>();
        public bool FbClaimed = false;
        public bool SoundOn = true;
        public float MusicVolume = 0.55f;
        public float SfxVolume = 0.85f;
        public int ArenaThemeIndex = 0;
        public int Wins = 0;
        public int Matches = 0;

        // Real UTC timers & idempotency ledger
        public long NoAdsExpiryUtcTicks = 0;
        public long LastDailySpinUtcTicks = 0;
        public long LastDailyRewardUtcTicks = 0;
        public long LastFreeShopCoinsUtcTicks = 0;
        public long LastMatchSetupBonusUtcTicks = 0;
        public int BotDifficultyIndex = (int)BotDifficulty.Hard;
        public List<string> CompletedTransactionIds = new List<string>();
        public List<MatchTransactionRecord> MatchTransactions = new List<MatchTransactionRecord>();
    }

    public sealed class MatchSetupConfig
    {
        public GameMode Mode = GameMode.VsComputer;
        public int PlayerCount = 2;
        public PlayerColor HumanColor = PlayerColor.Red;
        public int FeeIndex = 2;
        public int SkinOffset = 0;

        /// <summary>Free Practice: 0 entry fee, no pot, no coin rewards, and no win/match stats.</summary>
        public bool IsPractice;

        public int EntryFee => IsPractice ? 0 : GameCatalog.EntryFees[Mathf.Clamp(FeeIndex, 0, GameCatalog.EntryFees.Length - 1)];
    }

    public sealed class MatchRankingEntry
    {
        public string Name;
        public PlayerColor Color;
        public bool IsHuman;
        public bool IsLocalOwner;
        public int Reward;
        public float ProgressPercent;
    }

    public static class GameCatalog
    {
        public static readonly int[] EntryFees = { 100, 250, 500, 1000, 2500, 5000 };
        public static int MinimumEntryFee => EntryFees[0];

        public static readonly (int Coins, int AdsNeeded)[] RewardRushTiers =
        {
            (200, 1),
            (1200, 1),
            (1800, 2),
            (2500, 3)
        };

        public static readonly int[] DailyRewardAmounts = { 500, 700, 1000, 1200, 1500, 2000 };

        public static readonly (int Coins, Color SliceColor)[] SpinWheelPrizes =
        {
            (500,  Palette.Hex("#FF3853")),
            (100,  Palette.Hex("#177DFC")),
            (1000, Palette.Hex("#FFB400")),
            (250,  Palette.Hex("#14C92E")),
            (2000, Palette.Hex("#9B2BF2")),
            (200,  Palette.Hex("#FF6B1A")),
            (5000, Palette.Hex("#E81726")),
            (750,  Palette.Hex("#00A8E8"))
        };

        public static readonly TokenSkinDef[] TokenSkins =
        {
            new TokenSkinDef("pin",      "Classic Pin",    CardHeaderStyle.Orange, 0),
            new TokenSkinDef("pawn",     "Royal Pawn",     CardHeaderStyle.Green,  0),
            new TokenSkinDef("doll",     "Matryoshka",     CardHeaderStyle.Orange, 5),
            new TokenSkinDef("cat",      "Lucky Cat",      CardHeaderStyle.Green,  5),
            new TokenSkinDef("heart",    "Candy Heart",    CardHeaderStyle.Purple, 5),
            new TokenSkinDef("bear",     "Teddy Bear",     CardHeaderStyle.Orange, 5),
            new TokenSkinDef("balloon",  "Hot Balloon",    CardHeaderStyle.Orange, 5),
            new TokenSkinDef("soccer",   "Goal Ball",      CardHeaderStyle.Orange, 5),
            new TokenSkinDef("lollipop", "Swirl Pop",      CardHeaderStyle.Orange, 5),
            new TokenSkinDef("crown",    "King Medallion", CardHeaderStyle.Green,  5),
            new TokenSkinDef("lantern",  "Lamp Pawn",      CardHeaderStyle.Purple, 5),
            new TokenSkinDef("diya",     "Dia Pawn",       CardHeaderStyle.Orange, 5),
            new TokenSkinDef("flag_in",  "India Coin",     CardHeaderStyle.Orange, 5),
            new TokenSkinDef("flag_ae",  "UAE Coin",       CardHeaderStyle.Green,  5),
            new TokenSkinDef("flag_pk",  "Pakistan Coin",  CardHeaderStyle.Green,  5),
            new TokenSkinDef("flag_sa",  "Saudi Coin",     CardHeaderStyle.Green,  5),
            new TokenSkinDef("flag_bd",  "Bengal Coin",    CardHeaderStyle.Purple, 5),
            new TokenSkinDef("flag_qa",  "Qatar Coin",     CardHeaderStyle.Purple, 5)
        };

        public static readonly DiceSkinDef[] DiceSkins =
        {
            new DiceSkinDef("white",  "Classic White", CardHeaderStyle.Orange, 0),
            new DiceSkinDef("star",   "Golden Star",   CardHeaderStyle.Green,  5),
            new DiceSkinDef("ruby",   "Crimson Gold",  CardHeaderStyle.Purple, 5),
            new DiceSkinDef("citrus", "Citrus Lime",   CardHeaderStyle.Orange, 5),
            new DiceSkinDef("diwali", "Diwali Dice",   CardHeaderStyle.Purple, 5)
        };

        public static TokenSkinDef FindToken(string id)
        {
            foreach (var s in TokenSkins)
                if (s.Id == id) return s;
            return TokenSkins[0];
        }

        public static DiceSkinDef FindDice(string id)
        {
            foreach (var d in DiceSkins)
                if (d.Id == id) return d;
            return DiceSkins[0];
        }
    }
}
