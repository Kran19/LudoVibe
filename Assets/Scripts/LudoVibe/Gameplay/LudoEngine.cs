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

    [Serializable]
    public sealed class LudoPlayerState
    {
        public PlayerColor Color;
        public string Name;
        public bool IsBot;
        public bool IsHuman;
        public bool IsLocalOwner;
        public int AvatarIndex;
        // -1 = in yard, 0..50 = outer track, 51..55 = home lane, 56 = finished
        public int[] Tokens = { -1, -1, -1, -1 };

        public int FinishedCount
        {
            get
            {
                int c = 0;
                for (int i = 0; i < 4; i++) if (Tokens[i] == 56) c++;
                return c;
            }
        }

        public int MaxTokenProgress
        {
            get
            {
                int m = -1;
                for (int i = 0; i < 4; i++) if (Tokens[i] > m) m = Tokens[i];
                return m;
            }
        }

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

        public LudoPlayerState Clone()
        {
            return new LudoPlayerState
            {
                Color = Color,
                Name = Name,
                IsBot = IsBot,
                IsHuman = IsHuman,
                IsLocalOwner = IsLocalOwner,
                AvatarIndex = AvatarIndex,
                Tokens = new[] { Tokens[0], Tokens[1], Tokens[2], Tokens[3] }
            };
        }
    }

    public struct CapturedTokenInfo
    {
        public PlayerColor Color;
        public int TokenIndex;
        public int CapturedFromProgress;
        public Vector2 CapturedFromGridCoord;
        public Vector2 YardGridCoord;
    }

    public struct LudoRollResult
    {
        public bool Valid;
        public string RejectionReason;
        public PlayerColor ActorColor;
        public int DiceValue;
        public int SixStreak;
        public bool ThreeSixesForfeited;
        public bool BonusRollOnUnplayableSix;
        public bool TurnAdvanced;
        public List<int> EligibleTokens;
        public int TurnNumber;
        public int StateVersion;
    }

    public struct LudoMoveResult
    {
        public bool Valid;
        public string RejectionReason;
        public PlayerColor ActorColor;
        public int TokenIndex;
        public int StartProgress;
        public int EndProgress;
        public List<int> StepProgressPath;
        public List<Vector2> StepGridCoords;
        public bool FinishedToken;
        public bool WonMatch;
        public bool LandedSafe;
        public bool CapturedOpponent;
        public bool BonusTurn;
        public bool TurnAdvanced;
        public int NextTurnIndex;
        public Vector2 BoardNormalizedPos;
        public List<CapturedTokenInfo> CapturedTokens;
        public int TurnNumber;
        public int StateVersion;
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

    [Serializable]
    public sealed class LudoMatchSnapshot
    {
        public string MatchId;
        public GameMode Mode;
        public int PlayerCount;
        public PlayerColor HumanColor;
        public int FeeIndex;
        public bool IsPractice;
        public int PotPrize;
        public bool IsActive;
        public LudoPhase Phase;
        public int TurnIndex;
        public int DiceValue;
        public int SixStreak;
        public int TurnNumber;
        public int StateVersion;
        public BotDifficulty BotDifficulty;
        public LudoRuleSet RuleSet;
        public List<LudoPlayerState> Players = new List<LudoPlayerState>();
    }

    /// <summary>
    /// Pure C# 15x15 Ludo game engine with atomic roll/move resolution, configurable LudoRuleSet
    /// (3-sixes penalty, unplayable-6 policy, same-color blockades), multi-tier Bot AI, and deterministic snapshots.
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

        // Home yard dot positions in (row, col) grid space matching exact 88x88 dots inside WhiteBox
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

        public string MatchId { get; private set; } = string.Empty;
        public bool IsActive { get; private set; }
        public LudoPhase Phase { get; set; } = LudoPhase.Roll;
        public List<LudoPlayerState> Players { get; } = new List<LudoPlayerState>();
        public int TurnIndex { get; private set; }
        public int DiceValue { get; private set; } = 6;
        public int SixStreak { get; private set; }
        public int PotPrize { get; private set; }
        public int TurnNumber { get; private set; }
        public int StateVersion { get; private set; }
        public MatchSetupConfig LastConfig { get; private set; }
        public LudoRuleSet RuleSet { get; private set; } = LudoRuleSet.ClassicDefault;
        public BotDifficulty BotDifficulty { get; set; } = BotDifficulty.Hard;

        private System.Random _rng;

        public LudoPlayerState CurrentPlayer =>
            Players.Count > 0 ? Players[TurnIndex % Players.Count] : null;

        public static int ToOuterIndex(PlayerColor color, int progress) =>
            (StartOffset[color] + progress) % 52;

        public void SetDeterministicSeed(int seed) => _rng = new System.Random(seed);

        public void StartMatch(
            MatchSetupConfig cfg,
            string humanName,
            int humanAvatarIdx,
            LudoRuleSet ruleSet = null,
            string matchId = null,
            BotDifficulty? difficulty = null)
        {
            RuleSet = (ruleSet ?? LudoRuleSet.ClassicDefault).Clone();
            if (difficulty.HasValue) BotDifficulty = difficulty.Value;

            LastConfig = new MatchSetupConfig
            {
                Mode = cfg.Mode,
                PlayerCount = Mathf.Clamp(cfg.PlayerCount, 2, 4),
                HumanColor = cfg.HumanColor,
                FeeIndex = cfg.FeeIndex,
                SkinOffset = cfg.SkinOffset,
                IsPractice = cfg.IsPractice
            };

            MatchId = string.IsNullOrEmpty(matchId) ? Guid.NewGuid().ToString("N") : matchId;
            IsActive = true;
            Phase = LudoPhase.Roll;
            DiceValue = 6;
            SixStreak = 0;
            TurnIndex = 0;
            TurnNumber = 1;
            StateVersion = 1;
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

            bool isLocalMulti = LastConfig.Mode == GameMode.LocalMultiplayer;
            int preDeploy = Mathf.Clamp(RuleSet.PreDeployedTokens, 0, 4);

            for (int i = 0; i < chosen.Count; i++)
            {
                var col = chosen[i];
                var tokens = new[] { -1, -1, -1, -1 };
                for (int k = 0; k < preDeploy; k++) tokens[k] = 0;

                Players.Add(new LudoPlayerState
                {
                    Color = col,
                    Name = i == 0 ? humanName : (isLocalMulti ? $"PLAYER {i + 1}" : BotNames[col]),
                    IsBot = LastConfig.Mode == GameMode.VsComputer && i > 0,
                    IsHuman = isLocalMulti || i == 0,
                    IsLocalOwner = i == 0,
                    AvatarIndex = i == 0 ? humanAvatarIdx : SeatAvatars[col],
                    Tokens = tokens
                });
            }
        }

        public void Stop()
        {
            IsActive = false;
            Phase = LudoPhase.Over;
            StateVersion++;
        }

        public LudoPlayerState FindPlayer(PlayerColor color)
        {
            for (int i = 0; i < Players.Count; i++)
                if (Players[i].Color == color) return Players[i];
            return null;
        }

        public int CountOpponentsAtOuterIndex(PlayerColor mover, int outerIdx)
        {
            int count = 0;
            for (int i = 0; i < Players.Count; i++)
            {
                var op = Players[i];
                if (op.Color == mover) continue;
                for (int j = 0; j < 4; j++)
                {
                    int prog = op.Tokens[j];
                    if (prog >= 0 && prog <= 50 && ToOuterIndex(op.Color, prog) == outerIdx)
                        count++;
                }
            }
            return count;
        }

        /// <summary>
        /// True when RuleSet.EnableSameColorBlockades is active and 2+ tokens of the SAME opponent color
        /// occupy a non-safe outer cell.
        /// </summary>
        public bool IsBlockedByOpponent(PlayerColor mover, int outerIdx)
        {
            if (!RuleSet.EnableSameColorBlockades) return false;
            if (SafeOuterIndices.Contains(outerIdx)) return false;

            for (int i = 0; i < Players.Count; i++)
            {
                var op = Players[i];
                if (op.Color == mover) continue;
                int stacked = 0;
                for (int j = 0; j < 4; j++)
                {
                    int prog = op.Tokens[j];
                    if (prog >= 0 && prog <= 50 && ToOuterIndex(op.Color, prog) == outerIdx)
                        stacked++;
                }
                if (stacked >= 2) return true;
            }
            return false;
        }

        private bool IsMovePathBlocked(PlayerColor color, int curProg, int roll)
        {
            if (!RuleSet.EnableSameColorBlockades) return false;
            if (curProg == -1)
            {
                // Start cell (prog 0) is always safe so never blocked
                return false;
            }
            for (int step = 1; step <= roll; step++)
            {
                int nextProg = curProg + step;
                if (nextProg >= 0 && nextProg <= 50)
                {
                    int outIdx = ToOuterIndex(color, nextProg);
                    if (IsBlockedByOpponent(color, outIdx))
                        return true;
                }
            }
            return false;
        }

        /// <summary>
        /// Atomic server/engine dice roll &amp; phase transition. Validates state, enforces 3-sixes forfeiture
        /// before movement, computes legal tokens, and updates TurnIndex/Phase deterministically.
        /// </summary>
        public LudoRollResult ExecuteRoll(int? forcedValue = null)
        {
            var cur = CurrentPlayer;
            if (!IsActive || cur == null)
                return new LudoRollResult { Valid = false, RejectionReason = "Match is not active." };
            if (Phase != LudoPhase.Roll)
                return new LudoRollResult { Valid = false, RejectionReason = $"Cannot roll during phase {Phase}." };

            int rolled = RollDice(forcedValue);
            StateVersion++;

            // 1. Check 3-consecutive-sixes penalty BEFORE any 3rd-roll token movement
            if (RuleSet.ThreeSixesForfeitsTurn && SixStreak >= RuleSet.MaxConsecutiveSixes)
            {
                SixStreak = 0;
                TurnIndex = (TurnIndex + 1) % Players.Count;
                TurnNumber++;
                Phase = LudoPhase.Roll;
                StateVersion++;
                return new LudoRollResult
                {
                    Valid = true,
                    ActorColor = cur.Color,
                    DiceValue = rolled,
                    SixStreak = 0,
                    ThreeSixesForfeited = true,
                    TurnAdvanced = true,
                    EligibleTokens = new List<int>(0),
                    TurnNumber = TurnNumber,
                    StateVersion = StateVersion
                };
            }

            // 2. Compute legal tokens
            var eligible = GetEligibleTokens(cur, rolled);
            if (eligible.Count == 0)
            {
                if (rolled == 6 && RuleSet.GrantBonusRollOnUnplayableSix)
                {
                    Phase = LudoPhase.Roll;
                    StateVersion++;
                    return new LudoRollResult
                    {
                        Valid = true,
                        ActorColor = cur.Color,
                        DiceValue = rolled,
                        SixStreak = SixStreak,
                        BonusRollOnUnplayableSix = true,
                        TurnAdvanced = false,
                        EligibleTokens = eligible,
                        TurnNumber = TurnNumber,
                        StateVersion = StateVersion
                    };
                }

                SixStreak = 0;
                TurnIndex = (TurnIndex + 1) % Players.Count;
                TurnNumber++;
                Phase = LudoPhase.Roll;
                StateVersion++;
                return new LudoRollResult
                {
                    Valid = true,
                    ActorColor = cur.Color,
                    DiceValue = rolled,
                    SixStreak = 0,
                    TurnAdvanced = true,
                    EligibleTokens = eligible,
                    TurnNumber = TurnNumber,
                    StateVersion = StateVersion
                };
            }

            // 3. Valid playable roll -> await token pick
            Phase = LudoPhase.PickToken;
            StateVersion++;
            return new LudoRollResult
            {
                Valid = true,
                ActorColor = cur.Color,
                DiceValue = rolled,
                SixStreak = SixStreak,
                TurnAdvanced = false,
                EligibleTokens = eligible,
                TurnNumber = TurnNumber,
                StateVersion = StateVersion
            };
        }

        /// <summary>
        /// Atomic server/engine token move: validates legality, computes the complete step path, applies final
        /// token progress + captures + win condition + next phase/turn immediately so visuals can never corrupt state.
        /// </summary>
        public LudoMoveResult ExecuteMove(int tokenIndex)
        {
            var cur = CurrentPlayer;
            if (!IsActive || cur == null)
                return new LudoMoveResult { Valid = false, RejectionReason = "Match is not active." };
            if (Phase != LudoPhase.PickToken)
                return new LudoMoveResult { Valid = false, RejectionReason = $"Cannot move during phase {Phase}." };
            if (tokenIndex < 0 || tokenIndex >= 4)
                return new LudoMoveResult { Valid = false, RejectionReason = $"Invalid token index {tokenIndex}." };

            var eligible = GetEligibleTokens(cur, DiceValue);
            if (!eligible.Contains(tokenIndex))
                return new LudoMoveResult { Valid = false, RejectionReason = $"Token {tokenIndex} is not eligible for roll {DiceValue}." };

            int startProg = cur.Tokens[tokenIndex];
            int stepCount = startProg == -1 ? 1 : DiceValue;
            var stepProgress = new List<int>(stepCount);
            var stepCoords = new List<Vector2>(stepCount);

            int prog = startProg;
            for (int s = 0; s < stepCount; s++)
            {
                prog = prog == -1 ? 0 : prog + 1;
                stepProgress.Add(prog);
                stepCoords.Add(GetTokenGridCoord(cur.Color, prog, tokenIndex));
            }

            // Commit logical destination atomically
            cur.Tokens[tokenIndex] = prog;

            Vector2 finalRc = GetTokenGridCoord(cur.Color, prog, tokenIndex);
            var result = new LudoMoveResult
            {
                Valid = true,
                ActorColor = cur.Color,
                TokenIndex = tokenIndex,
                StartProgress = startProg,
                EndProgress = prog,
                StepProgressPath = stepProgress,
                StepGridCoords = stepCoords,
                BonusTurn = RuleSet.BonusTurnOnSix && DiceValue == 6,
                BoardNormalizedPos = new Vector2(finalRc.y / 15f, 1f - finalRc.x / 15f),
                CapturedTokens = new List<CapturedTokenInfo>()
            };

            if (prog == 56)
            {
                result.FinishedToken = true;
                if (RuleSet.BonusTurnOnFinish) result.BonusTurn = true;
                if (cur.AllFinished)
                {
                    result.WonMatch = true;
                    result.BonusTurn = false;
                    IsActive = false;
                    Phase = LudoPhase.Over;
                }
            }
            else if (prog >= 0 && prog <= 50)
            {
                int outIdx = ToOuterIndex(cur.Color, prog);
                if (SafeOuterIndices.Contains(outIdx))
                {
                    result.LandedSafe = true;
                }
                else
                {
                    for (int i = 0; i < Players.Count; i++)
                    {
                        var op = Players[i];
                        if (op.Color == cur.Color) continue;
                        for (int j = 0; j < 4; j++)
                        {
                            int opProg = op.Tokens[j];
                            if (opProg >= 0 && opProg <= 50 && ToOuterIndex(op.Color, opProg) == outIdx)
                            {
                                Vector2 fromRc = GetTokenGridCoord(op.Color, opProg, j);
                                op.Tokens[j] = -1;
                                result.CapturedOpponent = true;
                                if (RuleSet.BonusTurnOnCapture) result.BonusTurn = true;
                                result.CapturedTokens.Add(new CapturedTokenInfo
                                {
                                    Color = op.Color,
                                    TokenIndex = j,
                                    CapturedFromProgress = opProg,
                                    CapturedFromGridCoord = fromRc,
                                    YardGridCoord = YardSlots[op.Color][j]
                                });
                            }
                        }
                    }
                }
            }

            if (!result.WonMatch)
            {
                if (result.BonusTurn)
                {
                    Phase = LudoPhase.Roll;
                    result.TurnAdvanced = false;
                    result.NextTurnIndex = TurnIndex;
                }
                else
                {
                    SixStreak = 0;
                    TurnIndex = (TurnIndex + 1) % Players.Count;
                    TurnNumber++;
                    Phase = LudoPhase.Roll;
                    result.TurnAdvanced = true;
                    result.NextTurnIndex = TurnIndex;
                }
            }
            else
            {
                result.NextTurnIndex = TurnIndex;
            }

            StateVersion++;
            result.TurnNumber = TurnNumber;
            result.StateVersion = StateVersion;
            return result;
        }

        // Legacy step-wise helpers kept for compatibility with existing scripts/tests
        public int RollDice(int? forcedValue = null)
        {
            DiceValue = forcedValue.HasValue
                ? Mathf.Clamp(forcedValue.Value, 1, 6)
                : (_rng != null ? _rng.Next(1, 7) : UnityEngine.Random.Range(1, 7));

            if (DiceValue == 6) SixStreak++;
            else SixStreak = 0;
            return DiceValue;
        }

        public bool CheckThreeSixesAndReset()
        {
            if (RuleSet.ThreeSixesForfeitsTurn && SixStreak >= RuleSet.MaxConsecutiveSixes)
            {
                SixStreak = 0;
                return true;
            }
            return false;
        }

        public List<int> GetEligibleTokens(LudoPlayerState player, int roll)
        {
            var result = new List<int>(4);
            if (player == null || roll < 1 || roll > 6) return result;
            for (int i = 0; i < 4; i++)
            {
                int prog = player.Tokens[i];
                if (prog == -1)
                {
                    if (!RuleSet.RequireSixToExitYard || roll == 6)
                        result.Add(i);
                }
                else if (prog >= 0 && prog < 56)
                {
                    bool fits = RuleSet.ExactFinishRequired ? (prog + roll <= 56) : true;
                    if (fits && !IsMovePathBlocked(player.Color, prog, roll))
                        result.Add(i);
                }
            }
            return result;
        }

        public int ChooseBotToken(LudoPlayerState bot, List<int> eligible, int roll)
        {
            if (eligible == null || eligible.Count == 0 || bot == null) return -1;
            return LudoBotAiFactory.Get(BotDifficulty).ChooseToken(this, bot, eligible, roll, _rng);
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
                BonusTurn = RuleSet.BonusTurnOnSix && DiceValue == 6,
                BoardNormalizedPos = new Vector2(rc.y / 15f, 1f - rc.x / 15f)
            };

            if (prog == 56)
            {
                res.FinishedToken = true;
                if (RuleSet.BonusTurnOnFinish) res.BonusTurn = true;
                if (player.AllFinished)
                {
                    res.WonMatch = true;
                    IsActive = false;
                    Phase = LudoPhase.Over;
                }
            }
            else if (prog >= 0 && prog <= 50)
            {
                int outIdx = ToOuterIndex(player.Color, prog);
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
                            if (opProg >= 0 && opProg <= 50 && ToOuterIndex(op.Color, opProg) == outIdx)
                            {
                                op.Tokens[j] = -1;
                                res.CapturedOpponent = true;
                                if (RuleSet.BonusTurnOnCapture) res.BonusTurn = true;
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
            TurnNumber++;
            Phase = LudoPhase.Roll;
            StateVersion++;
        }

        /// <summary>
        /// Returns (row, col) in 0..15 continuous coordinates (row 0 = top, col 0 = left).
        /// </summary>
        public static Vector2 GetTokenGridCoord(PlayerColor color, int progress, int slotIndex)
        {
            if (progress == -1) return YardSlots[color][slotIndex];
            if (progress >= 0 && progress <= 50)
            {
                int idx = ToOuterIndex(color, progress);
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

        /// <summary>
        /// Deterministic ranking with tie-breaking: Winner -> Finished count -> Completion% -> Furthest token -> Seat order.
        /// </summary>
        public List<MatchRankingEntry> BuildFinalRankings(LudoPlayerState winner)
        {
            var indexed = new List<(LudoPlayerState Player, int SeatIdx)>(Players.Count);
            for (int i = 0; i < Players.Count; i++)
                indexed.Add((Players[i], i));

            indexed.Sort((a, b) =>
            {
                if (a.Player == winner && b.Player != winner) return -1;
                if (b.Player == winner && a.Player != winner) return 1;
                int cmpFin = b.Player.FinishedCount.CompareTo(a.Player.FinishedCount);
                if (cmpFin != 0) return cmpFin;
                int cmpPct = b.Player.CompletionPercent.CompareTo(a.Player.CompletionPercent);
                if (cmpPct != 0) return cmpPct;
                int cmpMax = b.Player.MaxTokenProgress.CompareTo(a.Player.MaxTokenProgress);
                if (cmpMax != 0) return cmpMax;
                return a.SeatIdx.CompareTo(b.SeatIdx);
            });

            var result = new List<MatchRankingEntry>(indexed.Count);
            for (int i = 0; i < indexed.Count; i++)
            {
                var p = indexed[i].Player;
                result.Add(new MatchRankingEntry
                {
                    Name = p.Name,
                    Color = p.Color,
                    IsHuman = p.IsHuman,
                    IsLocalOwner = p.IsLocalOwner,
                    Reward = i == 0 ? PotPrize : 0,
                    ProgressPercent = p.CompletionPercent
                });
            }
            return result;
        }

        public LudoMatchSnapshot ExportSnapshot()
        {
            var snap = new LudoMatchSnapshot
            {
                MatchId = MatchId,
                Mode = LastConfig != null ? LastConfig.Mode : GameMode.VsComputer,
                PlayerCount = Players.Count,
                HumanColor = LastConfig != null ? LastConfig.HumanColor : PlayerColor.Red,
                FeeIndex = LastConfig != null ? LastConfig.FeeIndex : 0,
                IsPractice = LastConfig != null && LastConfig.IsPractice,
                PotPrize = PotPrize,
                IsActive = IsActive,
                Phase = Phase,
                TurnIndex = TurnIndex,
                DiceValue = DiceValue,
                SixStreak = SixStreak,
                TurnNumber = TurnNumber,
                StateVersion = StateVersion,
                BotDifficulty = BotDifficulty,
                RuleSet = RuleSet.Clone(),
                Players = new List<LudoPlayerState>(Players.Count)
            };
            for (int i = 0; i < Players.Count; i++)
                snap.Players.Add(Players[i].Clone());
            return snap;
        }

        public bool ApplySnapshot(LudoMatchSnapshot snap)
        {
            if (snap == null || snap.Players == null || snap.Players.Count < 2) return false;
            MatchId = snap.MatchId ?? string.Empty;
            RuleSet = (snap.RuleSet ?? LudoRuleSet.ClassicDefault).Clone();
            BotDifficulty = snap.BotDifficulty;
            LastConfig = new MatchSetupConfig
            {
                Mode = snap.Mode,
                PlayerCount = Mathf.Clamp(snap.PlayerCount, 2, 4),
                HumanColor = snap.HumanColor,
                FeeIndex = snap.FeeIndex,
                IsPractice = snap.IsPractice
            };
            PotPrize = snap.PotPrize;
            IsActive = snap.IsActive;
            Phase = snap.Phase;
            TurnIndex = Mathf.Clamp(snap.TurnIndex, 0, snap.Players.Count - 1);
            DiceValue = Mathf.Clamp(snap.DiceValue, 1, 6);
            SixStreak = Mathf.Max(0, snap.SixStreak);
            TurnNumber = Mathf.Max(1, snap.TurnNumber);
            StateVersion = Mathf.Max(1, snap.StateVersion);

            Players.Clear();
            for (int i = 0; i < snap.Players.Count; i++)
                Players.Add(snap.Players[i].Clone());
            return true;
        }
    }
}
