using System.Collections.Generic;
using NUnit.Framework;

namespace LudoVibe.Tests
{
    public sealed class LudoBotAiTests
    {
        private static LudoEngine CreateAiScenario(BotDifficulty diff, LudoRuleSet rules = null)
        {
            var eng = new LudoEngine();
            eng.SetDeterministicSeed(9001);
            eng.StartMatch(new MatchSetupConfig
            {
                Mode = GameMode.VsComputer,
                PlayerCount = 2,
                HumanColor = PlayerColor.Red,
                FeeIndex = 1
            }, "HUMAN", 0, rules, difficulty: diff);
            eng.AdvanceTurn(); // Yellow bot's turn
            return eng;
        }

        [TestCase(BotDifficulty.Easy)]
        [TestCase(BotDifficulty.Medium)]
        [TestCase(BotDifficulty.Hard)]
        public void AllDifficulties_HandleEmptyAndSingleEligibleSafely(BotDifficulty diff)
        {
            var eng = CreateAiScenario(diff);
            var bot = eng.CurrentPlayer;

            Assert.AreEqual(-1, eng.ChooseBotToken(bot, new List<int>(), 4));
            Assert.AreEqual(-1, eng.ChooseBotToken(bot, null, 4));
            Assert.AreEqual(2, eng.ChooseBotToken(bot, new List<int> { 2 }, 4));
        }

        [TestCase(BotDifficulty.Medium)]
        [TestCase(BotDifficulty.Hard)]
        public void MediumAndHardBot_PrioritizeFinishingTokenOverRegularAdvance(BotDifficulty diff)
        {
            var eng = CreateAiScenario(diff);
            var bot = eng.CurrentPlayer;
            bot.Tokens = new[] { 20, 53, -1, -1 }; // Token 1 finishes with roll 3

            int pick = eng.ChooseBotToken(bot, new List<int> { 0, 1 }, 3);
            Assert.AreEqual(1, pick);
        }

        [TestCase(BotDifficulty.Medium)]
        [TestCase(BotDifficulty.Hard)]
        public void MediumAndHardBot_PrioritizeCapturingOpponentOverRegularAdvance(BotDifficulty diff)
        {
            var eng = CreateAiScenario(diff);
            var red = eng.FindPlayer(PlayerColor.Red);
            var bot = eng.CurrentPlayer; // Yellow (startOffset 13)

            // Target non-safe outer index 18 -> Yellow prog 5, Red prog (18 - 39 + 52) = 31
            red.Tokens[0] = 31;
            bot.Tokens = new[] { 2, 15, -1, -1 }; // Token 0 + roll 3 = 5 -> captures Red! Token 1 + 3 = 18 (regular)

            int pick = eng.ChooseBotToken(bot, new List<int> { 0, 1 }, 3);
            Assert.AreEqual(0, pick);
        }

        [Test]
        public void HardBot_EscapesImmediateEnemyDangerOverSafeIdleAdvance()
        {
            var eng = CreateAiScenario(BotDifficulty.Hard);
            var red = eng.FindPlayer(PlayerColor.Red);
            var bot = eng.CurrentPlayer; // Yellow (startOffset 13)

            // Place Yellow token 0 at prog 20 (outer 33 — NOT safe), with Red 2 steps behind at outer 31 (Red prog 44)
            // Place Yellow token 1 at prog 21 (outer 34 — SAFE star!)
            bot.Tokens = new[] { 20, 21, -1, -1 };
            red.Tokens[0] = 44; // Outer 31 threatens outer 33!

            // With roll 1, token 0 moves from endangered outer 33 -> SAFE outer 34!
            int pick = eng.ChooseBotToken(bot, new List<int> { 0, 1 }, 1);
            Assert.AreEqual(0, pick);
        }

        [Test]
        public void HardBot_AvoidsWalkingIntoEnemyStrikingRangeWhenSafeAlternativeExists()
        {
            var eng = CreateAiScenario(BotDifficulty.Hard);
            var red = eng.FindPlayer(PlayerColor.Red);
            var bot = eng.CurrentPlayer; // Yellow (startOffset 13)

            // Token 0 at prog 10 (outer 23): roll 3 -> prog 13 (outer 26 = SAFE!)
            // Token 1 at prog 14 (outer 27): roll 3 -> prog 17 (outer 30, right in front of Red at outer 28!)
            bot.Tokens = new[] { 10, 14, -1, -1 };
            red.Tokens[0] = 41; // (39 + 41) % 52 = 28 -> threatens 29..34

            int pick = eng.ChooseBotToken(bot, new List<int> { 0, 1 }, 3);
            Assert.AreEqual(0, pick);
        }

        [Test]
        public void HardBot_PrioritizesEnteringProtectedHomeLane()
        {
            var eng = CreateAiScenario(BotDifficulty.Hard);
            var bot = eng.CurrentPlayer;
            bot.Tokens = new[] { 49, 10, -1, -1 }; // Token 0 + 3 = 52 (Home Lane!)

            int pick = eng.ChooseBotToken(bot, new List<int> { 0, 1 }, 3);
            Assert.AreEqual(0, pick);
        }

        [Test]
        public void HardBot_PrefersFormingBlockadeWhenBlockadesEnabled()
        {
            var eng = CreateAiScenario(BotDifficulty.Hard, LudoRuleSet.BlockadePro);
            var bot = eng.CurrentPlayer; // Yellow
            // Token 0 sits at prog 18 (outer 31, non-safe); Token 1 at prog 15 can land on 18 with roll 3 to form blockade
            // Token 2 at prog 12 moves to 15 (no blockade)
            bot.Tokens = new[] { 18, 15, 12, -1 };

            int pick = eng.ChooseBotToken(bot, new List<int> { 1, 2 }, 3);
            Assert.AreEqual(1, pick);
        }

        [Test]
        public void HardBot_CapturesHighProgressEnemyOverLowProgressEnemy()
        {
            var eng = CreateAiScenario(BotDifficulty.Hard);
            var red = eng.FindPlayer(PlayerColor.Red);
            var bot = eng.CurrentPlayer; // Yellow (startOffset 13)

            // Red token 0 at high prog 45 (outer 32 -> Yellow prog 19); Yellow token 0 at prog 16 captures on roll 3
            // Red token 1 at low prog 2 (outer 41 -> Yellow prog 28); Yellow token 1 at prog 25 captures on roll 3
            red.Tokens[0] = 45;
            red.Tokens[1] = 2;
            bot.Tokens = new[] { 16, 25, -1, -1 };

            int pick = eng.ChooseBotToken(bot, new List<int> { 0, 1 }, 3);
            Assert.AreEqual(0, pick);
        }

        [Test]
        public void EasyBot_ProducesValidLegalMovesAcrossVariedSeeds()
        {
            var eng = CreateAiScenario(BotDifficulty.Easy);
            var bot = eng.CurrentPlayer;
            bot.Tokens = new[] { 5, 12, 20, -1 };
            var eligible = new List<int> { 0, 1, 2 };
            var seen = new HashSet<int>();
            var rng = new System.Random(123);

            for (int i = 0; i < 40; i++)
            {
                int pick = LudoBotAiFactory.Get(BotDifficulty.Easy).ChooseToken(eng, bot, eligible, 4, rng);
                Assert.IsTrue(eligible.Contains(pick));
                seen.Add(pick);
            }
            // Easy bot should actually randomize across options rather than always picking one index
            Assert.GreaterOrEqual(seen.Count, 2);
        }
    }
}
