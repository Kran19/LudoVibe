using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace LudoVibe.Tests
{
    public sealed class SnakeLadderEngineTests
    {
        private static SnakeLadderEngine CreateEngine(
            int players = 2,
            bool vsAi = true,
            PlayerColor humanColor = PlayerColor.Red,
            SnakeLadderRuleSet rules = null,
            int seed = 55)
        {
            var eng = new SnakeLadderEngine();
            eng.SetDeterministicSeed(seed);
            eng.StartMatch(players, vsAi, 250, "TESTER", 0, humanColor, rules);
            return eng;
        }

        [Test]
        public void DefaultRuleSet_PassesGameRuleValidatorWithZeroErrors()
        {
            var report = GameRuleValidator.ValidateSnakeRuleSet(SnakeLadderRuleSet.CreateDefault());
            Assert.IsTrue(report.IsValid, string.Join("; ", report.Errors));
        }

        [Test]
        public void RuleSetValidator_DetectsBadBoundsWrongDirectionsDuplicatesAndChainedWarps()
        {
            var bad = SnakeLadderRuleSet.CreateDefault();
            bad.Ladders.Add(new SnakeLadderTransition(50, 20)); // Descending ladder
            Assert.IsFalse(GameRuleValidator.ValidateSnakeRuleSet(bad).IsValid);

            var badSnake = SnakeLadderRuleSet.CreateDefault();
            badSnake.Snakes.Add(new SnakeLadderTransition(20, 50)); // Ascending snake
            Assert.IsFalse(GameRuleValidator.ValidateSnakeRuleSet(badSnake).IsValid);

            var chained = SnakeLadderRuleSet.CreateDefault();
            chained.Ladders.Add(new SnakeLadderTransition(14, 30)); // 5->14->30 chained!
            Assert.IsFalse(GameRuleValidator.ValidateSnakeRuleSet(chained).IsValid);

            var dup = SnakeLadderRuleSet.CreateDefault();
            dup.Snakes.Add(new SnakeLadderTransition(5, 2)); // Collides with ladder 5->14
            Assert.IsFalse(GameRuleValidator.ValidateSnakeRuleSet(dup).IsValid);
        }

        [TestCase(1, 9, 0)]
        [TestCase(10, 9, 9)]
        [TestCase(11, 8, 9)]
        [TestCase(20, 8, 0)]
        [TestCase(21, 7, 0)]
        [TestCase(50, 5, 9)]
        [TestCase(51, 4, 9)]
        [TestCase(91, 0, 9)]
        [TestCase(100, 0, 0)]
        public void TileToRowCol_FollowsExactBoustrophedon10x10Layout(int tile, int expectedRow, int expectedCol)
        {
            Assert.AreEqual(new Vector2Int(expectedRow, expectedCol), SnakeLadderEngine.TileToRowCol(tile));
        }

        [Test]
        public void All100Tiles_MapTo100UniqueInBoundsCells()
        {
            var seen = new HashSet<Vector2Int>();
            for (int t = 1; t <= 100; t++)
            {
                var rc = SnakeLadderEngine.TileToRowCol(t);
                Assert.That(rc.x, Is.InRange(0, 9));
                Assert.That(rc.y, Is.InRange(0, 9));
                Assert.IsTrue(seen.Add(rc), $"Duplicate coordinate {rc} on tile {t}");
            }
            Assert.AreEqual(100, seen.Count);
        }

        // Verify all 7 ladders
        [TestCase(5, 14)][TestCase(9, 31)][TestCase(20, 42)][TestCase(28, 84)]
        [TestCase(40, 59)][TestCase(63, 81)][TestCase(71, 91)]
        public void ExecuteRollAndResolve_ClimbsEveryConfiguredLadderAtomically(int ladderFrom, int ladderTo)
        {
            var eng = CreateEngine();
            eng.Players[0].Tile = ladderFrom - 2;

            var res = eng.ExecuteRollAndResolve(2);
            Assert.IsTrue(res.Valid);
            Assert.IsTrue(res.HitLadder);
            Assert.IsFalse(res.HitSnake);
            Assert.AreEqual(ladderFrom, res.LandedTile);
            Assert.AreEqual(ladderFrom, res.WarpFromTile);
            Assert.AreEqual(ladderTo, res.WarpToTile);
            Assert.AreEqual(ladderTo, res.FinalTile);
            Assert.AreEqual(ladderTo, eng.Players[0].Tile); // Committed immediately!
        }

        // Verify all 7 snakes
        [TestCase(97, 78)][TestCase(95, 56)][TestCase(88, 74)][TestCase(62, 19)]
        [TestCase(54, 34)][TestCase(36, 16)][TestCase(25, 17)]
        public void ExecuteRollAndResolve_SlidesEveryConfiguredSnakeAtomically(int snakeFrom, int snakeTo)
        {
            var eng = CreateEngine();
            eng.Players[0].Tile = snakeFrom - 3;

            var res = eng.ExecuteRollAndResolve(3);
            Assert.IsTrue(res.Valid);
            Assert.IsTrue(res.HitSnake);
            Assert.IsFalse(res.HitLadder);
            Assert.AreEqual(snakeFrom, res.LandedTile);
            Assert.AreEqual(snakeTo, res.FinalTile);
            Assert.AreEqual(snakeTo, eng.Players[0].Tile);
        }

        [TestCase(-3, 1)][TestCase(0, 1)][TestCase(7, 6)][TestCase(50, 6)]
        public void ExecuteRollAndResolve_ClampsDiceToNeverExceedSix(int forced, int expected)
        {
            var eng = CreateEngine();
            var res = eng.ExecuteRollAndResolve(forced);
            Assert.IsTrue(res.Valid);
            Assert.AreEqual(expected, res.DiceValue);
        }

        [TestCase(98, 3, true, 98)]
        [TestCase(98, 2, false, 100)]
        [TestCase(99, 2, true, 99)]
        [TestCase(99, 1, false, 100)]
        [TestCase(95, 6, true, 95)]
        public void ExactFinishAt100_EnforcedAndPreventsPostWinMoves(int startTile, int roll, bool expectOvershoot, int expectedFinalTile)
        {
            var eng = CreateEngine();
            eng.Players[0].Tile = startTile;

            var res = eng.ExecuteRollAndResolve(roll);
            Assert.IsTrue(res.Valid);
            Assert.AreEqual(expectOvershoot, res.OvershotFinish);
            Assert.AreEqual(expectedFinalTile, eng.Players[0].Tile);

            if (!expectOvershoot)
            {
                Assert.IsTrue(res.WonMatch);
                Assert.IsFalse(eng.IsActive);
                // Further rolls after winning MUST be rejected!
                var postWin = eng.ExecuteRollAndResolve(1);
                Assert.IsFalse(postWin.Valid);
            }
        }

        [Test]
        public void SixBonusAndThreeSixesForfeit_WorkDeterministically()
        {
            var eng = CreateEngine();
            eng.Players[0].Tile = 1;

            var r1 = eng.ExecuteRollAndResolve(6); // 1 -> 7, bonus turn
            Assert.IsTrue(r1.BonusTurn);
            Assert.AreEqual(0, eng.TurnIndex);
            Assert.AreEqual(7, eng.Players[0].Tile);

            var r2 = eng.ExecuteRollAndResolve(6); // 7 -> 13, bonus turn
            Assert.IsTrue(r2.BonusTurn);
            Assert.AreEqual(0, eng.TurnIndex);
            Assert.AreEqual(13, eng.Players[0].Tile);

            var r3 = eng.ExecuteRollAndResolve(6); // 3rd six -> forfeited before move!
            Assert.IsTrue(r3.ThreeSixesForfeited);
            Assert.AreEqual(13, eng.Players[0].Tile);
            Assert.AreEqual(1, eng.TurnIndex);
        }

        [Test]
        public void HumanColorSeating_PlacesChosenColorInSeatZero()
        {
            var eng = CreateEngine(4, vsAi: false, humanColor: PlayerColor.Green);
            Assert.AreEqual(PlayerColor.Green, eng.Players[0].Color);
            Assert.IsTrue(eng.Players[0].IsLocalOwner);
            for (int i = 0; i < 4; i++)
            {
                Assert.IsTrue(eng.Players[i].IsHuman);
                Assert.IsFalse(eng.Players[i].IsBot);
            }
        }

        [Test]
        public void RankingsAndSnapshot_AreDeterministicAndRoundTripCleanly()
        {
            var eng = CreateEngine(4);
            eng.Players[0].Tile = 100;
            eng.Players[1].Tile = 44;
            eng.Players[2].Tile = 44; // Tie with P1 -> P1 must rank ahead by seat index!
            eng.Players[3].Tile = 12;

            var ranks = eng.BuildFinalRankings();
            Assert.AreEqual(eng.Players[0].Color, ranks[0].Color);
            Assert.AreEqual(eng.Players[1].Color, ranks[1].Color);
            Assert.AreEqual(eng.Players[2].Color, ranks[2].Color);
            Assert.AreEqual(eng.Players[3].Color, ranks[3].Color);

            var snap = eng.ExportSnapshot();
            var restored = new SnakeLadderEngine();
            Assert.IsTrue(restored.ApplySnapshot(snap));
            Assert.AreEqual(eng.MatchId, restored.MatchId);
            Assert.AreEqual(44, restored.Players[1].Tile);
        }

        [TestCase(10)][TestCase(20)][TestCase(30)]
        public void FullSnakeMatchSimulation_TerminatesWithExactTile100Winner(int seed)
        {
            var eng = CreateEngine(4, seed: seed);
            int turns = 0;
            while (eng.IsActive && turns++ < 3000)
            {
                var r = eng.ExecuteRollAndResolve();
                Assert.IsTrue(r.Valid);
            }
            Assert.IsFalse(eng.IsActive);
            var ranks = eng.BuildFinalRankings();
            Assert.AreEqual(100f, ranks[0].ProgressPercent, 0.001f);
        }
    }
}
