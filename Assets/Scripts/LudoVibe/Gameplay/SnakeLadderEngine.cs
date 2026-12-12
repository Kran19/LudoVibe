using System;
using System.Collections.Generic;
using UnityEngine;

namespace LudoVibe
{
    [Serializable]
    public sealed class SnakePlayerState
    {
        public PlayerColor Color;
        public string Name;
        public bool IsHuman;
        public bool IsLocalOwner;
        public bool IsBot;
        public int AvatarIndex;
        public int Tile = 1; // 1..100

        public SnakePlayerState Clone()
        {
            return new SnakePlayerState
            {
                Color = Color,
                Name = Name,
                IsHuman = IsHuman,
                IsLocalOwner = IsLocalOwner,
                IsBot = IsBot,
                AvatarIndex = AvatarIndex,
                Tile = Tile
            };
        }
    }

    public struct SnakeTurnResult
    {
        public bool Valid;
        public string RejectionReason;
        public int PlayerIndex;
        public PlayerColor ActorColor;
        public int DiceValue;
        public int StartTile;
        public int LandedTile;
        public int FinalTile;
        public List<int> StepTiles;
        public bool OvershotFinish;
        public bool ThreeSixesForfeited;
        public bool HitLadder;
        public bool HitSnake;
        public int WarpFromTile;
        public int WarpToTile;
        public bool WonMatch;
        public bool BonusTurn;
        public int NextTurnIndex;
        public int TurnNumber;
        public int StateVersion;
    }

    [Serializable]
    public sealed class SnakeMatchSnapshot
    {
        public string MatchId;
        public bool IsActive;
        public int TurnIndex;
        public int DiceValue;
        public int SixStreak;
        public int PotPrize;
        public int LastPlayerCount;
        public bool LastVsAi;
        public int LastEntryFee;
        public PlayerColor LastHumanColor;
        public bool LastIsPractice;
        public int TurnNumber;
        public int StateVersion;
        public SnakeLadderRuleSet RuleSet;
        public List<SnakePlayerState> Players = new List<SnakePlayerState>();
    }

    /// <summary>
    /// Pure C# 10x10 Snake &amp; Ladder engine backed by configurable SnakeLadderRuleSet, atomic turn resolution,
    /// deterministic rankings, and snapshot export/import for match recovery and online sync.
    /// </summary>
    public sealed class SnakeLadderEngine
    {
        public static readonly Dictionary<int, int> Ladders = new Dictionary<int, int>
        {
            { 5, 14 }, { 9, 31 }, { 20, 42 }, { 28, 84 }, { 40, 59 }, { 63, 81 }, { 71, 91 }
        };

        public static readonly Dictionary<int, int> Snakes = new Dictionary<int, int>
        {
            { 97, 78 }, { 95, 56 }, { 88, 74 }, { 62, 19 }, { 54, 34 }, { 36, 16 }, { 25, 17 }
        };

        public static readonly PlayerColor[] SeatColors =
            { PlayerColor.Red, PlayerColor.Blue, PlayerColor.Yellow, PlayerColor.Green };

        private static readonly string[] BotNames = { "Badshahx100", "Aditya_K7", "Rohan_112" };

        public string MatchId { get; private set; } = string.Empty;
        public bool IsActive { get; private set; }
        public bool IsBusy { get; set; }
        public List<SnakePlayerState> Players { get; } = new List<SnakePlayerState>();
        public int TurnIndex { get; private set; }
        public int DiceValue { get; private set; } = 6;
        public int SixStreak { get; private set; }
        public int PotPrize { get; private set; }
        public int LastPlayerCount { get; private set; } = 2;
        public bool LastVsAi { get; private set; } = true;
        public int LastEntryFee { get; private set; } = 250;
        public PlayerColor LastHumanColor { get; private set; } = PlayerColor.Red;
        public bool LastIsPractice { get; private set; }
        public int TurnNumber { get; private set; }
        public int StateVersion { get; private set; }
        public SnakeLadderRuleSet RuleSet { get; private set; } = SnakeLadderRuleSet.CreateDefault();

        private System.Random _rng;

        public SnakePlayerState CurrentPlayer =>
            Players.Count > 0 ? Players[TurnIndex % Players.Count] : null;

        public void SetDeterministicSeed(int seed) => _rng = new System.Random(seed);

        public void StartMatch(
            int playerCount,
            bool vsAi,
            int entryFee,
            string humanName,
            int humanAvatar,
            PlayerColor humanColor = PlayerColor.Red,
            SnakeLadderRuleSet ruleSet = null,
            string matchId = null,
            bool isPractice = false)
        {
            RuleSet = (ruleSet ?? SnakeLadderRuleSet.CreateDefault()).Clone();
            MatchId = string.IsNullOrEmpty(matchId) ? Guid.NewGuid().ToString("N") : matchId;
            LastPlayerCount = Mathf.Clamp(playerCount, 2, 4);
            LastVsAi = vsAi;
            LastIsPractice = isPractice;
            if (isPractice) entryFee = 0; // Practice never has a fee or a pot
            LastEntryFee = entryFee;
            LastHumanColor = humanColor;
            IsActive = true;
            IsBusy = false;
            DiceValue = 6;
            SixStreak = 0;
            TurnIndex = 0;
            TurnNumber = 1;
            StateVersion = 1;
            PotPrize = entryFee * LastPlayerCount;

            // Place chosen humanColor in Seat 0, followed by remaining colors in canonical order
            var orderedColors = new List<PlayerColor>(4) { humanColor };
            for (int i = 0; i < SeatColors.Length; i++)
                if (SeatColors[i] != humanColor) orderedColors.Add(SeatColors[i]);

            Players.Clear();
            for (int i = 0; i < LastPlayerCount; i++)
            {
                Players.Add(new SnakePlayerState
                {
                    Color = orderedColors[i],
                    Name = i == 0 ? humanName : (vsAi ? BotNames[i - 1] : $"PLAYER {i + 1}"),
                    IsHuman = !vsAi || i == 0,
                    IsLocalOwner = i == 0,
                    IsBot = vsAi && i > 0,
                    AvatarIndex = i == 0 ? humanAvatar : i,
                    Tile = 1
                });
            }
        }

        public void Stop()
        {
            IsActive = false;
            IsBusy = false;
            StateVersion++;
        }

        public int RollDice(int? forced = null)
        {
            DiceValue = forced.HasValue
                ? Mathf.Clamp(forced.Value, 1, 6)
                : (_rng != null ? _rng.Next(1, 7) : UnityEngine.Random.Range(1, 7));
            return DiceValue;
        }

        /// <summary>
        /// Atomic turn execution: validates active state, rolls 1..6, enforces optional 3-sixes &amp; exact-100 finish,
        /// resolves at most ONE ladder OR snake warp, commits FinalTile immediately, and advances turn cleanly.
        /// </summary>
        public SnakeTurnResult ExecuteRollAndResolve(int? forcedValue = null)
        {
            var p = CurrentPlayer;
            if (!IsActive || p == null)
                return new SnakeTurnResult { Valid = false, RejectionReason = "Snake & Ladder match is not active." };

            int pIdx = TurnIndex % Players.Count;
            int rolled = RollDice(forcedValue);
            int startTile = p.Tile;
            int boardMax = Mathf.Max(10, RuleSet.BoardSize);

            if (rolled == 6) SixStreak++;
            else SixStreak = 0;

            var res = new SnakeTurnResult
            {
                Valid = true,
                PlayerIndex = pIdx,
                ActorColor = p.Color,
                DiceValue = rolled,
                StartTile = startTile,
                LandedTile = startTile,
                FinalTile = startTile,
                StepTiles = new List<int>(6)
            };

            // 1. Optional three-consecutive-sixes forfeiture
            if (RuleSet.MaxConsecutiveSixes > 0 && SixStreak >= RuleSet.MaxConsecutiveSixes)
            {
                SixStreak = 0;
                res.ThreeSixesForfeited = true;
                TurnIndex = (TurnIndex + 1) % Players.Count;
                TurnNumber++;
                StateVersion++;
                res.NextTurnIndex = TurnIndex;
                res.TurnNumber = TurnNumber;
                res.StateVersion = StateVersion;
                return res;
            }

            // 2. Exact finish check (never overshoot BoardSize)
            int targetTile = startTile + rolled;
            if (targetTile > boardMax)
            {
                if (RuleSet.ExactFinishRequired)
                {
                    res.OvershotFinish = true;
                    SixStreak = 0;
                    TurnIndex = (TurnIndex + 1) % Players.Count;
                    TurnNumber++;
                    StateVersion++;
                    res.NextTurnIndex = TurnIndex;
                    res.TurnNumber = TurnNumber;
                    res.StateVersion = StateVersion;
                    return res;
                }
                targetTile = boardMax;
            }

            // 3. Build step-by-step path
            for (int t = startTile + 1; t <= targetTile; t++)
                res.StepTiles.Add(t);
            res.LandedTile = targetTile;

            // 4. Resolve mutually exclusive single Ladder OR Snake warp (never executes twice)
            int finalTile = targetTile;
            if (RuleSet.TryGetLadder(targetTile, out int ladderDest))
            {
                res.HitLadder = true;
                res.WarpFromTile = targetTile;
                res.WarpToTile = ladderDest;
                finalTile = ladderDest;
            }
            else if (RuleSet.TryGetSnake(targetTile, out int snakeDest))
            {
                res.HitSnake = true;
                res.WarpFromTile = targetTile;
                res.WarpToTile = snakeDest;
                finalTile = snakeDest;
            }

            // 5. Commit logical tile atomically BEFORE visual animation runs
            p.Tile = finalTile;
            res.FinalTile = finalTile;

            // 6. Victory or Turn Advancement
            if (finalTile >= boardMax)
            {
                res.WonMatch = true;
                res.BonusTurn = false;
                IsActive = false;
                IsBusy = false;
                res.NextTurnIndex = pIdx;
            }
            else if (RuleSet.BonusTurnOnSix && rolled == 6)
            {
                res.BonusTurn = true;
                res.NextTurnIndex = pIdx;
            }
            else
            {
                SixStreak = 0;
                TurnIndex = (TurnIndex + 1) % Players.Count;
                TurnNumber++;
                res.NextTurnIndex = TurnIndex;
            }

            StateVersion++;
            res.TurnNumber = TurnNumber;
            res.StateVersion = StateVersion;
            return res;
        }

        public void EndTurn(bool bonusTurn)
        {
            if (!bonusTurn && Players.Count > 0)
            {
                SixStreak = 0;
                TurnIndex = (TurnIndex + 1) % Players.Count;
                TurnNumber++;
            }
            IsBusy = false;
            StateVersion++;
        }

        /// <summary>
        /// Converts tile 1..100 to (row 0..9 top-to-bottom, col 0..9 left-to-right).
        /// </summary>
        public static Vector2Int TileToRowCol(int tile)
        {
            int idx = Mathf.Clamp(tile, 1, 100) - 1;
            int rowFromBottom = idx / 10;
            int row = 9 - rowFromBottom;
            int col = (rowFromBottom % 2 == 0) ? (idx % 10) : (9 - (idx % 10));
            return new Vector2Int(row, col);
        }

        public static Vector2 TileToNormalizedCenter(int tile)
        {
            var rc = TileToRowCol(tile);
            // x: 0 left -> 1 right, y: 0 bottom -> 1 top
            return new Vector2((rc.y + 0.5f) / 10f, 1f - (rc.x + 0.5f) / 10f);
        }

        /// <summary>
        /// Deterministic ranking: Tile desc -> Original seat order asc.
        /// </summary>
        public List<MatchRankingEntry> BuildFinalRankings()
        {
            var indexed = new List<(SnakePlayerState Player, int SeatIdx)>(Players.Count);
            for (int i = 0; i < Players.Count; i++)
                indexed.Add((Players[i], i));

            indexed.Sort((a, b) =>
            {
                int cmp = b.Player.Tile.CompareTo(a.Player.Tile);
                return cmp != 0 ? cmp : a.SeatIdx.CompareTo(b.SeatIdx);
            });

            var list = new List<MatchRankingEntry>(indexed.Count);
            for (int i = 0; i < indexed.Count; i++)
            {
                var p = indexed[i].Player;
                list.Add(new MatchRankingEntry
                {
                    Name = p.Name,
                    Color = p.Color,
                    IsHuman = p.IsHuman,
                    IsLocalOwner = p.IsLocalOwner,
                    Reward = i == 0 ? PotPrize : 0,
                    ProgressPercent = p.Tile
                });
            }
            return list;
        }

        public SnakeMatchSnapshot ExportSnapshot()
        {
            var snap = new SnakeMatchSnapshot
            {
                MatchId = MatchId,
                IsActive = IsActive,
                TurnIndex = TurnIndex,
                DiceValue = DiceValue,
                SixStreak = SixStreak,
                PotPrize = PotPrize,
                LastPlayerCount = LastPlayerCount,
                LastVsAi = LastVsAi,
                LastEntryFee = LastEntryFee,
                LastHumanColor = LastHumanColor,
                LastIsPractice = LastIsPractice,
                TurnNumber = TurnNumber,
                StateVersion = StateVersion,
                RuleSet = RuleSet.Clone(),
                Players = new List<SnakePlayerState>(Players.Count)
            };
            for (int i = 0; i < Players.Count; i++)
                snap.Players.Add(Players[i].Clone());
            return snap;
        }

        public bool ApplySnapshot(SnakeMatchSnapshot snap)
        {
            if (snap == null || snap.Players == null || snap.Players.Count < 2) return false;
            MatchId = snap.MatchId ?? string.Empty;
            RuleSet = (snap.RuleSet ?? SnakeLadderRuleSet.CreateDefault()).Clone();
            IsActive = snap.IsActive;
            IsBusy = false;
            TurnIndex = Mathf.Clamp(snap.TurnIndex, 0, snap.Players.Count - 1);
            DiceValue = Mathf.Clamp(snap.DiceValue, 1, 6);
            SixStreak = Mathf.Max(0, snap.SixStreak);
            PotPrize = snap.PotPrize;
            LastPlayerCount = Mathf.Clamp(snap.LastPlayerCount, 2, 4);
            LastVsAi = snap.LastVsAi;
            LastEntryFee = snap.LastEntryFee;
            LastHumanColor = snap.LastHumanColor;
            LastIsPractice = snap.LastIsPractice;
            TurnNumber = Mathf.Max(1, snap.TurnNumber);
            StateVersion = Mathf.Max(1, snap.StateVersion);

            Players.Clear();
            for (int i = 0; i < snap.Players.Count; i++)
                Players.Add(snap.Players[i].Clone());
            return true;
        }
    }
}
