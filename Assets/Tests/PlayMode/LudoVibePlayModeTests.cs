using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace LudoVibe.Tests
{
    public sealed class LudoVibePlayModeTests
    {
        private LudoVibeApp _app;

        [UnitySetUp]
        public IEnumerator LoadMainScene()
        {
            Time.timeScale = 1f;
            var op = SceneManager.LoadSceneAsync("Assets/Scenes/Main.unity", LoadSceneMode.Single);
            while (!op.isDone) yield return null;
            yield return null;

            _app = LudoVibeApp.Instance;
            Assert.IsNotNull(_app, "LudoVibeApp.Instance must exist in Main.unity");
            // Reset clean sandbox state in memory for deterministic assertions
            _app.State.Data.Coins = 5000;
            _app.State.Data.OwnedTokens = new List<string> { "pin", "pawn" };
            _app.State.Data.EquippedToken = "pin";
            _app.State.Data.LastDailySpinUtcTicks = 0;
            _app.State.Data.LastFreeShopCoinsUtcTicks = 0;
            _app.State.Data.MatchTransactions.Clear();
            _app.State.Data.CompletedTransactionIds.Clear();
            _app.Modals.Close(true);
            _app.ShowScreenImmediate(ScreenId.Lobby);
            _app.RefreshAllViews();
        }

        [UnityTearDown]
        public IEnumerator Cleanup()
        {
            Time.timeScale = 1f;
            if (_app != null)
            {
                _app.LudoView.StopMatch();
                _app.SnakeView.StopMatch();
                _app.Modals.Close(true);
            }
            yield return null;
        }

        [UnityTest]
        public IEnumerator BakedUi_PreservesAllSerializedScreensAndDisablesDiceJuice()
        {
            Assert.IsTrue(_app.HasBakedUi, "Main.unity baked UI must stay intact!");
            var ludoDiceJuice = _app.LudoView.transform.Find("BottomAvatarsRow/DiceButton")?.GetComponent<UiButtonJuice>();
            var snakeDiceJuice = _app.SnakeView.transform.Find("BottomAvatarsRow/SnakeDiceButton")?.GetComponent<UiButtonJuice>();
            if (ludoDiceJuice != null) Assert.IsFalse(ludoDiceJuice.enabled, "UiButtonJuice must be disabled on Ludo dice button");
            if (snakeDiceJuice != null) Assert.IsFalse(snakeDiceJuice.enabled, "UiButtonJuice must be disabled on Snake dice button");
            yield return null;
        }

        [UnityTest]
        public IEnumerator CrossFade_BlocksInputDuringTransitionSoEntryFeeIsNeverLost()
        {
            int startCoins = _app.State.Data.Coins;
            var cfg = new MatchSetupConfig { Mode = GameMode.VsComputer, PlayerCount = 2, HumanColor = PlayerColor.Red, FeeIndex = 2 }; // 500 fee
            _app.StartConfiguredMatch(cfg);

            Assert.IsTrue(_app.Transitions.IsTransitioning, "CrossFade should be active immediately");
            var fadeImg = _app.Transitions.transform.Find("FadeVeil")?.GetComponent<Image>();
            Assert.IsNotNull(fadeImg);
            Assert.IsTrue(fadeImg.raycastTarget, "FadeVeil MUST block clicks during transition!");

            // Attempting to navigate mid-fade MUST be ignored!
            _app.GoScreen(ScreenId.Shop);

            // Wait for crossfade to finish
            float waited = 0f;
            while (_app.Transitions.IsTransitioning && waited < 2f)
            {
                waited += Time.unscaledDeltaTime;
                yield return null;
            }

            Assert.AreEqual(ScreenId.Ludo, _app.ActiveScreen);
            Assert.IsTrue(_app.LudoView.Engine.IsActive);
            Assert.AreEqual(startCoins - 500, _app.State.Data.Coins);
            Assert.IsFalse(fadeImg.raycastTarget, "FadeVeil should release raycastTarget after fade completes");
        }

        [UnityTest]
        public IEnumerator RestartActiveMatch_ChargesEntryFeeAgainAndPreventsFreePotExploit()
        {
            _app.State.Data.Coins = 1000;
            var cfg = new MatchSetupConfig { Mode = GameMode.VsComputer, PlayerCount = 2, HumanColor = PlayerColor.Red, FeeIndex = 2 }; // 500 fee
            _app.StartConfiguredMatch(cfg);

            float waited = 0f;
            while (_app.Transitions.IsTransitioning && waited < 2f) { waited += Time.unscaledDeltaTime; yield return null; }
            Assert.AreEqual(500, _app.State.Data.Coins);
            string firstMatchId = _app.LudoView.Engine.MatchId;

            // Restart match -> MUST deduct another 500 coins and generate a new MatchId!
            _app.RestartActiveMatch();
            yield return null;
            Assert.AreEqual(0, _app.State.Data.Coins);
            Assert.AreNotEqual(firstMatchId, _app.LudoView.Engine.MatchId);

            // Attempting another restart with 0 coins MUST fail and return to Lobby!
            _app.RestartActiveMatch();
            waited = 0f;
            while (_app.Transitions.IsTransitioning && waited < 2f) { waited += Time.unscaledDeltaTime; yield return null; }
            Assert.AreEqual(ScreenId.Lobby, _app.ActiveScreen);
            Assert.AreEqual(0, _app.State.Data.Coins);
        }

        [UnityTest]
        public IEnumerator OnMatchFinished_IsIdempotentAgainstDuplicateSettlement()
        {
            _app.State.Data.Coins = 1000;
            var cfg = new MatchSetupConfig { Mode = GameMode.VsComputer, PlayerCount = 2, HumanColor = PlayerColor.Red, FeeIndex = 2 }; // 500 fee -> 1000 pot
            _app.StartConfiguredMatch(cfg);
            float waited = 0f;
            while (_app.Transitions.IsTransitioning && waited < 2f) { waited += Time.unscaledDeltaTime; yield return null; }

            var ludo = _app.LudoView;
            ludo.Engine.Players[0].Tokens = new[] { 56, 56, 56, 56 };
            var ranks = ludo.Engine.BuildFinalRankings(ludo.Engine.Players[0]);
            string mid = ludo.Engine.MatchId;

            _app.OnMatchFinished(mid, GameMode.VsComputer, ranks);
            Assert.AreEqual(1500, _app.State.Data.Coins); // 1000 - 500 + 1000

            // Duplicate call MUST NOT pay out a second time!
            _app.OnMatchFinished(mid, GameMode.VsComputer, ranks);
            Assert.AreEqual(1500, _app.State.Data.Coins);
            yield return null;
        }

        [UnityTest]
        public IEnumerator SnakeQuickSkinBar_DoesNotUnlockLockedSkinsForFree()
        {
            _app.QuickStartSnake(2);
            yield return null;

            Assert.IsFalse(_app.State.OwnsToken("balloon"));
            var balloonBtn = _app.SnakeView.transform.Find("QuickSkinBar/QuickSkin_balloon")?.GetComponent<Button>();
            Assert.IsNotNull(balloonBtn);
            balloonBtn.onClick.Invoke();
            yield return null;

            // Must NOT unlock balloon for free; must open ItemPreview modal instead!
            Assert.IsFalse(_app.State.OwnsToken("balloon"));
            Assert.AreEqual(ModalId.ItemPreview, _app.Modals.ActiveModal);
            Assert.AreEqual("pin", _app.State.Data.EquippedToken);

            // Owned skin (pawn) equips cleanly
            _app.Modals.Close(true);
            var pawnBtn = _app.SnakeView.transform.Find("QuickSkinBar/QuickSkin_pawn")?.GetComponent<Button>();
            pawnBtn.onClick.Invoke();
            yield return null;
            Assert.AreEqual("pawn", _app.State.Data.EquippedToken);
        }

        [UnityTest]
        public IEnumerator PauseAndResume_LocksBoardInputsAndRestoresTimeScale()
        {
            _app.QuickStartLudo(2, GameMode.VsComputer);
            yield return null;
            Assert.IsTrue(_app.LudoView.CanAcceptRollInput);

            _app.OpenPauseSettings();
            yield return null;
            Assert.AreEqual(GameRunState.Paused, _app.RunState);
            Assert.AreEqual(0f, Time.timeScale, 0.001f);
            Assert.IsFalse(_app.LudoView.CanAcceptRollInput, "Roll input must be locked while paused");

            // Closing Settings restores Playing state & Time.timeScale == 1
            _app.Modals.Close(true);
            yield return null;
            Assert.AreEqual(GameRunState.Playing, _app.RunState);
            Assert.AreEqual(1f, Time.timeScale, 0.001f);
            Assert.IsTrue(_app.LudoView.CanAcceptRollInput);
        }

        [UnityTest]
        public IEnumerator ModalClose_CancelsDailySpinCoroutineWithoutLeakingCoins()
        {
            int beforeCoins = _app.State.Data.Coins;
            _app.OpenModal(ModalId.DailySpin);
            yield return null;

            var spinBtn = _app.Modals.transform.Find("ModalBackdrop/ModalHost/Modal_DailySpin/SpinGoBtn")?.GetComponent<Button>();
            Assert.IsNotNull(spinBtn);
            spinBtn.onClick.Invoke();
            yield return new WaitForSecondsRealtime(0.15f);

            // Close modal mid-spin -> coroutine MUST be cancelled!
            _app.Modals.Close(true);
            Assert.AreEqual(ModalId.None, _app.Modals.ActiveModal);
            Assert.AreEqual(beforeCoins, _app.State.Data.Coins);
            yield return null;
        }

        [UnityTest]
        public IEnumerator LudoEmojiBubbles_CleanedUpCompletelyOnStopMatch()
        {
            _app.QuickStartLudo(4, GameMode.VsComputer);
            yield return null;

            _app.LudoView.SendHumanEmoji(0);
            _app.LudoView.SendHumanEmoji(1);
            yield return null;

            _app.LudoView.StopMatch();
            yield return null;

            // Verify zero orphaned EmojiBubble objects remain under BottomAvatarsRow
            var seatRed = _app.LudoView.transform.Find("BottomAvatarsRow/Seat_Red");
            Assert.IsNotNull(seatRed);
            Assert.IsNull(seatRed.Find("EmojiBubble"), "StopMatch must destroy all active EmojiBubble objects!");
        }

        [UnityTest]
        public IEnumerator RapidDoubleDiceRoll_OnlyStartsOneTurnAndNeverCorruptsPhase()
        {
            _app.QuickStartLudo(2, GameMode.VsComputer);
            _app.LudoView.Engine.Players[0].Tokens[0] = 5;
            yield return null;

            int beforeVer = _app.LudoView.Engine.StateVersion;
            _app.LudoView.TriggerHumanRoll(3);
            // Immediate second tap during dice shuffle MUST be rejected by command gate!
            _app.LudoView.TriggerHumanRoll(6);
            _app.LudoView.TriggerHumanRoll(4);

            Assert.AreEqual(3, _app.LudoView.Engine.DiceValue, "Second/third rapid taps must not overwrite first roll");
            Assert.Greater(_app.LudoView.Engine.StateVersion, beforeVer);
            yield return null;
        }
    }
}
