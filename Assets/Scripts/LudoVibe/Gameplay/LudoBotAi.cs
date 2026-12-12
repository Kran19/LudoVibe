using System;
using System.Collections.Generic;
using UnityEngine;

namespace LudoVibe
{
    public interface ILudoAiStrategy
    {
        BotDifficulty Difficulty { get; }
        int ChooseToken(LudoEngine engine, LudoPlayerState bot, IReadOnlyList<int> eligible, int roll, System.Random rng = null);
    }

    public static class LudoBotAiFactory
    {
        private static readonly EasyLudoAiStrategy Easy = new EasyLudoAiStrategy();
        private static readonly MediumLudoAiStrategy Medium = new MediumLudoAiStrategy();
        private static readonly HardLudoAiStrategy Hard = new HardLudoAiStrategy();

        public static ILudoAiStrategy Get(BotDifficulty difficulty)
        {
            return difficulty switch
            {
                BotDifficulty.Easy => Easy,
                BotDifficulty.Hard => Hard,
                _ => Medium
            };
        }
    }

    /// <summary>
    /// Easy Bot: mostly casual/random legal choices with light awareness of finishes and yard exits.
    /// </summary>
    public sealed class EasyLudoAiStrategy : ILudoAiStrategy
    {
        public BotDifficulty Difficulty => BotDifficulty.Easy;

        public int ChooseToken(LudoEngine engine, LudoPlayerState bot, IReadOnlyList<int> eligible, int roll, System.Random rng = null)
        {
            if (eligible == null || eligible.Count == 0 || bot == null) return -1;
            if (eligible.Count == 1) return eligible[0];

            // 65% pure random legal move; 35% pick highest progress / finish / yard deploy
            double rollPick = rng != null ? rng.NextDouble() : UnityEngine.Random.value;
            if (rollPick < 0.65)
            {
                int idx = rng != null ? rng.Next(eligible.Count) : UnityEngine.Random.Range(0, eligible.Count);
                return eligible[idx];
            }

            int best = eligible[0];
            int bestScore = int.MinValue;
            for (int i = 0; i < eligible.Count; i++)
            {
                int ti = eligible[i];
                int cur = bot.Tokens[ti];
                int next = cur == -1 ? 0 : cur + roll;
                int score = next + (next == 56 ? 60 : 0) + (cur == -1 ? 25 : 0);
                if (score > bestScore) { bestScore = score; best = ti; }
            }
            return best;
        }
    }

    /// <summary>
    /// Medium Bot: prioritizes finishes, captures, safe squares, home lane entry, yard exits, and forward progress.
    /// </summary>
    public sealed class MediumLudoAiStrategy : ILudoAiStrategy
    {
        public BotDifficulty Difficulty => BotDifficulty.Medium;

        public int ChooseToken(LudoEngine engine, LudoPlayerState bot, IReadOnlyList<int> eligible, int roll, System.Random rng = null)
        {
            if (eligible == null || eligible.Count == 0 || bot == null || engine == null) return -1;
            if (eligible.Count == 1) return eligible[0];

            int best = eligible[0];
            int bestScore = int.MinValue;

            for (int i = 0; i < eligible.Count; i++)
            {
                int ti = eligible[i];
                int cur = bot.Tokens[ti];
                int next = cur == -1 ? 0 : cur + roll;
                int score = next;

                if (next == 56) score += 220;
                if (cur <= 50 && next >= 51 && next < 56) score += 100; // Entering safe home lane
                if (cur == -1) score += 85;

                if (next >= 0 && next <= 50)
                {
                    int outIdx = LudoEngine.ToOuterIndex(bot.Color, next);
                    if (LudoEngine.SafeOuterIndices.Contains(outIdx))
                    {
                        score += 65;
                    }
                    else
                    {
                        int victims = engine.CountOpponentsAtOuterIndex(bot.Color, outIdx);
                        if (victims > 0) score += 170 * victims;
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
    }

    /// <summary>
    /// Hard Bot: full tactical evaluation — finishes, high-value captures, escaping immediate 1..6 threat range,
    /// reaching safe squares/home lanes, forming same-color blockades, and avoiding unnecessary exposure.
    /// </summary>
    public sealed class HardLudoAiStrategy : ILudoAiStrategy
    {
        public BotDifficulty Difficulty => BotDifficulty.Hard;

        public int ChooseToken(LudoEngine engine, LudoPlayerState bot, IReadOnlyList<int> eligible, int roll, System.Random rng = null)
        {
            if (eligible == null || eligible.Count == 0 || bot == null || engine == null) return -1;
            if (eligible.Count == 1) return eligible[0];

            int activeOnOuter = 0;
            for (int k = 0; k < 4; k++)
            {
                if (bot.Tokens[k] >= 0 && bot.Tokens[k] <= 50) activeOnOuter++;
            }

            int best = eligible[0];
            int bestScore = int.MinValue;

            for (int i = 0; i < eligible.Count; i++)
            {
                int ti = eligible[i];
                int cur = bot.Tokens[ti];
                int next = cur == -1 ? 0 : cur + roll;

                int score = Mathf.RoundToInt(next * 1.25f);

                // 1. Very high: Finish a token
                if (next == 56) score += 280;

                // 2. High: Enter protected home lane (immune to capture forever)
                if (cur <= 50 && next >= 51 && next < 56) score += 135;

                // 3. Evaluate current position safety / immediate threat escape
                bool curOnSafe = false;
                if (cur >= 0 && cur <= 50)
                {
                    int curOuter = LudoEngine.ToOuterIndex(bot.Color, cur);
                    curOnSafe = LudoEngine.SafeOuterIndices.Contains(curOuter);
                    if (!curOnSafe)
                    {
                        int curThreats = CountEnemiesThreateningOuterIndex(engine, bot.Color, curOuter);
                        if (curThreats > 0)
                        {
                            // Escaping immediate danger (especially high-progress tokens!)
                            score += 115 + curThreats * 25 + cur;
                        }
                    }
                    else if (next <= 50)
                    {
                        // Mild penalty for vacating a safe square onto an exposed cell
                        score -= 35;
                    }
                }

                // 4. Yard deployment: high early, slightly moderated when many tokens already out
                if (cur == -1)
                {
                    score += activeOnOuter == 0 ? 130 : (activeOnOuter == 1 ? 95 : 70);
                }

                // 5. Evaluate destination outer cell
                if (next >= 0 && next <= 50)
                {
                    int destOuter = LudoEngine.ToOuterIndex(bot.Color, next);
                    bool destSafe = LudoEngine.SafeOuterIndices.Contains(destOuter);

                    if (destSafe)
                    {
                        score += 95;
                    }
                    else
                    {
                        // Very high: Capturing opponents (even higher if opponent is far along their track!)
                        int captureValue = EvaluateCaptureValue(engine, bot.Color, destOuter);
                        if (captureValue > 0)
                        {
                            score += captureValue;
                        }

                        // Medium: Forming a same-color blockade when enabled (or protective stack)
                        int alliesThere = CountAlliesAtOuterIndex(bot, ti, destOuter);
                        if (alliesThere > 0)
                        {
                            score += engine.RuleSet.EnableSameColorBlockades ? 85 : -12;
                        }

                        // High: Penalize landing in enemy 1..6 striking range (weighted by how much progress is risked)
                        int destThreats = CountEnemiesThreateningOuterIndex(engine, bot.Color, destOuter);
                        if (destThreats > 0 && !(alliesThere > 0 && engine.RuleSet.EnableSameColorBlockades))
                        {
                            int riskPenalty = destThreats * (65 + next / 2);
                            score -= riskPenalty;
                        }
                    }
                }

                // Small bonus for breaking up a double stack only if leaving behind isn't breaking a needed blockade
                if (cur >= 0 && cur <= 50 && engine.RuleSet.EnableSameColorBlockades)
                {
                    int curOuter = LudoEngine.ToOuterIndex(bot.Color, cur);
                    if (CountAlliesAtOuterIndex(bot, ti, curOuter) == 1 && !curOnSafe)
                        score -= 22;
                }

                if (score > bestScore)
                {
                    bestScore = score;
                    best = ti;
                }
            }

            return best;
        }

        private static int CountAlliesAtOuterIndex(LudoPlayerState bot, int excludeTokenIdx, int targetOuterIdx)
        {
            int count = 0;
            for (int j = 0; j < 4; j++)
            {
                if (j == excludeTokenIdx) continue;
                int p = bot.Tokens[j];
                if (p >= 0 && p <= 50 && LudoEngine.ToOuterIndex(bot.Color, p) == targetOuterIdx)
                    count++;
            }
            return count;
        }

        private static int EvaluateCaptureValue(LudoEngine engine, PlayerColor mover, int targetOuterIdx)
        {
            int total = 0;
            for (int i = 0; i < engine.Players.Count; i++)
            {
                var op = engine.Players[i];
                if (op.Color == mover) continue;
                for (int j = 0; j < 4; j++)
                {
                    int opProg = op.Tokens[j];
                    if (opProg >= 0 && opProg <= 50 && LudoEngine.ToOuterIndex(op.Color, opProg) == targetOuterIdx)
                    {
                        total += 200 + opProg * 2;
                    }
                }
            }
            return total;
        }

        private static int CountEnemiesThreateningOuterIndex(LudoEngine engine, PlayerColor defender, int targetOuterIdx)
        {
            int threats = 0;
            for (int i = 0; i < engine.Players.Count; i++)
            {
                var op = engine.Players[i];
                if (op.Color == defender) continue;
                for (int j = 0; j < 4; j++)
                {
                    int opProg = op.Tokens[j];
                    if (opProg < 0 || opProg > 50) continue;
                    int opOuter = LudoEngine.ToOuterIndex(op.Color, opProg);
                    int dist = (targetOuterIdx - opOuter + 52) % 52;
                    // Enemy can hit this cell with a 1..6 roll AND won't turn into their own home lane before reaching it
                    if (dist >= 1 && dist <= 6 && opProg + dist <= 50)
                        threats++;
                }
            }
            return threats;
        }
    }
}
