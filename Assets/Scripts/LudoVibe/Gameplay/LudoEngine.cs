using System;
using System.Collections.Generic;
using UnityEngine;

namespace LudoVibe
{
    public enum LudoPhase
    {
        Roll,
        PickToken,
        Animating,
        Over
    }

    public sealed class LudoPlayerState
    {
        public PlayerColor Color;
        public string Name;
        public bool IsBot;
        public bool IsHuman;
        public int AvatarIndex;
        // -1 = in yard, 0..50 = outer track, 51..55 = home lane, 56 = finished
        public int[] Tokens = { -1, -1, -1, -1 };

        public float CompletionPercent
        {
            get
            {
                int total = 0;
                for (int i = 0; i < 4; i++) total += Mathf.Max(0, Tokens[i]);
                return (total / (4f * 56f)) * 100f;
            }
        }

        public bool AllFinished => Tokens[0] == 56 && Tokens[1] == 56 && Tokens[2] == 56 && Tokens[3] == 56;
    }

    public struct LudoLandingResult
    {
        public bool FinishedToken;
        public bool WonMatch;
        public bool LandedSafe;
        public bool CapturedOpponent;
        public bool BonusTurn;
        public Vector2 BoardNormalizedPos;
        public List<(PlayerColor Color, int TokenIndex)> CapturedTokens;
    }

    /// <summary>
    /// Pure C# 15x15 Ludo game engine matching ludo.html rules, track layout, safe tiles, and smart bot heuristic.
    /// </summary>
    public sealed class LudoEngine
    {
        // 52 outer clockwise (row, col) cells starting at Green start (6,1) = index 0
        public static readonly Vector2Int[] OuterTrack =
        {
            new(6,1), new(6,2), new(6,3), new(6,4), new(6,5),
            new(5,6), new(4,6), new(3,6), new(2,6), new(1,6), new(0,6),
            new(0,7), new(0,8),
            new(1,8), new(2,8), new(3,8), new(4,8), new(5,8),
            new(6,9), new(6,10), new(6,11), new(6,12), new(6,13), new(6,14),
            new(7,14), new(8,14),
            new(8,13), new(8,12), new(8,11), new(8,10), new(8,9),
            new(9,8), new(10,8), new(11,8), new(12,8), new(13,8), new(14,8),
            new(14,7), new(14,6),
            new(13,6), new(12,6), new(11,6), new(10,6), new(9,6),
            new(8,5), new(8,4), new(8,3), new(8,2), new(8,1), new(8,0),
            new(7,0), new(6,0)
        };

        public static readonly HashSet<int> SafeOuterIndices = new HashSet<int> { 0, 8, 13, 21, 26, 34, 39, 47 };

        public static readonly Dictionary<PlayerColor, Vector2Int[]> HomeLanes = new Dictionary<PlayerColor, Vector2Int[]>
        {
            { PlayerColor.Green,  new Vector2Int[] { new(7,1),  new(7,2),  new(7,3),  new(7,4),  new(7,5)  } },
            { PlayerColor.Yellow, new Vector2Int[] { new(1,7),  new(2,7),  new(3,7),  new(4,7),  new(5,7)  } },
            { PlayerColor.Blue,   new Vector2Int[] { new(7,13), new(7,12), new(7,11), new(7,10), new(7,9)  } },
            { PlayerColor.Red,    new Vector2Int[] { new(13,7), new(12,7), new(11,7), new(10,7), new(9,7)  } }
        };

        public static readonly Dictionary<PlayerColor, int> StartOffset = new Dictionary<PlayerColor, int>
        {
            { PlayerColor.Green, 0 },
            { PlayerColor.Yellow, 13 },
            { PlayerColor.Blue, 26 },
            { PlayerColor.Red, 39 }
        };

        // Center 3x3 Finish box spans rows 6..9 and cols 6..9 (exact center = 7.5, 7.5)
        public static readonly Dictionary<PlayerColor, Vector2> FinishPositions = new Dictionary<PlayerColor, Vector2>
        {
            { PlayerColor.Green,  new Vector2(7.50f, 6.52f) },
            { PlayerColor.Yellow, new Vector2(6.52f, 7.50f) },
            { PlayerColor.Blue,   new Vector2(7.50f, 8.48f) },
            { PlayerColor.Red,    new Vector2(8.48f, 7.50f) }
        };

        // Home yard dot positions in (row, col) grid space matching exact 88x88 dots inside WhiteBox (offset -2px down -> +0.03 row)
        public static readonly Dictionary<PlayerColor, Vector2[]> YardSlots = new Dictionary<PlayerColor, Vector2[]>
        {
            { PlayerColor.Green,  new Vector2[] { new(2.0925f,2.0625f),  new(2.0925f,3.9375f),  new(3.9675f,2.0625f),  new(3.9675f,3.9375f)  } },
            { PlayerColor.Yellow, new Vector2[] { new(2.0925f,11.0625f), new(2.0925f,12.9375f), new(3.9675f,11.0625f), new(3.9675f,12.9375f) } },
            { PlayerColor.Red,    new Vector2[] { new(11.0925f,2.0625f), new(11.0925f,3.9375f), new(12.9675f,2.0625f), new(12.9675f,3.9375f) } },
            { PlayerColor.Blue,   new Vector2[] { new(11.0925f,11.0625f),new(11.0925f,12.9375f),new(12.9675f,11.0625f),new(12.9675f,12.9375f) } }
        };

        public static readonly Dictionary<PlayerColor, string> BotNames = new Dictionary<PlayerColor, string>
        {
            { PlayerColor.Green,  "Badshahx100" },
            { PlayerColor.Yellow, "Aditya_K7" },
            { PlayerColor.Blue,   "Rohan_112" },
            { PlayerColor.Red,    "GolGappaGirl" }
        };

        public static readonly Dictionary<PlayerColor, int> SeatAvatars = new Dictionary<PlayerColor, int>
        {
            { PlayerColor.Red, 0 },
            { PlayerColor.Green, 1 },
            { PlayerColor.Yellow, 2 },
            { PlayerColor.Blue, 3 }
        };

        public bool IsActive { get; private set; }
        public LudoPhase Phase { get; set; } = LudoPhase.Roll;
        public List<LudoPlayerState> Players { get; } = new List<LudoPlayerState>();
        public int TurnIndex { get; private set; }
        public int DiceValue { get; private set; } = 6;
        public int SixStreak { get; private set; }
        public int PotPrize { get; private set; }
        public MatchSetupConfig LastConfig { get; private set; }

        public LudoPlayerState CurrentPlayer =>
            Players.Count > 0 ? Players[TurnIndex % Players.Count] : null;

        public void StartMatch(MatchSetupConfig cfg, string humanName, int humanAvatarIdx)
        {
            LastConfig = new MatchSetupConfig
            {
                Mode = cfg.Mode,
                PlayerCount = Mathf.Clamp(cfg.PlayerCount, 2, 4),
                HumanColor = cfg.HumanColor,
                FeeIndex = cfg.FeeIndex,
                SkinOffset = cfg.SkinOffset
            };

            IsActive = true;
            Phase = LudoPhase.Roll;
            DiceValue = 6;
            SixStreak = 0;
            TurnIndex = 0;
            PotPrize = LastConfig.EntryFee * LastConfig.PlayerCount;

            Players.Clear();
            PlayerColor[] cw = { PlayerColor.Red, PlayerColor.Green, PlayerColor.Yellow, PlayerColor.Blue };
            int hi = Array.IndexOf(cw, LastConfig.HumanColor);
            if (hi < 0) hi = 0;

            var chosen = new List<PlayerColor>();
            if (LastConfig.PlayerCount == 2)
            {
                chosen.Add(cw[hi]);
                chosen.Add(cw[(hi + 2) % 4]);
            }
            else
            {
                for (int i = 0; i < LastConfig.PlayerCount; i++)
                    chosen.Add(cw[(hi + i) % 4]);
            }

            for (int i = 0; i < chosen.Count; i++)
            {
                var col = chosen[i];
                Players.Add(new LudoPlayerState
                {
                    Color = col,
                    Name = i == 0 ? humanName : (LastConfig.Mode == GameMode.LocalMultiplayer ? $"PLAYER {i + 1}" : BotNames[col]),
                    IsBot = LastConfig.Mode == GameMode.VsComputer && i > 0,
                    IsHuman = i == 0,
                    AvatarIndex = i == 0 ? humanAvatarIdx : SeatAvatars[col]
                });
            }
        }

        public void Stop()
        {
            IsActive = false;
            Phase = LudoPhase.Over;
        }

        public LudoPlayerState FindPlayer(PlayerColor color)
        {
            foreach (var p in Players)
                if (p.Color == color) return p;
            return null;
        }

        public int RollDice(int? forcedValue = null)
        {
            DiceValue = forcedValue.HasValue
                ? Mathf.Clamp(forcedValue.Value, 1, 6)
                : UnityEngine.Random.Range(1, 7);

            if (DiceValue == 6) SixStreak++;
            else SixStreak = 0;
            return DiceValue;
        }

        public bool CheckThreeSixesAndReset()
        {
            if (SixStreak >= 3)
            {
                SixStreak = 0;
                return true;
            }
            return false;
        }

        public List<int> GetEligibleTokens(LudoPlayerState player, int roll)
        {
            var result = new List<int>(4);
            if (player == null) return result;
            for (int i = 0; i < 4; i++)
            {
                int prog = player.Tokens[i];
                if (prog == -1 && roll == 6) result.Add(i);
                else if (prog >= 0 && prog + roll <= 56) result.Add(i);
            }
            return result;
        }

        public int ChooseBotToken(LudoPlayerState bot, List<int> eligible, int roll)
        {
            int best = eligible[0];
            int bestScore = int.MinValue;

            foreach (int ti in eligible)
            {
                int cur = bot.Tokens[ti];
                int next = cur == -1 ? 0 : cur + roll;
                int score = next;
                if (next == 56) score += 200;
                if (cur == -1) score += 85;

                if (next >= 0 && next <= 50)
                {
                    int outIdx = (StartOffset[bot.Color] + next) % 52;
                    if (SafeOuterIndices.Contains(outIdx))
                    {
                        score += 60;
                    }
                    else
                    {
                        foreach (var op in Players)
                        {
                            if (op.Color == bot.Color) continue;
                            for (int j = 0; j < 4; j++)
                            {
                                int opProg = op.Tokens[j];
                                if (opProg >= 0 && opProg <= 50 && ((StartOffset[op.Color] + opProg) % 52) == outIdx)
                                    score += 160;
                            }
                        }
                    }
                }

                if (score > bestScore)
                {
                    bestScore = score;
                    best = ti;
                }
            }

            return best;
        }

        public int StepTokenOnce(LudoPlayerState player, int tokenIndex)
        {
            player.Tokens[tokenIndex] = player.Tokens[tokenIndex] == -1 ? 0 : player.Tokens[tokenIndex] + 1;
            return player.Tokens[tokenIndex];
        }

        public LudoLandingResult ResolveLanding(LudoPlayerState player, int tokenIndex)
        {
            int prog = player.Tokens[tokenIndex];
            Vector2 rc = GetTokenGridCoord(player.Color, prog, tokenIndex);
            var res = new LudoLandingResult
            {
                BonusTurn = DiceValue == 6,
                BoardNormalizedPos = new Vector2(rc.y / 15f, 1f - rc.x / 15f)
            };

            if (prog == 56)
            {
                res.FinishedToken = true;
                res.BonusTurn = true;
                if (player.AllFinished)
                {
                    res.WonMatch = true;
                    IsActive = false;
                    Phase = LudoPhase.Over;
                }
            }
            else if (prog >= 0 && prog <= 50)
            {
                int outIdx = (StartOffset[player.Color] + prog) % 52;
                if (SafeOuterIndices.Contains(outIdx))
                {
                    res.LandedSafe = true;
                }
                else
                {
                    foreach (var op in Players)
                    {
                        if (op.Color == player.Color) continue;
                        for (int j = 0; j < 4; j++)
                        {
                            int opProg = op.Tokens[j];
                            if (opProg >= 0 && opProg <= 50 && ((StartOffset[op.Color] + opProg) % 52) == outIdx)
                            {
                                op.Tokens[j] = -1;
                                res.CapturedOpponent = true;
                                res.BonusTurn = true;
                                res.CapturedTokens ??= new List<(PlayerColor, int)>();
                                res.CapturedTokens.Add((op.Color, j));
                            }
                        }
                    }
                }
            }

            return res;
        }

        public void AdvanceTurn()
        {
            if (Players.Count == 0) return;
            SixStreak = 0;
            TurnIndex = (TurnIndex + 1) % Players.Count;
            Phase = LudoPhase.Roll;
        }

        /// <summary>
        /// Returns (row, col) in 0..15 continuous coordinates (row 0 = top, col 0 = left).
        /// </summary>
        public static Vector2 GetTokenGridCoord(PlayerColor color, int progress, int slotIndex)
        {
            if (progress == -1) return YardSlots[color][slotIndex];
            if (progress >= 0 && progress <= 50)
            {
                int idx = (StartOffset[color] + progress) % 52;
                var cell = OuterTrack[idx];
                return new Vector2(cell.x + 0.5f, cell.y + 0.5f);
            }
            if (progress >= 51 && progress <= 55)
            {
                var cell = HomeLanes[color][progress - 51];
                return new Vector2(cell.x + 0.5f, cell.y + 0.5f);
            }
            return FinishPositions[color];
        }

        public List<MatchRankingEntry> BuildFinalRankings(LudoPlayerState winner)
        {
            var sorted = new List<LudoPlayerState>(Players);
            sorted.Sort((a, b) =>
            {
                if (a == winner) return -1;
                if (b == winner) return 1;
                return b.CompletionPercent.CompareTo(a.CompletionPercent);
            });

            var result = new List<MatchRankingEntry>(sorted.Count);
            for (int i = 0; i < sorted.Count; i++)
            {
                result.Add(new MatchRankingEntry
                {
                    Name = sorted[i].Name,
                    Color = sorted[i].Color,
                    IsHuman = sorted[i].IsHuman,
                    Reward = i == 0 ? PotPrize : 0,
                    ProgressPercent = sorted[i].CompletionPercent
                });
            }
            return result;
        }
    }
}
