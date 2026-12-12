using System;
using System.Collections.Generic;
using UnityEngine;

namespace LudoVibe
{
    public enum BotDifficulty
    {
        Easy = 0,
        Medium = 1,
        Hard = 2
    }

    [Serializable]
    public sealed class LudoRuleSet
    {
        public string Name = "Classic";
        public int MaxConsecutiveSixes = 3;
        public bool ThreeSixesForfeitsTurn = true;
        public bool RequireSixToExitYard = true;
        public bool ExactFinishRequired = true;
        public bool BonusTurnOnSix = true;
        public bool BonusTurnOnCapture = true;
        public bool BonusTurnOnFinish = true;
        public bool GrantBonusRollOnUnplayableSix = false;
        public bool EnableSameColorBlockades = false;
        public int PreDeployedTokens = 0;

        public LudoRuleSet Clone()
        {
            return new LudoRuleSet
            {
                Name = Name,
                MaxConsecutiveSixes = MaxConsecutiveSixes,
                ThreeSixesForfeitsTurn = ThreeSixesForfeitsTurn,
                RequireSixToExitYard = RequireSixToExitYard,
                ExactFinishRequired = ExactFinishRequired,
                BonusTurnOnSix = BonusTurnOnSix,
                BonusTurnOnCapture = BonusTurnOnCapture,
                BonusTurnOnFinish = BonusTurnOnFinish,
                GrantBonusRollOnUnplayableSix = GrantBonusRollOnUnplayableSix,
                EnableSameColorBlockades = EnableSameColorBlockades,
                PreDeployedTokens = PreDeployedTokens
            };
        }

        public static LudoRuleSet ClassicDefault => new LudoRuleSet();

        public static LudoRuleSet QuickMode => new LudoRuleSet
        {
            Name = "Quick",
            PreDeployedTokens = 1
        };

        public static LudoRuleSet BlockadePro => new LudoRuleSet
        {
            Name = "BlockadePro",
            EnableSameColorBlockades = true
        };
    }

    [Serializable]
    public struct SnakeLadderTransition
    {
        public int FromTile;
        public int ToTile;

        public SnakeLadderTransition(int fromTile, int toTile)
        {
            FromTile = fromTile;
            ToTile = toTile;
        }

        public bool IsLadder => ToTile > FromTile;
        public bool IsSnake => ToTile < FromTile;
    }

    [Serializable]
    public sealed class SnakeLadderRuleSet
    {
        public string Name = "Classic100";
        public int BoardSize = 100;
        public bool ExactFinishRequired = true;
        public bool BonusTurnOnSix = true;
        public int MaxConsecutiveSixes = 3; // 0 = unlimited
        public List<SnakeLadderTransition> Ladders = new List<SnakeLadderTransition>();
        public List<SnakeLadderTransition> Snakes = new List<SnakeLadderTransition>();

        public static SnakeLadderRuleSet CreateDefault()
        {
            return new SnakeLadderRuleSet
            {
                Name = "Classic100",
                BoardSize = 100,
                ExactFinishRequired = true,
                BonusTurnOnSix = true,
                MaxConsecutiveSixes = 3,
                Ladders = new List<SnakeLadderTransition>
                {
                    new(5, 14), new(9, 31), new(20, 42), new(28, 84),
                    new(40, 59), new(63, 81), new(71, 91)
                },
                Snakes = new List<SnakeLadderTransition>
                {
                    new(97, 78), new(95, 56), new(88, 74), new(62, 19),
                    new(54, 34), new(36, 16), new(25, 17)
                }
            };
        }

        public SnakeLadderRuleSet Clone()
        {
            return new SnakeLadderRuleSet
            {
                Name = Name,
                BoardSize = BoardSize,
                ExactFinishRequired = ExactFinishRequired,
                BonusTurnOnSix = BonusTurnOnSix,
                MaxConsecutiveSixes = MaxConsecutiveSixes,
                Ladders = new List<SnakeLadderTransition>(Ladders),
                Snakes = new List<SnakeLadderTransition>(Snakes)
            };
        }

        public bool TryGetLadder(int fromTile, out int toTile)
        {
            if (Ladders != null)
            {
                for (int i = 0; i < Ladders.Count; i++)
                {
                    if (Ladders[i].FromTile == fromTile)
                    {
                        toTile = Ladders[i].ToTile;
                        return true;
                    }
                }
            }
            toTile = 0;
            return false;
        }

        public bool TryGetSnake(int fromTile, out int toTile)
        {
            if (Snakes != null)
            {
                for (int i = 0; i < Snakes.Count; i++)
                {
                    if (Snakes[i].FromTile == fromTile)
                    {
                        toTile = Snakes[i].ToTile;
                        return true;
                    }
                }
            }
            toTile = 0;
            return false;
        }
    }

    public readonly struct RuleValidationReport
    {
        public readonly bool IsValid;
        public readonly List<string> Errors;

        public RuleValidationReport(List<string> errors)
        {
            Errors = errors ?? new List<string>();
            IsValid = Errors.Count == 0;
        }
    }

    /// <summary>
    /// Validates static board geometry, rule invariants, and ruleset configurations for Ludo and Snake &amp; Ladder.
    /// </summary>
    public static class GameRuleValidator
    {
        public static RuleValidationReport ValidateLudoBoardGeometry()
        {
            var errors = new List<string>();

            if (LudoEngine.OuterTrack.Length != 52)
                errors.Add($"OuterTrack must have 52 cells, got {LudoEngine.OuterTrack.Length}.");

            var seen = new HashSet<Vector2Int>();
            for (int i = 0; i < LudoEngine.OuterTrack.Length; i++)
            {
                var c = LudoEngine.OuterTrack[i];
                if (c.x < 0 || c.x > 14 || c.y < 0 || c.y > 14)
                    errors.Add($"OuterTrack[{i}] out of 15x15 bounds: {c}");
                if (!seen.Add(c))
                    errors.Add($"OuterTrack[{i}] duplicates cell {c}");

                var next = LudoEngine.OuterTrack[(i + 1) % LudoEngine.OuterTrack.Length];
                int manhattan = Mathf.Abs(next.x - c.x) + Mathf.Abs(next.y - c.y);
                // Corner turns around the 3x3 center box step diagonally (Manhattan == 2 with |dx|==1 && |dy|==1)
                bool validStep = manhattan == 1 || (Mathf.Abs(next.x - c.x) == 1 && Mathf.Abs(next.y - c.y) == 1);
                if (!validStep)
                    errors.Add($"OuterTrack[{i}] {c} -> [{(i + 1) % 52}] {next} is not adjacent.");
            }

            foreach (int safeIdx in LudoEngine.SafeOuterIndices)
            {
                if (safeIdx < 0 || safeIdx >= LudoEngine.OuterTrack.Length)
                    errors.Add($"SafeOuterIndex out of range: {safeIdx}");
            }

            foreach (PlayerColor color in Enum.GetValues(typeof(PlayerColor)))
            {
                if (!LudoEngine.StartOffset.TryGetValue(color, out int startOff) || startOff < 0 || startOff >= 52)
                {
                    errors.Add($"Invalid StartOffset for {color}.");
                    continue;
                }
                if (!LudoEngine.SafeOuterIndices.Contains(startOff))
                    errors.Add($"StartOffset {startOff} for {color} is not in SafeOuterIndices.");

                if (!LudoEngine.HomeLanes.TryGetValue(color, out var lane) || lane.Length != 5)
                {
                    errors.Add($"HomeLane for {color} must have 5 cells.");
                    continue;
                }

                // Verify outer track progress 50 connects 1-step orthogonally to HomeLane[0]
                var entryCell = LudoEngine.OuterTrack[(startOff + 50) % 52];
                int dEntry = Mathf.Abs(lane[0].x - entryCell.x) + Mathf.Abs(lane[0].y - entryCell.y);
                if (dEntry != 1)
                    errors.Add($"Color {color} entry cell {entryCell} does not connect orthogonally to HomeLane[0] {lane[0]}.");

                for (int k = 0; k < lane.Length - 1; k++)
                {
                    int dLane = Mathf.Abs(lane[k + 1].x - lane[k].x) + Mathf.Abs(lane[k + 1].y - lane[k].y);
                    if (dLane != 1)
                        errors.Add($"Color {color} HomeLane[{k}]->{k + 1} is not contiguous.");
                }

                if (!LudoEngine.YardSlots.TryGetValue(color, out var yard) || yard.Length != 4)
                    errors.Add($"YardSlots for {color} must have 4 slots.");
            }

            return new RuleValidationReport(errors);
        }

        public static RuleValidationReport ValidateLudoRuleSet(LudoRuleSet rules)
        {
            var errors = new List<string>();
            if (rules == null)
            {
                errors.Add("LudoRuleSet is null.");
                return new RuleValidationReport(errors);
            }
            if (rules.ThreeSixesForfeitsTurn && rules.MaxConsecutiveSixes < 2)
                errors.Add($"MaxConsecutiveSixes must be >= 2 when ThreeSixesForfeitsTurn is enabled (got {rules.MaxConsecutiveSixes}).");
            if (rules.PreDeployedTokens < 0 || rules.PreDeployedTokens > 4)
                errors.Add($"PreDeployedTokens must be in 0..4 (got {rules.PreDeployedTokens}).");
            return new RuleValidationReport(errors);
        }

        public static RuleValidationReport ValidateSnakeRuleSet(SnakeLadderRuleSet rules)
        {
            var errors = new List<string>();
            if (rules == null)
            {
                errors.Add("SnakeLadderRuleSet is null.");
                return new RuleValidationReport(errors);
            }
            if (rules.BoardSize < 10)
                errors.Add($"BoardSize must be >= 10 (got {rules.BoardSize}).");
            if (rules.MaxConsecutiveSixes < 0)
                errors.Add($"MaxConsecutiveSixes cannot be negative (got {rules.MaxConsecutiveSixes}).");

            var starts = new HashSet<int>();
            var ends = new HashSet<int>();

            if (rules.Ladders != null)
            {
                foreach (var l in rules.Ladders)
                {
                    if (l.FromTile <= 1 || l.FromTile >= rules.BoardSize)
                        errors.Add($"Ladder start out of bounds: {l.FromTile}");
                    if (l.ToTile <= l.FromTile || l.ToTile > rules.BoardSize)
                        errors.Add($"Ladder {l.FromTile}->{l.ToTile} must ascend within 2..{rules.BoardSize}.");
                    if (!starts.Add(l.FromTile))
                        errors.Add($"Duplicate transition start on tile {l.FromTile}.");
                    ends.Add(l.ToTile);
                }
            }

            if (rules.Snakes != null)
            {
                foreach (var s in rules.Snakes)
                {
                    if (s.FromTile <= 1 || s.FromTile >= rules.BoardSize)
                        errors.Add($"Snake head out of bounds: {s.FromTile}");
                    if (s.ToTile >= s.FromTile || s.ToTile < 1)
                        errors.Add($"Snake {s.FromTile}->{s.ToTile} must descend within 1..{rules.BoardSize - 1}.");
                    if (!starts.Add(s.FromTile))
                        errors.Add($"Duplicate transition start on tile {s.FromTile}.");
                    ends.Add(s.ToTile);
                }
            }

            // Ensure no chained warps or cycles (an end tile should not also be a transition start)
            foreach (int end in ends)
            {
                if (starts.Contains(end))
                    errors.Add($"Chained transition detected: tile {end} is both a destination and a start.");
            }

            return new RuleValidationReport(errors);
        }
    }
}
