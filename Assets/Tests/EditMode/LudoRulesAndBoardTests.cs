using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace LudoVibe.Tests
{
    public sealed class LudoRulesAndBoardTests
    {
        private static LudoEngine CreateEngine(
            int players = 4,
            GameMode mode = GameMode.VsComputer,
            PlayerColor humanColor = PlayerColor.Red,
            LudoRuleSet rules = null,
            int feeIndex = 2)
        {
            var eng = new LudoEngine();
            eng.SetDeterministicSeed(12345);
            eng.StartMatch(new MatchSetupConfig
            {
                Mode = mode,
                PlayerCount = players,
                HumanColor = humanColor,
                FeeIndex = feeIndex
            }, "TESTER", 0, rules);
            return eng;
        }

        [Test]
        public void BoardGeometry_FullValidatorPassesWithZeroErrors()
        {
            var report = GameRuleValidator.ValidateLudoBoardGeometry();
            Assert.IsTrue(report.IsValid, string.Join("; ", report.Errors));
        }

        [Test]
        public void RuleSetValidator_ValidatesAllPresetsAndRejectsInvalidConfig()
        {
            Assert.IsTrue(GameRuleValidator.ValidateLudoRuleSet(LudoRuleSet.ClassicDefault).IsValid);
            Assert.IsTrue(GameRuleValidator.ValidateLudoRuleSet(LudoRuleSet.QuickMode).IsValid);
            Assert.IsTrue(GameRuleValidator.ValidateLudoRuleSet(LudoRuleSet.BlockadePro).IsValid);
            Assert.IsFalse(GameRuleValidator.ValidateLudoRuleSet(null).IsValid);
            Assert.IsFalse(GameRuleValidator.ValidateLudoRuleSet(new LudoRuleSet { ThreeSixesForfeitsTurn = true, MaxConsecutiveSixes = 1 }).IsValid);
            Assert.IsFalse(GameRuleValidator.ValidateLudoRuleSet(new LudoRuleSet { PreDeployedTokens = 5 }).IsValid);
        }

        // 52 individual verified test cases covering every single OuterTrack cell!
        [TestCase(0, 6, 1)][TestCase(1, 6, 2)][TestCase(2, 6, 3)][TestCase(3, 6, 4)][TestCase(4, 6, 5)]
        [TestCase(5, 5, 6)][TestCase(6, 4, 6)][TestCase(7, 3, 6)][TestCase(8, 2, 6)][TestCase(9, 1, 6)][TestCase(10, 0, 6)]
        [TestCase(11, 0, 7)][TestCase(12, 0, 8)]
        [TestCase(13, 1, 8)][TestCase(14, 2, 8)][TestCase(15, 3, 8)][TestCase(16, 4, 8)][TestCase(17, 5, 8)]
        [TestCase(18, 6, 9)][TestCase(19, 6, 10)][TestCase(20, 6, 11)][TestCase(21, 6, 12)][TestCase(22, 6, 13)][TestCase(23, 6, 14)]
        [TestCase(24, 7, 14)][TestCase(25, 8, 14)]
        [TestCase(26, 8, 13)][TestCase(27, 8, 12)][TestCase(28, 8, 11)][TestCase(29, 8, 10)][TestCase(30, 8, 9)]
        [TestCase(31, 9, 8)][TestCase(32, 10, 8)][TestCase(33, 11, 8)][TestCase(34, 12, 8)][TestCase(35, 13, 8)][TestCase(36, 14, 8)]
        [TestCase(37, 14, 7)][TestCase(38, 14, 6)]
        [TestCase(39, 13, 6)][TestCase(40, 12, 6)][TestCase(41, 11, 6)][TestCase(42, 10, 6)][TestCase(43, 9, 6)]
        [TestCase(44, 8, 5)][TestCase(45, 8, 4)][TestCase(46, 8, 3)][TestCase(47, 8, 2)][TestCase(48, 8, 1)][TestCase(49, 8, 0)]
        [TestCase(50, 7, 0)][TestCase(51, 6, 0)]
        public void OuterTrack_EveryCellMatchesExpectedRowCol(int idx, int row, int col)
        {
            Assert.AreEqual(new Vector2Int(row, col), LudoEngine.OuterTrack[idx]);
        }

        [TestCase(PlayerColor.Green, 0, 6, 1)]
        [TestCase(PlayerColor.Yellow, 13, 1, 8)]
        [TestCase(PlayerColor.Blue, 26, 8, 13)]
        [TestCase(PlayerColor.Red, 39, 13, 6)]
        public void StartOffsets_MatchSafeStartSquares(PlayerColor color, int expectedOffset, int r, int c)
        {
            Assert.AreEqual(expectedOffset, LudoEngine.StartOffset[color]);
            Assert.AreEqual(new Vector2Int(r, c), LudoEngine.OuterTrack[expectedOffset]);
            Assert.IsTrue(LudoEngine.SafeOuterIndices.Contains(expectedOffset));
        }

        [TestCase(0)][TestCase(8)][TestCase(13)][TestCase(21)][TestCase(26)][TestCase(34)][TestCase(39)][TestCase(47)]
        public void SafeOuterIndices_PreventCaptures(int safeIdx)
        {
            var eng = CreateEngine(4, GameMode.VsComputer, PlayerColor.Green);
            var green = eng.FindPlayer(PlayerColor.Green);
            var opponent = eng.FindPlayer(PlayerColor.Blue);
            Assert.IsNotNull(green);
            Assert.IsNotNull(opponent);

            int opProg = (safeIdx - LudoEngine.StartOffset[opponent.Color] + 52) % 52;
            int greenDestProg = (safeIdx - LudoEngine.StartOffset[green.Color] + 52) % 52;
            if (opProg > 50 || greenDestProg < 2 || greenDestProg > 50)
            {
                // For safeIdx == 0 (Green start), deploy Green from yard onto opponent sitting on Green start!
                opponent.Tokens[0] = opProg;
                green.Tokens[0] = -1;
                var r6 = eng.ExecuteRoll(6);
                Assert.IsTrue(r6.Valid);
                var m0 = eng.ExecuteMove(0);
                Assert.IsTrue(m0.Valid && m0.LandedSafe && !m0.CapturedOpponent);
                Assert.AreEqual(opProg, opponent.Tokens[0]);
                return;
            }

            opponent.Tokens[0] = opProg;
            green.Tokens[0] = greenDestProg - 2;

            var roll = eng.ExecuteRoll(2);
            Assert.IsTrue(roll.Valid);
            var move = eng.ExecuteMove(0);
            Assert.IsTrue(move.Valid);
            Assert.IsTrue(move.LandedSafe);
            Assert.IsFalse(move.CapturedOpponent);
            Assert.AreEqual(opProg, opponent.Tokens[0]);
        }

        [TestCase(PlayerColor.Green, 7, 1, 7, 5)]
        [TestCase(PlayerColor.Yellow, 1, 7, 5, 7)]
        [TestCase(PlayerColor.Blue, 7, 13, 7, 9)]
        [TestCase(PlayerColor.Red, 13, 7, 9, 7)]
        public void HomeLanes_ConnectEntryToCenterFinish(PlayerColor color, int firstR, int firstC, int lastR, int lastC)
        {
            var lane = LudoEngine.HomeLanes[color];
            Assert.AreEqual(5, lane.Length);
            Assert.AreEqual(new Vector2Int(firstR, firstC), lane[0]);
            Assert.AreEqual(new Vector2Int(lastR, lastC), lane[4]);
            Assert.AreEqual(new Vector2(firstR + 0.5f, firstC + 0.5f), LudoEngine.GetTokenGridCoord(color, 51, 0));
            Assert.AreEqual(new Vector2(lastR + 0.5f, lastC + 0.5f), LudoEngine.GetTokenGridCoord(color, 55, 0));
            Assert.AreEqual(LudoEngine.FinishPositions[color], LudoEngine.GetTokenGridCoord(color, 56, 0));
        }

        [TestCase(1, false)][TestCase(2, false)][TestCase(3, false)][TestCase(4, false)][TestCase(5, false)][TestCase(6, true)]
        public void YardDeployment_RequiresSixByDefault(int dice, bool shouldBeEligible)
        {
            var eng = CreateEngine();
            var eligible = eng.GetEligibleTokens(eng.CurrentPlayer, dice);
            Assert.AreEqual(shouldBeEligible ? 4 : 0, eligible.Count);
        }

        [TestCase(50, 6, true)]
        [TestCase(51, 5, true)]
        [TestCase(51, 6, false)]
        [TestCase(52, 4, true)]
        [TestCase(52, 5, false)]
        [TestCase(53, 3, true)]
        [TestCase(53, 4, false)]
        [TestCase(54, 2, true)]
        [TestCase(54, 3, false)]
        [TestCase(55, 1, true)]
        [TestCase(55, 2, false)]
        [TestCase(56, 1, false)]
        public void ExactFinish_BlocksOvershootPast56(int startProg, int roll, bool legal)
        {
            var eng = CreateEngine();
            eng.CurrentPlayer.Tokens[0] = startProg;
            var eligible = eng.GetEligibleTokens(eng.CurrentPlayer, roll);
            Assert.AreEqual(legal, eligible.Contains(0));
        }

        [Test]
        public void ThreeConsecutiveSixes_ForfeitsTurnBeforeThirdMove()
        {
            var eng = CreateEngine(2, GameMode.VsComputer, PlayerColor.Red);
            var p0 = eng.CurrentPlayer;

            // 1st six -> deploy token 0
            var r1 = eng.ExecuteRoll(6);
            Assert.IsTrue(r1.Valid && !r1.ThreeSixesForfeited);
            Assert.AreEqual(1, r1.SixStreak);
            var m1 = eng.ExecuteMove(0);
            Assert.IsTrue(m1.BonusTurn && !m1.TurnAdvanced);
            Assert.AreEqual(0, p0.Tokens[0]);

            // 2nd six -> advance token 0 to 6
            var r2 = eng.ExecuteRoll(6);
            Assert.IsTrue(r2.Valid && !r2.ThreeSixesForfeited);
            Assert.AreEqual(2, r2.SixStreak);
            var m2 = eng.ExecuteMove(0);
            Assert.IsTrue(m2.BonusTurn && !m2.TurnAdvanced);
            Assert.AreEqual(6, p0.Tokens[0]);

            // 3rd six -> forfeited BEFORE move, turn passes to player 1
            var r3 = eng.ExecuteRoll(6);
            Assert.IsTrue(r3.Valid && r3.ThreeSixesForfeited && r3.TurnAdvanced);
            Assert.AreEqual(0, r3.EligibleTokens.Count);
            Assert.AreEqual(0, eng.SixStreak);
            Assert.AreEqual(6, p0.Tokens[0]); // Unchanged!
            Assert.AreEqual(1, eng.TurnIndex);
            Assert.AreEqual(LudoPhase.Roll, eng.Phase);
        }

        [TestCase(false, true, false)]
        [TestCase(true, false, true)]
        public void UnplayableSix_RespectsRuleSetPolicy(bool grantBonusOnUnplayableSix, bool expectTurnAdvance, bool expectBonus)
        {
            var rules = LudoRuleSet.ClassicDefault;
            rules.GrantBonusRollOnUnplayableSix = grantBonusOnUnplayableSix;
            var eng = CreateEngine(2, GameMode.VsComputer, PlayerColor.Red, rules);
            var p = eng.CurrentPlayer;
            p.Tokens = new[] { 56, 56, 56, 53 }; // Needs 3; 6 is unplayable

            var r = eng.ExecuteRoll(6);
            Assert.IsTrue(r.Valid);
            Assert.AreEqual(expectTurnAdvance, r.TurnAdvanced);
            Assert.AreEqual(expectBonus, r.BonusRollOnUnplayableSix);
            Assert.AreEqual(expectTurnAdvance ? 1 : 0, eng.TurnIndex);
        }

        [Test]
        public void Capture_CapturesMultipleOpponentsSimultaneouslyAndGrantsBonusTurn()
        {
            var eng = CreateEngine(4, GameMode.VsComputer, PlayerColor.Red);
            var red = eng.FindPlayer(PlayerColor.Red);
            var green = eng.FindPlayer(PlayerColor.Green);
            var yellow = eng.FindPlayer(PlayerColor.Yellow);

            // Target non-safe outer cell index 42 (Red prog 3, Green prog 42, Yellow prog 29)
            red.Tokens[0] = 1;
            green.Tokens[0] = 42;
            green.Tokens[1] = 42;
            yellow.Tokens[2] = 29;

            var r = eng.ExecuteRoll(2);
            Assert.IsTrue(r.Valid);
            var m = eng.ExecuteMove(0);

            Assert.IsTrue(m.Valid && m.CapturedOpponent && m.BonusTurn && !m.TurnAdvanced);
            Assert.AreEqual(3, m.CapturedTokens.Count);
            Assert.AreEqual(-1, green.Tokens[0]);
            Assert.AreEqual(-1, green.Tokens[1]);
            Assert.AreEqual(-1, yellow.Tokens[2]);
            Assert.AreEqual(0, eng.TurnIndex);
            Assert.AreEqual(LudoPhase.Roll, eng.Phase);
        }

        [Test]
        public void Blockades_WhenEnabled_TwoSameColorOpponentsBlockPassingAndLanding()
        {
            var eng = CreateEngine(2, GameMode.VsComputer, PlayerColor.Red, LudoRuleSet.BlockadePro);
            var red = eng.FindPlayer(PlayerColor.Red);
            var yellow = eng.FindPlayer(PlayerColor.Yellow);

            // Place 2 Yellow tokens on non-safe outer index 42 (Red prog 3, Yellow prog 29)
            yellow.Tokens[0] = 29;
            yellow.Tokens[1] = 29;
            red.Tokens[0] = 1;

            Assert.IsTrue(eng.IsBlockedByOpponent(PlayerColor.Red, 42));
            // Roll 2 lands on 42 (blocked), Roll 4 passes through 42 (blocked), Roll 1 stops at 41 (legal)
            Assert.IsFalse(eng.GetEligibleTokens(red, 2).Contains(0));
            Assert.IsFalse(eng.GetEligibleTokens(red, 4).Contains(0));
            Assert.IsTrue(eng.GetEligibleTokens(red, 1).Contains(0));
        }

        [Test]
        public void Blockades_OnSafeSquare_DoNotBlockOpponents()
        {
            var eng = CreateEngine(2, GameMode.VsComputer, PlayerColor.Red, LudoRuleSet.BlockadePro);
            var red = eng.FindPlayer(PlayerColor.Red);
            var yellow = eng.FindPlayer(PlayerColor.Yellow);

            // Outer index 47 is a Safe Star (Red prog 8, Yellow prog 34)
            yellow.Tokens[0] = 34;
            yellow.Tokens[1] = 34;
            red.Tokens[0] = 6;

            Assert.IsFalse(eng.IsBlockedByOpponent(PlayerColor.Red, 47));
            Assert.IsTrue(eng.GetEligibleTokens(red, 2).Contains(0));
        }

        [Test]
        public void LocalMultiplayer_MarksAllSeatsHumanAndOnlySeatZeroLocalOwner()
        {
            var eng = CreateEngine(4, GameMode.LocalMultiplayer, PlayerColor.Blue);
            Assert.AreEqual(4, eng.Players.Count);
            Assert.IsTrue(eng.Players[0].IsLocalOwner);
            for (int i = 0; i < 4; i++)
            {
                Assert.IsTrue(eng.Players[i].IsHuman);
                Assert.IsFalse(eng.Players[i].IsBot);
                if (i > 0) Assert.IsFalse(eng.Players[i].IsLocalOwner);
            }
        }

        [TestCase(PlayerColor.Red, PlayerColor.Yellow)]
        [TestCase(PlayerColor.Green, PlayerColor.Blue)]
        [TestCase(PlayerColor.Yellow, PlayerColor.Red)]
        [TestCase(PlayerColor.Blue, PlayerColor.Green)]
        public void TwoPlayerMatch_AssignsDiagonallyOppositeSeat(PlayerColor human, PlayerColor expectedOpponent)
        {
            var eng = CreateEngine(2, GameMode.VsComputer, human);
            Assert.AreEqual(2, eng.Players.Count);
            Assert.AreEqual(human, eng.Players[0].Color);
            Assert.AreEqual(expectedOpponent, eng.Players[1].Color);
        }

        [Test]
        public void WinningAndRankings_DeterministicTieBreaking()
        {
            var eng = CreateEngine(4, GameMode.VsComputer, PlayerColor.Red);
            eng.Players[0].Tokens = new[] { 56, 56, 56, 55 };
            eng.Players[1].Tokens = new[] { 56, 10, -1, -1 }; // 1 finished, total 66
            eng.Players[2].Tokens = new[] { 33, 33, -1, -1 }; // 0 finished, total 66 (same completion % as P1!)
            eng.Players[3].Tokens = new[] { 40, 26, -1, -1 }; // 0 finished, total 66, higher max token than P2!

            eng.ExecuteRoll(1);
            var move = eng.ExecuteMove(3);

            Assert.IsTrue(move.WonMatch);
            Assert.IsFalse(eng.IsActive);
            Assert.AreEqual(LudoPhase.Over, eng.Phase);

            var ranks = eng.BuildFinalRankings(eng.Players[0]);
            Assert.AreEqual(eng.Players[0].Color, ranks[0].Color);
            Assert.AreEqual(eng.PotPrize, ranks[0].Reward);
            Assert.AreEqual(eng.Players[1].Color, ranks[1].Color); // 1 finished beats 0 finished
            Assert.AreEqual(eng.Players[3].Color, ranks[2].Color); // Max token 40 beats max token 33
            Assert.AreEqual(eng.Players[2].Color, ranks[3].Color);
            Assert.AreEqual(0, ranks[1].Reward);
        }

        [Test]
        public void QuickModePreset_PreDeploysOneTokenAtStartForEveryPlayer()
        {
            var eng = CreateEngine(4, GameMode.VsComputer, PlayerColor.Red, LudoRuleSet.QuickMode);
            foreach (var p in eng.Players)
            {
                Assert.AreEqual(0, p.Tokens[0]);
                Assert.AreEqual(-1, p.Tokens[1]);
                Assert.AreEqual(-1, p.Tokens[2]);
                Assert.AreEqual(-1, p.Tokens[3]);
            }
        }
    }
}
