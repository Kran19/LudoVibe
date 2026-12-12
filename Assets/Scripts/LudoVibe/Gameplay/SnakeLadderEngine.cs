using System.Collections.Generic;
using UnityEngine;

namespace LudoVibe
{
    public sealed class SnakePlayerState
    {
        public PlayerColor Color;
        public string Name;
        public bool IsHuman;
        public bool IsBot;
        public int AvatarIndex;
        public int Tile = 1; // 1..100
    }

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

        public bool IsActive { get; private set; }
        public bool IsBusy { get; set; }
        public List<SnakePlayerState> Players { get; } = new List<SnakePlayerState>();
        public int TurnIndex { get; private set; }
        public int DiceValue { get; private set; } = 6;
        public int PotPrize { get; private set; }
        public int LastPlayerCount { get; private set; } = 2;
        public bool LastVsAi { get; private set; } = true;
        public int LastEntryFee { get; private set; } = 250;

        public SnakePlayerState CurrentPlayer =>
            Players.Count > 0 ? Players[TurnIndex % Players.Count] : null;

        public void StartMatch(int playerCount, bool vsAi, int entryFee, string humanName, int humanAvatar)
        {
            LastPlayerCount = Mathf.Clamp(playerCount, 2, 4);
            LastVsAi = vsAi;
            LastEntryFee = entryFee;
            IsActive = true;
            IsBusy = false;
            DiceValue = 6;
            TurnIndex = 0;
            PotPrize = entryFee * LastPlayerCount;

            Players.Clear();
            for (int i = 0; i < LastPlayerCount; i++)
            {
                Players.Add(new SnakePlayerState
                {
                    Color = SeatColors[i],
                    Name = i == 0 ? humanName : (vsAi ? BotNames[i - 1] : $"PLAYER {i + 1}"),
                    IsHuman = i == 0,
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
        }

        public int RollDice(int? forced = null)
        {
            DiceValue = forced.HasValue ? Mathf.Clamp(forced.Value, 1, 6) : UnityEngine.Random.Range(1, 7);
            return DiceValue;
        }

        public void EndTurn(bool bonusTurn)
        {
            if (!bonusTurn && Players.Count > 0)
                TurnIndex = (TurnIndex + 1) % Players.Count;
            IsBusy = false;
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

        public List<MatchRankingEntry> BuildFinalRankings()
        {
            var sorted = new List<SnakePlayerState>(Players);
            sorted.Sort((a, b) => b.Tile.CompareTo(a.Tile));

            var list = new List<MatchRankingEntry>(sorted.Count);
            for (int i = 0; i < sorted.Count; i++)
            {
                list.Add(new MatchRankingEntry
                {
                    Name = sorted[i].Name,
                    Color = sorted[i].Color,
                    IsHuman = sorted[i].IsHuman,
                    Reward = i == 0 ? PotPrize : 0,
                    ProgressPercent = sorted[i].Tile
                });
            }
            return list;
        }
    }
}
