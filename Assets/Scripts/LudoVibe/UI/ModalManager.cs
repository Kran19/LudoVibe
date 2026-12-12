using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace LudoVibe
{
    /// <summary>
    /// Owns all 13 interactive modals matching ludo.html: Match Setup, Reward Rush, Daily Rewards, Diwali Special,
    /// Renew No Ads, Facebook Group, 50K Coin Offer, Daily Spin Wheel, Item Preview, Congratulations, Profile,
    /// Settings/Pause, and Victory Podium.
    /// </summary>
    public sealed class ModalManager : MonoBehaviour
    {
        private LudoVibeApp _app;
        private GameObject _backdropGo;
        private RectTransform _modalHost;
        private ModalId _activeModal = ModalId.None;
        private bool _spinning;
        private float _wheelAngle;
        private bool _victoryDoubled;
        private int _lastVictoryPrize;
        private GameMode _lastVictoryMode;

        // Live timer label references refreshed while modals are open
        private TextMeshProUGUI _rrTimerText;
        private TextMeshProUGUI _diwaliTimerText;

        public ModalId ActiveModal => _activeModal;

        public void Build(LudoVibeApp app, RectTransform parent)
        {
            _app = app;

            var bg = UiKit.CreateImage("ModalBackdrop", parent, null, Palette.ModalScrim, true);
            UiKit.StretchFill(bg.rectTransform);
            _backdropGo = bg.gameObject;

            _modalHost = UiKit.CreateRect("ModalHost", bg.transform);
            UiKit.StretchFill(_modalHost, 54f, 54f, 80f, 80f);

            _backdropGo.SetActive(false);
        }

        public void Close(bool silent = false)
        {
            if (_activeModal == ModalId.None) return;
            if (!silent) SfxManager.Instance?.Play(SfxId.Click);
            _activeModal = ModalId.None;
            _spinning = false;
            _rrTimerText = null;
            _diwaliTimerText = null;
            ClearHost();
            _backdropGo.SetActive(false);
            _app.OnModalClosed();
        }

        private void ClearHost()
        {
            for (int i = _modalHost.childCount - 1; i >= 0; i--)
                Destroy(_modalHost.GetChild(i).gameObject);
        }

        private RectTransform PrepareModalBox(ModalId id, float width = 940f, float height = 1120f, bool showCloseX = true)
        {
            ClearHost();
            _activeModal = id;
            _backdropGo.SetActive(true);

            var box = UiKit.CreateRect($"Modal_{id}", _modalHost);
            UiKit.SetAnchor(box, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(width, height));

            if (showCloseX)
            {
                var closeBtn = UiKit.CreateGlossyButton("CloseX", box, "X", "red", 34f, () => Close());
                UiKit.SetAnchor(closeBtn.GetComponent<RectTransform>(), new Vector2(1, 1), new Vector2(1, 1), new Vector2(0.5f, 0.5f), new Vector2(-12f, -12f), new Vector2(82f, 82f));
            }

            StartCoroutine(PopInRoutine(box));
            return box;
        }

        private IEnumerator PopInRoutine(RectTransform rt)
        {
            if (rt == null) yield break;
            yield return Ease.Tween(0.22f, v =>
            {
                if (rt != null) rt.localScale = Vector3.one * Mathf.LerpUnclamped(0.82f, 1f, v);
            }, Ease.OutBack, true);
            if (rt != null) rt.localScale = Vector3.one;
        }

        public void UpdateTimers(string longTimer, string diwaliTimer)
        {
            if (_rrTimerText != null) _rrTimerText.text = $"Resets in {longTimer}";
            if (_diwaliTimerText != null) _diwaliTimerText.text = diwaliTimer;
        }

        // ==================== 1. MATCH SETUP ====================
        public void OpenMatchSetup(MatchSetupConfig cfg)
        {
            var box = PrepareModalBox(ModalId.MatchSetup, 960f, 1460f, false);

            // Top bar inside setup
            var back = UiKit.CreateGlossyButton("BackBtn", box, string.Empty, "dark", 28f, () => Close());
            UiKit.SetAnchor(back.GetComponent<RectTransform>(), new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), Vector2.zero, new Vector2(88f, 88f));
            var arr = UiKit.CreateImage("Arr", back.transform, LudoArtFactory.GetBackArrowSprite(), Color.white);
            UiKit.SetAnchor(arr.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(46f, 46f));

            var coinPill = UiKit.CreatePanel("SetupCoins", box, "pill", false);
            UiKit.SetAnchor(coinPill.rectTransform, new Vector2(1, 1), new Vector2(1, 1), new Vector2(1, 1), Vector2.zero, new Vector2(260f, 80f));
            var ci = UiKit.CreateImage("Ic", coinPill.transform, LudoArtFactory.GetCoinSprite(), Color.white);
            UiKit.SetAnchor(ci.rectTransform, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(14f, 0f), new Vector2(52f, 52f));
            var ct = UiKit.CreateText("Val", coinPill.transform, _app.State.Data.Coins.ToString("N0"), 30f, Palette.TextLight);
            UiKit.SetAnchor(ct.rectTransform, new Vector2(0.3f, 0), new Vector2(1, 1), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);

            string artKey = cfg.Mode == GameMode.VsComputer ? "ai" : cfg.Mode == GameMode.LocalMultiplayer ? "local" : "snake";
            var hero = UiKit.CreateImage("SetupHero", box, LudoArtFactory.GetModeArtSprite(artKey), Color.white);
            UiKit.SetAnchor(hero.rectTransform, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0f, -60f), new Vector2(210f, 178f));

            string titleStr = cfg.Mode == GameMode.VsComputer ? "CLASSIC MATCH" : cfg.Mode == GameMode.LocalMultiplayer ? "LOCAL MULTIPLAYER" : "SNAKE & LADDER";
            var title = UiKit.CreateText("SetupTitle", box, titleStr, 54f, Palette.TextGold);
            UiKit.SetAnchor(title.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0f, -242f), new Vector2(0, 68f));

            var card = UiKit.CreatePanel("SetupCard", box, "navy", false);
            UiKit.SetAnchor(card.rectTransform, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0f, -326f), new Vector2(920f, 940f));

            // Player Count Section
            var l1 = UiKit.CreateText("LblP", card.transform, "SELECT PLAYERS", 28f, Palette.TextSoftBlue);
            UiKit.SetAnchor(l1.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0f, -26f), new Vector2(0, 42f));

            var pRow = UiKit.CreateRect("PlayerRow", card.transform);
            UiKit.SetAnchor(pRow, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0f, -80f), new Vector2(820f, 100f));
            var phlg = pRow.gameObject.AddComponent<UnityEngine.UI.HorizontalLayoutGroup>();
            phlg.spacing = 24f; phlg.childControlWidth = true; phlg.childControlHeight = true; phlg.childForceExpandWidth = true; phlg.childForceExpandHeight = true;

            for (int n = 2; n <= 4; n++)
            {
                int capturedN = n;
                UiKit.CreateGlossyButton($"P_{n}", pRow, $"{n} PLAYERS", cfg.PlayerCount == n ? "orange" : "blue", 30f, () =>
                {
                    cfg.PlayerCount = capturedN;
                    OpenMatchSetup(cfg);
                });
            }

            // Color Pick Section
            var l2 = UiKit.CreateText("LblC", card.transform, "SELECT TOKEN COLOR & SKIN", 28f, Palette.TextSoftBlue);
            UiKit.SetAnchor(l2.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0f, -220f), new Vector2(0, 42f));

            var cRow = UiKit.CreateRect("ColorRow", card.transform);
            UiKit.SetAnchor(cRow, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0f, -276f), new Vector2(820f, 132f));
            var chlg = cRow.gameObject.AddComponent<UnityEngine.UI.HorizontalLayoutGroup>();
            chlg.spacing = 24f; chlg.childControlWidth = true; chlg.childControlHeight = true; chlg.childForceExpandWidth = true; chlg.childForceExpandHeight = true;

            PlayerColor[] colors = { PlayerColor.Red, PlayerColor.Blue, PlayerColor.Yellow, PlayerColor.Green };
            foreach (var pc in colors)
            {
                var capturedC = pc;
                var cb = UiKit.CreateGlossyButton($"Col_{pc}", cRow, string.Empty, cfg.HumanColor == pc ? "orange" : "blue", 24f, () =>
                {
                    cfg.HumanColor = capturedC;
                    OpenMatchSetup(cfg);
                });
                var ic = UiKit.CreateImage("Tok", cb.transform, LudoArtFactory.GetTokenSprite("pin", pc), Color.white);
                UiKit.StretchFill(ic.rectTransform, 18f, 18f, 14f, 18f);
                ic.preserveAspect = true;
            }

            // Skin Carousel Row
            var sRow = UiKit.CreateRect("SkinRow", card.transform);
            UiKit.SetAnchor(sRow, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0f, -432f), new Vector2(820f, 136f));
            var shlg = sRow.gameObject.AddComponent<UnityEngine.UI.HorizontalLayoutGroup>();
            shlg.spacing = 14f; shlg.childControlWidth = true; shlg.childControlHeight = true; shlg.childForceExpandWidth = true; shlg.childForceExpandHeight = true;

            UiKit.CreateGlossyButton("PrevSkin", sRow, "<", "dark", 36f, () =>
            {
                cfg.SkinOffset = Mathf.Max(0, cfg.SkinOffset - 2);
                OpenMatchSetup(cfg);
            });

            int maxVis = Mathf.Min(4, GameCatalog.TokenSkins.Length - cfg.SkinOffset);
            for (int i = 0; i < maxVis; i++)
            {
                var sk = GameCatalog.TokenSkins[cfg.SkinOffset + i];
                bool owned = _app.State.OwnsToken(sk.Id);
                bool eq = _app.State.Data.EquippedToken == sk.Id;
                var sb = UiKit.CreateGlossyButton($"Skin_{sk.Id}", sRow, string.Empty, eq ? "orange" : "dark", 20f, () =>
                {
                    if (!owned) OpenItemPreview(false, sk.Id);
                    else { _app.State.EquipToken(sk.Id); OpenMatchSetup(cfg); }
                });
                var ic = UiKit.CreateImage("SkIc", sb.transform, LudoArtFactory.GetTokenSprite(sk.Id, cfg.HumanColor), Color.white);
                UiKit.StretchFill(ic.rectTransform, 14f, 14f, 12f, 20f);
                ic.preserveAspect = true;
                if (!owned)
                {
                    var lockTxt = UiKit.CreateText("Lock", sb.transform, "LOCKED", 16f, Palette.GoldBright);
                    UiKit.SetAnchor(lockTxt.rectTransform, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 0), new Vector2(0, 6f), new Vector2(0, 26f));
                }
            }

            UiKit.CreateGlossyButton("NextSkin", sRow, ">", "dark", 36f, () =>
            {
                cfg.SkinOffset = Mathf.Min(GameCatalog.TokenSkins.Length - 4, cfg.SkinOffset + 2);
                OpenMatchSetup(cfg);
            });

            // Entry Fee Section
            var l3 = UiKit.CreateText("LblFee", card.transform, "ENTRY FEE", 28f, Palette.TextSoftBlue);
            UiKit.SetAnchor(l3.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0f, -612f), new Vector2(0, 42f));

            var feeRow = UiKit.CreateRect("FeeRow", card.transform);
            UiKit.SetAnchor(feeRow, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0f, -670f), new Vector2(540f, 92f));

            var minus = UiKit.CreateGlossyButton("FeeMinus", feeRow, "-", "green", 44f, () =>
            {
                cfg.FeeIndex = Mathf.Max(0, cfg.FeeIndex - 1);
                OpenMatchSetup(cfg);
            });
            UiKit.SetAnchor(minus.GetComponent<RectTransform>(), new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0.5f), Vector2.zero, new Vector2(92f, 92f));

            var feeBox = UiKit.CreatePanel("FeeVal", feeRow, "pill", false);
            UiKit.SetAnchor(feeBox.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(316f, 88f));
            var feeTxt = UiKit.CreateText("Txt", feeBox.transform, $"{cfg.EntryFee:N0} COINS", 34f, Palette.TextGold);
            UiKit.StretchFill(feeTxt.rectTransform);

            var plus = UiKit.CreateGlossyButton("FeePlus", feeRow, "+", "green", 44f, () =>
            {
                cfg.FeeIndex = Mathf.Min(GameCatalog.EntryFees.Length - 1, cfg.FeeIndex + 1);
                OpenMatchSetup(cfg);
            });
            UiKit.SetAnchor(plus.GetComponent<RectTransform>(), new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(1, 0.5f), Vector2.zero, new Vector2(92f, 92f));

            if (_app.State.Data.Coins < cfg.EntryFee)
            {
                var warn = UiKit.CreateText("LowWarn", card.transform, "Not Enough Coins!", 28f, Palette.HighlightRed);
                UiKit.SetAnchor(warn.rectTransform, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0f, -776f), new Vector2(520f, 44f));
                var get500 = UiKit.CreateGlossyButton("Get500Btn", card.transform, "GET +500 FREE COINS", "blue", 28f, () =>
                {
                    _app.GrantCoins(500, "+500 Free Coins Collected!");
                    OpenMatchSetup(cfg);
                });
                UiKit.SetAnchor(get500.GetComponent<RectTransform>(), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0f, -826f), new Vector2(460f, 84f));
            }
            else
            {
                var potInfo = UiKit.CreateText("PotInfo", card.transform, $"Winner Pot: {cfg.EntryFee * cfg.PlayerCount:N0} Coins", 30f, Palette.HighlightGreen);
                UiKit.SetAnchor(potInfo.rectTransform, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0f, -802f), new Vector2(720f, 54f));
            }

            // Start Match Big Gold CTA
            var startBtn = UiKit.CreateGlossyButton("StartMatchBtn", box, "START MATCH", "gold", 44f, () => _app.StartConfiguredMatch(cfg));
            UiKit.SetAnchor(startBtn.GetComponent<RectTransform>(), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0f, 24f), new Vector2(680f, 132f));
        }

        // ==================== 2. REWARD RUSH ====================
        public void OpenRewardRush()
        {
            var box = PrepareModalBox(ModalId.RewardRush, 920f, 1280f, true);
            var sheet = UiKit.CreatePanel("RRSheet", box, "cream", false);
            UiKit.StretchFill(sheet.rectTransform, 0f, 0f, 40f, 0f);
            sheet.transform.SetAsFirstSibling();

            var ribbon = UiKit.CreateRedRibbon("RRRibbon", box, "REWARD RUSH", 780f, 102f, 44f);
            UiKit.SetAnchor(ribbon, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 0.5f), new Vector2(0f, -38f), new Vector2(780f, 102f));

            _rrTimerText = UiKit.CreateText("RRTimer", sheet.transform, "Resets in 11h 59m 54s", 30f, Palette.WarmSubText, TextAlignmentOptions.Center, FontStyles.Bold, false);
            UiKit.SetAnchor(_rrTimerText.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0f, -88f), new Vector2(0, 48f));

            var list = UiKit.CreateRect("Tiers", sheet.transform);
            UiKit.SetAnchor(list, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0f, -158f), new Vector2(820f, 780f));
            var vlg = list.gameObject.AddComponent<UnityEngine.UI.VerticalLayoutGroup>();
            vlg.spacing = 24f; vlg.childControlWidth = true; vlg.childControlHeight = true; vlg.childForceExpandWidth = true; vlg.childForceExpandHeight = true;

            var data = _app.State.Data;
            for (int rev = GameCatalog.RewardRushTiers.Length - 1; rev >= 0; rev--)
            {
                int tierIdx = rev;
                var tier = GameCatalog.RewardRushTiers[tierIdx];
                bool claimed = data.RewardRushClaimed.Contains(tierIdx);
                bool unlocked = tierIdx <= data.RewardRushUnlocked;

                string style = claimed ? "dark" : "blue";
                var row = UiKit.CreatePanel($"Tier_{tierIdx}", list, style, false);
                var coinIc = UiKit.CreateImage("Coin", row.transform, LudoArtFactory.GetCoinSprite(), Color.white);
                UiKit.SetAnchor(coinIc.rectTransform, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(36f, 0f), new Vector2(74f, 74f));

                var amtTxt = UiKit.CreateText("Amt", row.transform, $"{tier.Coins:N0} COINS", 40f, claimed ? Palette.TextSoftBlue : Palette.TextLight, TextAlignmentOptions.Left);
                UiKit.SetAnchor(amtTxt.rectTransform, new Vector2(0, 0.5f), new Vector2(1, 0.5f), new Vector2(0, 0.5f), new Vector2(132f, 0f), new Vector2(-360f, 72f));

                if (claimed)
                {
                    var st = UiKit.CreateText("Claimed", row.transform, "CLAIMED", 28f, Palette.HighlightGreen, TextAlignmentOptions.Right);
                    UiKit.SetAnchor(st.rectTransform, new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-34f, 0f), new Vector2(220f, 56f));
                }
                else if (unlocked)
                {
                    var claimBtn = UiKit.CreateGlossyButton("ClaimBtn", row.transform, "CLAIM", "gold", 30f, () =>
                    {
                        data.RewardRushClaimed.Add(tierIdx);
                        _app.GrantCoins(tier.Coins, null);
                        OpenCongrats("REWARD CLAIMED", $"+{tier.Coins:N0} COINS", false);
                    });
                    UiKit.SetAnchor(claimBtn.GetComponent<RectTransform>(), new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-24f, 0f), new Vector2(220f, 92f));
                }
                else
                {
                    var lk = UiKit.CreateText("Locked", row.transform, $"LOCKED ({tier.AdsNeeded} AD)", 25f, Palette.GoldSoft, TextAlignmentOptions.Right);
                    UiKit.SetAnchor(lk.rectTransform, new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-30f, 0f), new Vector2(260f, 56f));
                }
            }

            var watchBtn = UiKit.CreateGlossyButton("WatchRRBtn", sheet.transform, "WATCH AD TO UNLOCK NEXT", "gold", 32f, () =>
            {
                if (data.RewardRushUnlocked < GameCatalog.RewardRushTiers.Length - 1)
                {
                    data.RewardRushUnlocked++;
                    _app.State.Save();
                    SfxManager.Instance?.Play(SfxId.Coin);
                    _app.ShowToast("Next Reward Rush Tier Unlocked!");
                    OpenRewardRush();
                }
                else
                {
                    _app.ShowToast("All tiers unlocked — tap CLAIM!");
                }
            });
            UiKit.SetAnchor(watchBtn.GetComponent<RectTransform>(), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0f, 88f), new Vector2(680f, 114f));

            var note = UiKit.CreateText("RRNote", sheet.transform, "Unlock tiers to claim bonus coins every day!", 24f, Palette.WarmSubText, TextAlignmentOptions.Center, FontStyles.Bold, false);
            UiKit.SetAnchor(note.rectTransform, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 0), new Vector2(0f, 24f), new Vector2(-24f, 44f));
        }

        // ==================== 3. DAILY REWARDS ====================
        public void OpenDailyRewards()
        {
            var box = PrepareModalBox(ModalId.DailyRewards, 940f, 1260f, true);
            var panel = UiKit.CreatePanel("DailyBg", box, "navy", false);
            UiKit.StretchFill(panel.rectTransform, 0f, 0f, 48f, 0f);
            panel.transform.SetAsFirstSibling();

            var ribbon = UiKit.CreateRedRibbon("DailyRibbon", box, "DAILY REWARDS", 780f, 102f, 44f);
            UiKit.SetAnchor(ribbon, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 0.5f), new Vector2(0f, -44f), new Vector2(780f, 102f));

            var gridRt = UiKit.CreateRect("DailyGrid6", panel.transform);
            UiKit.SetAnchor(gridRt, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0f, -100f), new Vector2(860f, 640f));
            var glg = gridRt.gameObject.AddComponent<UnityEngine.UI.GridLayoutGroup>();
            glg.constraint = UnityEngine.UI.GridLayoutGroup.Constraint.FixedColumnCount;
            glg.constraintCount = 3;
            glg.cellSize = new Vector2(268f, 300f);
            glg.spacing = new Vector2(24f, 24f);
            glg.childAlignment = TextAnchor.MiddleCenter;

            string[] labels = { "TODAY", "TOMORROW", "DAY 03", "DAY 04", "DAY 05", "DAY 06" };
            for (int i = 0; i < 6; i++)
            {
                int day = i + 1;
                int amt = GameCatalog.DailyRewardAmounts[i];
                bool claimed = _app.State.Data.DailyClaimed.Contains(day);
                string style = claimed ? "dark" : (i == 0 ? "gold" : i == 1 ? "purple" : "blue");

                var btn = UiKit.CreateGlossyButton($"Day_{day}", gridRt, string.Empty, style, 26f, () => ClaimDaily(day));
                var lt = UiKit.CreateText("Lbl", btn.transform, labels[i], 26f, i == 0 && !claimed ? Palette.WarmBrownText : Palette.TextLight, TextAlignmentOptions.Center, FontStyles.Bold, !(i == 0 && !claimed));
                UiKit.SetAnchor(lt.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0, -16f), new Vector2(0, 42f));

                var ic = UiKit.CreateImage("Ic", btn.transform, i < 3 ? LudoArtFactory.GetCoinSprite() : LudoArtFactory.GetCoinStackSprite(), Color.white);
                UiKit.SetAnchor(ic.rectTransform, new Vector2(0.5f, 0.52f), new Vector2(0.5f, 0.52f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(118f, 118f));

                var pill = UiKit.CreatePanel("AmtPill", btn.transform, "pill", false);
                UiKit.SetAnchor(pill.rectTransform, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 18f), new Vector2(210f, 54f));
                var at = UiKit.CreateText("Amt", pill.transform, claimed ? "CLAIMED" : $"+{amt}", 26f, claimed ? Palette.HighlightGreen : Palette.TextGold);
                UiKit.StretchFill(at.rectTransform);
            }

            // Day 7 Mega Card
            bool d7Claimed = _app.State.Data.DailyClaimed.Contains(7);
            var day7 = UiKit.CreateGlossyButton("Day7Card", panel.transform, string.Empty, d7Claimed ? "dark" : "gold", 30f, () => ClaimDaily(7));
            UiKit.SetAnchor(day7.GetComponent<RectTransform>(), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0f, 114f), new Vector2(852f, 290f));
            var d7Title = UiKit.CreateText("D7Title", day7.transform, d7Claimed ? "DAY 07 — CLAIMED" : "DAY 07 GRAND SURPRISE", 32f, d7Claimed ? Palette.HighlightGreen : Palette.WarmBrownText, TextAlignmentOptions.Center, FontStyles.Bold, d7Claimed);
            UiKit.SetAnchor(d7Title.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0, -16f), new Vector2(0, 48f));

            var d7Row = UiKit.CreateRect("D7Items", day7.transform);
            UiKit.SetAnchor(d7Row, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 0), new Vector2(0, 26f), new Vector2(-48f, 196f));
            var d7h = d7Row.gameObject.AddComponent<UnityEngine.UI.HorizontalLayoutGroup>();
            d7h.spacing = 18f; d7h.childControlWidth = true; d7h.childControlHeight = true; d7h.childForceExpandWidth = true; d7h.childForceExpandHeight = true;

            void D7Item(Sprite spr, string sub)
            {
                var it = UiKit.CreateRect("Item", d7Row);
                var img = UiKit.CreateImage("Ic", it, spr, Color.white);
                UiKit.SetAnchor(img.rectTransform, new Vector2(0.5f, 0.65f), new Vector2(0.5f, 0.65f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(114f, 114f));
                img.preserveAspect = true;
                var txt = UiKit.CreateText("Sub", it, sub, 26f, d7Claimed ? Palette.TextLight : Palette.WarmBrownText, TextAlignmentOptions.Center, FontStyles.Bold, d7Claimed);
                UiKit.SetAnchor(txt.rectTransform, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 0), Vector2.zero, new Vector2(0, 44f));
            }
            D7Item(LudoArtFactory.GetCoinStackSprite(), "+3,000 Coins");
            D7Item(LudoArtFactory.GetNoAdsSprite(), "3 Days No Ads");
            D7Item(LudoArtFactory.GetTokenSprite("balloon", PlayerColor.Red), "Balloon Pawn");

            var subNote = UiKit.CreateText("DailyNote", panel.transform, "Log in 7 days straight for the awesome grand surprise!", 25f, Palette.TextSoftBlue);
            UiKit.SetAnchor(subNote.rectTransform, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 0), new Vector2(0f, 34f), new Vector2(-24f, 52f));
        }

        private void ClaimDaily(int day)
        {
            if (_app.State.Data.DailyClaimed.Contains(day))
            {
                _app.ShowToast("Already claimed this day!");
                return;
            }
            _app.State.Data.DailyClaimed.Add(day);
            if (day == 7)
            {
                _app.State.Data.NoAdsDays += 3;
                _app.State.UnlockAndEquipToken("balloon");
                _app.GrantCoins(3000, null);
                OpenCongrats("DAY 07 SURPRISE!", "+3,000 + BALLOON PAWN", false);
            }
            else
            {
                int amt = GameCatalog.DailyRewardAmounts[day - 1];
                _app.GrantCoins(amt, null);
                OpenCongrats($"DAY 0{day} REWARD", $"+{amt:N0} COINS", false);
            }
        }

        // ==================== 4. DIWALI SPECIAL ====================
        public void OpenDiwaliSpecial()
        {
            var box = PrepareModalBox(ModalId.DiwaliSpecial, 920f, 1180f, true);
            var frame = UiKit.CreatePanel("DiwaliFrame", box, "diwali", false);
            UiKit.StretchFill(frame.rectTransform, 0f, 0f, 0f, 180f);
            frame.transform.SetAsFirstSibling();

            var title = UiKit.CreateText("DiwaliTitle", frame.transform, "DIWALI\n<size=38>SPECIAL BUNDLE</size>", 74f, Palette.GoldBright);
            UiKit.SetAnchor(title.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0f, -46f), new Vector2(-40f, 180f));

            var itemsPanel = UiKit.CreatePanel("DiwaliItems", frame.transform, "pill", false);
            UiKit.SetAnchor(itemsPanel.rectTransform, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0f, -264f), new Vector2(820f, 300f));
            var hlg = itemsPanel.gameObject.AddComponent<UnityEngine.UI.HorizontalLayoutGroup>();
            hlg.spacing = 20f; hlg.padding = new RectOffset(24, 24, 24, 24);
            hlg.childControlWidth = true; hlg.childControlHeight = true; hlg.childForceExpandWidth = true; hlg.childForceExpandHeight = true;

            void AddDiwaliItem(Sprite spr, string name)
            {
                var it = UiKit.CreateRect(name, itemsPanel.transform);
                var ic = UiKit.CreateImage("Ic", it, spr, Color.white);
                UiKit.SetAnchor(ic.rectTransform, new Vector2(0.5f, 0.62f), new Vector2(0.5f, 0.62f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(144f, 144f));
                ic.preserveAspect = true;
                var lb = UiKit.CreateText("Lb", it, name, 26f, Palette.GoldSoft);
                UiKit.SetAnchor(lb.rectTransform, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 0), Vector2.zero, new Vector2(0, 48f));
            }
            AddDiwaliItem(LudoArtFactory.GetTokenSprite("lantern", PlayerColor.Blue), "Lamp Pawn");
            AddDiwaliItem(LudoArtFactory.GetDiceSprite("diwali", 6), "Diwali Dice");
            AddDiwaliItem(LudoArtFactory.GetTokenSprite("diya", PlayerColor.Red), "Dia Pawn");

            var bonusRow = UiKit.CreateRect("BonusRow", frame.transform);
            UiKit.SetAnchor(bonusRow, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0f, 134f), new Vector2(820f, 240f));
            var bhlg = bonusRow.gameObject.AddComponent<UnityEngine.UI.HorizontalLayoutGroup>();
            bhlg.spacing = 26f; bhlg.childControlWidth = true; bhlg.childControlHeight = true; bhlg.childForceExpandWidth = true; bhlg.childForceExpandHeight = true;

            void AddBonus(Sprite spr, string txt)
            {
                var card = UiKit.CreatePanel("BonusCard", bonusRow, "navy", false);
                var ic = UiKit.CreateImage("Ic", card.transform, spr, Color.white);
                UiKit.SetAnchor(ic.rectTransform, new Vector2(0.5f, 0.64f), new Vector2(0.5f, 0.64f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(108f, 108f));
                var lb = UiKit.CreateText("Lb", card.transform, txt, 30f, Palette.TextLight);
                UiKit.SetAnchor(lb.rectTransform, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 0), new Vector2(0, 16f), new Vector2(0, 50f));
            }
            AddBonus(LudoArtFactory.GetNoAdsSprite(), "BONUS: 3 Days No Ads");
            AddBonus(LudoArtFactory.GetCoinStackSprite(), "BONUS: 6,000 Coins");

            _diwaliTimerText = UiKit.CreateText("DiwaliTimer", frame.transform, "24h : 30m : 10s", 32f, Palette.GoldBright);
            UiKit.SetAnchor(_diwaliTimerText.rectTransform, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 0), new Vector2(0f, 44f), new Vector2(0, 52f));

            var cta = UiKit.CreateGlossyButton("BuyDiwaliBtn", box, "CLAIM BUNDLE  $0.99", "gold", 38f, () =>
            {
                _app.State.UnlockAndEquipToken("lantern");
                _app.State.UnlockAndEquipToken("diya");
                _app.State.UnlockAndEquipDice("diwali");
                _app.State.Data.NoAdsDays += 3;
                _app.GrantCoins(6000, null);
                OpenCongrats("DIWALI SPECIAL!", "DIWALI SET + 6,000", false);
            });
            UiKit.SetAnchor(cta.GetComponent<RectTransform>(), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0f, 18f), new Vector2(660f, 130f));
        }

        // ==================== 5. RENEW NO ADS ====================
        public void OpenRenewNoAds()
        {
            var box = PrepareModalBox(ModalId.RenewNoAds, 920f, 1080f, true);
            var card = UiKit.CreatePanel("RenewCard", box, "navy", false);
            UiKit.StretchFill(card.rectTransform, 0f, 0f, 160f, 160f);
            card.transform.SetAsFirstSibling();

            var tv = UiKit.CreateImage("RetroTV", box, LudoArtFactory.GetRetroTvSprite(), Color.white);
            UiKit.SetAnchor(tv.rectTransform, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0f, 16f), new Vector2(260f, 192f));

            var ribbon = UiKit.CreateRedRibbon("RenewRibbon", box, "RENEW NO AD!", 760f, 96f, 42f);
            UiKit.SetAnchor(ribbon, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 0.5f), new Vector2(0f, -180f), new Vector2(760f, 96f));

            var headline = UiKit.CreateText("Headline", card.transform, "AD FREE DAYS ARE ALMOST OVER!\n<size=46><color=#FFE629>SAVE 50% TODAY</color></size>", 30f, Palette.TextSoftBlue);
            UiKit.SetAnchor(headline.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0f, -92f), new Vector2(-40f, 118f));

            var comp = UiKit.CreateRect("Compare", card.transform);
            UiKit.SetAnchor(comp, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -72f), new Vector2(820f, 410f));
            var hlg = comp.gameObject.AddComponent<UnityEngine.UI.HorizontalLayoutGroup>();
            hlg.spacing = 24f; hlg.childControlWidth = true; hlg.childControlHeight = true; hlg.childForceExpandWidth = true; hlg.childForceExpandHeight = true;

            void Side(string style, string top, string mid, string sub)
            {
                var p = UiKit.CreatePanel(top, comp, style, false);
                var t1 = UiKit.CreateText("T1", p.transform, top, 30f, Palette.TextLight);
                UiKit.SetAnchor(t1.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0, -18f), new Vector2(0, 48f));
                var ic = UiKit.CreateImage("Ic", p.transform, LudoArtFactory.GetNoAdsSprite(), style == "silver" ? Palette.SilverMid : Color.white);
                UiKit.SetAnchor(ic.rectTransform, new Vector2(0.5f, 0.54f), new Vector2(0.5f, 0.54f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(146f, 146f));
                var t2 = UiKit.CreateText("T2", p.transform, mid + "\n<size=24>" + sub + "</size>", 38f, Palette.TextLight);
                UiKit.SetAnchor(t2.rectTransform, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 0), new Vector2(0, 20f), new Vector2(0, 96f));
            }
            Side("silver", "CURRENT", "1 DAY LEFT", "Standard Plan");
            Side("orange", "EXTEND!", "+5 DAYS", "50% OFF — $0.21");

            var cta = UiKit.CreateGlossyButton("RenewCta", box, "EXTEND 5 DAYS  $0.21", "green", 38f, () =>
                _app.BuyPack("Renew No Ads", 0, 5, "5 DAYS NO ADS"));
            UiKit.SetAnchor(cta.GetComponent<RectTransform>(), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0f, 16f), new Vector2(640f, 124f));
        }

        // ==================== 6. FACEBOOK GROUP ====================
        public void OpenFacebookGroup()
        {
            var box = PrepareModalBox(ModalId.FacebookGroup, 880f, 940f, true);
            var card = UiKit.CreatePanel("FBCard", box, "blue", false);
            UiKit.StretchFill(card.rectTransform, 0f, 0f, 0f, 170f);
            card.transform.SetAsFirstSibling();

            var ic = UiKit.CreateImage("CoinStack", card.transform, LudoArtFactory.GetCoinStackSprite(), Color.white);
            UiKit.SetAnchor(ic.rectTransform, new Vector2(0.5f, 0.72f), new Vector2(0.5f, 0.72f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(220f, 220f));

            var msg = UiKit.CreateText("FBMsg", card.transform, "<color=#FFE629>JOIN</color>\nLUDO VIBE COMMUNITY\n<color=#FFE629>GET +500 COINS!</color>", 48f, Palette.TextLight);
            UiKit.SetAnchor(msg.rectTransform, new Vector2(0, 0.20f), new Vector2(1, 0.52f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-48f, 0f));

            var sub = UiKit.CreateText("FBSub", card.transform, "Connect with players & receive free community gifts!", 26f, Palette.TextSoftBlue);
            UiKit.SetAnchor(sub.rectTransform, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 0), new Vector2(0f, 34f), new Vector2(-40f, 52f));

            var btn = UiKit.CreateGlossyButton("FBJoinBtn", box, _app.State.Data.FbClaimed ? "ALREADY JOINED" : "JOIN & CLAIM +500", "gold", 36f, () =>
            {
                if (_app.State.Data.FbClaimed) { _app.ShowToast("Already claimed FB Group bonus!"); Close(); return; }
                _app.State.Data.FbClaimed = true;
                _app.GrantCoins(500, null);
                OpenCongrats("WELCOME TO COMMUNITY", "+500 COINS", false);
            });
            UiKit.SetAnchor(btn.GetComponent<RectTransform>(), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0f, 16f), new Vector2(640f, 128f));
        }

        // ==================== 7. SPECIAL 50K COIN OFFER ====================
        public void OpenCoinOffer()
        {
            var box = PrepareModalBox(ModalId.CoinOffer, 900f, 1020f, true);
            var card = UiKit.CreatePanel("ChestCard", box, "purple", false);
            UiKit.StretchFill(card.rectTransform, 0f, 0f, 52f, 168f);
            card.transform.SetAsFirstSibling();

            var ribbon = UiKit.CreateRedRibbon("OfferRibbon", box, "SPECIAL COIN OFFER", 740f, 92f, 36f);
            UiKit.SetAnchor(ribbon, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 0.5f), new Vector2(0f, -48f), new Vector2(740f, 92f));

            var amt = UiKit.CreateText("ChestAmt", card.transform, "50,000 COINS", 64f, Palette.GoldBright);
            UiKit.SetAnchor(amt.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0f, -96f), new Vector2(0, 88f));

            var chest = UiKit.CreateImage("ChestHero", card.transform, LudoArtFactory.GetTreasureChestSprite(), Color.white);
            UiKit.SetAnchor(chest.rectTransform, new Vector2(0.5f, 0.42f), new Vector2(0.5f, 0.42f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(440f, 440f));

            var btn = UiKit.CreateGlossyButton("BuyChestBtn", box, "SAVE 54%  —  $0.21", "green", 38f, () =>
                _app.BuyPack("50,000 Coin Chest", 50000, 0, "50,000 COINS"));
            UiKit.SetAnchor(btn.GetComponent<RectTransform>(), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0f, 18f), new Vector2(620f, 128f));
        }

        // ==================== 8. DAILY SPIN WHEEL ====================
        public void OpenDailySpin()
        {
            var box = PrepareModalBox(ModalId.DailySpin, 920f, 1140f, true);
            var bg = UiKit.CreatePanel("SpinPanel", box, "navy", false);
            UiKit.StretchFill(bg.rectTransform, 0f, 0f, 48f, 0f);
            bg.transform.SetAsFirstSibling();

            var ribbon = UiKit.CreateRedRibbon("SpinRibbon", box, "DAILY SPIN", 700f, 98f, 46f);
            UiKit.SetAnchor(ribbon, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 0.5f), new Vector2(0f, -44f), new Vector2(700f, 98f));

            var wheelImg = UiKit.CreateImage("SpinWheel", bg.transform, LudoArtFactory.GetSpinWheelSprite(), Color.white);
            RectTransform wheelRt = wheelImg.rectTransform;
            UiKit.SetAnchor(wheelRt, new Vector2(0.5f, 0.54f), new Vector2(0.5f, 0.54f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(660f, 660f));
            wheelRt.localRotation = Quaternion.Euler(0f, 0f, _wheelAngle);

            // Slice Prize Labels around the wheel
            var prizes = GameCatalog.SpinWheelPrizes;
            float step = 360f / prizes.Length;
            for (int i = 0; i < prizes.Length; i++)
            {
                float deg = -i * step;
                float rad = (90f + deg) * Mathf.Deg2Rad;
                var lt = UiKit.CreateText($"P_{i}", wheelRt, prizes[i].Coins.ToString(), 32f, Palette.TextLight);
                UiKit.SetAnchor(lt.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                    new Vector2(Mathf.Cos(rad) * 204f, Mathf.Sin(rad) * 204f), new Vector2(130f, 54f));
                lt.rectTransform.localRotation = Quaternion.Euler(0f, 0f, deg);
            }

            // Red Pointer at Top
            var ptr = UiKit.CreatePanel("Pointer", bg.transform, "red", false);
            UiKit.SetAnchor(ptr.rectTransform, new Vector2(0.5f, 0.54f), new Vector2(0.5f, 0.54f), new Vector2(0.5f, 0.5f), new Vector2(0f, 336f), new Vector2(66f, 76f));
            var ptrTxt = UiKit.CreateText("V", ptr.transform, "V", 36f, Palette.GoldBright);
            UiKit.StretchFill(ptrTxt.rectTransform);

            var spinBtn = UiKit.CreateGlossyButton("SpinGoBtn", bg.transform, "SPIN NOW!", "gold", 42f, null);
            UiKit.SetAnchor(spinBtn.GetComponent<RectTransform>(), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0f, 44f), new Vector2(560f, 124f));
            spinBtn.onClick.AddListener(() =>
            {
                if (_spinning) return;
                StartCoroutine(SpinWheelRoutine(wheelRt, spinBtn));
            });
        }

        private IEnumerator SpinWheelRoutine(RectTransform wheelRt, UnityEngine.UI.Button spinBtn)
        {
            _spinning = true;
            spinBtn.interactable = false;

            var prizes = GameCatalog.SpinWheelPrizes;
            int winIdx = Random.Range(0, prizes.Length);
            float step = 360f / prizes.Length;
            float targetAngle = _wheelAngle + 360f * 5f + ((winIdx * step - (_wheelAngle % 360f) + 360f) % 360f);
            float startAngle = _wheelAngle;
            int lastTick = -1;

            yield return Ease.Tween(3.4f, u =>
            {
                float cur = Mathf.Lerp(startAngle, targetAngle, u);
                if (wheelRt != null) wheelRt.localRotation = Quaternion.Euler(0f, 0f, cur);
                int tick = Mathf.FloorToInt(cur / step);
                if (tick != lastTick) { lastTick = tick; SfxManager.Instance?.Play(SfxId.Tick, 0.02f); }
            }, Ease.OutCubic, true);

            _wheelAngle = targetAngle % 360f;
            _spinning = false;
            int won = prizes[winIdx].Coins;
            _app.MarkSpinClaimed();
            _app.GrantCoins(won, null);
            OpenCongrats("DAILY SPIN WIN!", $"+{won:N0} COINS", false);
        }

        // ==================== 9. ITEM PREVIEW ====================
        public void OpenItemPreview(bool isDice, string id)
        {
            var box = PrepareModalBox(ModalId.ItemPreview, 860f, 940f, true);
            var card = UiKit.CreatePanel("PreviewCard", box, "cream", false);
            UiKit.StretchFill(card.rectTransform);
            card.transform.SetAsFirstSibling();

            string itemName;
            int req;
            bool owned, equipped;
            string progKey;

            if (isDice)
            {
                var dk = GameCatalog.FindDice(id);
                itemName = dk.DisplayName; req = dk.AdsRequired;
                owned = _app.State.OwnsDice(id); equipped = _app.State.Data.EquippedDice == id;
                progKey = "d_" + id;
            }
            else
            {
                var sk = GameCatalog.FindToken(id);
                itemName = sk.DisplayName; req = sk.AdsRequired;
                owned = _app.State.OwnsToken(id); equipped = _app.State.Data.EquippedToken == id;
                progKey = "t_" + id;
            }
            int prog = _app.State.GetAdProgress(progKey);

            var title = UiKit.CreateText("ItemTitle", card.transform, itemName, 54f, Palette.WarmBrownText, TextAlignmentOptions.Center, FontStyles.Bold, false);
            UiKit.SetAnchor(title.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0f, -44f), new Vector2(0, 74f));

            if (isDice)
            {
                var di = UiKit.CreateImage("BigDice", card.transform, LudoArtFactory.GetDiceSprite(id, 6), Color.white);
                UiKit.SetAnchor(di.rectTransform, new Vector2(0.5f, 0.52f), new Vector2(0.5f, 0.52f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(340f, 340f));
            }
            else
            {
                var grid = UiKit.CreateRect("Grid4", card.transform);
                UiKit.SetAnchor(grid, new Vector2(0.5f, 0.54f), new Vector2(0.5f, 0.54f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(460f, 460f));
                var g = grid.gameObject.AddComponent<UnityEngine.UI.GridLayoutGroup>();
                g.constraint = UnityEngine.UI.GridLayoutGroup.Constraint.FixedColumnCount;
                g.constraintCount = 2; g.cellSize = new Vector2(204f, 204f); g.spacing = new Vector2(36f, 36f); g.childAlignment = TextAnchor.MiddleCenter;

                PlayerColor[] cols = { PlayerColor.Green, PlayerColor.Blue, PlayerColor.Red, PlayerColor.Yellow };
                foreach (var pc in cols)
                {
                    var img = UiKit.CreateImage($"P_{pc}", grid, LudoArtFactory.GetTokenSprite(id, pc), Color.white);
                    img.preserveAspect = true;
                }
            }

            string btnStyle = equipped ? "green" : owned ? "blue" : "gold";
            string btnTxt = equipped ? "EQUIPPED" : owned ? "EQUIP NOW" : $"WATCH AD ({prog}/{req})";
            var cta = UiKit.CreateGlossyButton("ItemCta", card.transform, btnTxt, btnStyle, 36f, () =>
            {
                if (equipped) { Close(); return; }
                if (owned)
                {
                    if (isDice) _app.State.EquipDice(id); else _app.State.EquipToken(id);
                    SfxManager.Instance?.Play(SfxId.Coin);
                    _app.ShowToast($"Equipped {itemName}!");
                    _app.RefreshAllViews();
                    Close(true);
                    return;
                }
                int next = _app.State.IncrementAdProgress(progKey);
                if (next >= req)
                {
                    if (isDice) _app.State.UnlockAndEquipDice(id); else _app.State.UnlockAndEquipToken(id);
                    _app.RefreshAllViews();
                    OpenCongrats("YOU UNLOCKED", itemName.ToUpperInvariant(), false);
                }
                else
                {
                    SfxManager.Instance?.Play(SfxId.Coin);
                    _app.ShowToast($"Ad watched ({next}/{req})!");
                    _app.RefreshAllViews();
                    OpenItemPreview(isDice, id);
                }
            });
            UiKit.SetAnchor(cta.GetComponent<RectTransform>(), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0f, 44f), new Vector2(680f, 124f));
        }

        // ==================== 10. CONGRATULATIONS ====================
        public void OpenCongrats(string subtitle, string rewardLabel, bool isNoAds)
        {
            SfxManager.Instance?.Play(SfxId.Win);
            var box = PrepareModalBox(ModalId.Congrats, 920f, 1020f, false);

            var ribbon = UiKit.CreateRedRibbon("CongratsRibbon", box, "CONGRATULATIONS!", 840f, 108f, 46f);
            UiKit.SetAnchor(ribbon, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), Vector2.zero, new Vector2(840f, 108f));

            var sub = UiKit.CreateText("Sub", box, subtitle, 34f, Palette.TextSoftBlue);
            UiKit.SetAnchor(sub.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0f, -126f), new Vector2(0, 52f));

            var rays = UiKit.CreateImage("Rays", box, LudoArtFactory.GetSunburstSprite("sun_congrats", new Color(1f, 0.9f, 0.36f, 0.34f), Color.clear, true), Color.white);
            UiKit.SetAnchor(rays.rectTransform, new Vector2(0.5f, 0.54f), new Vector2(0.5f, 0.54f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(540f, 540f));

            var graphic = UiKit.CreateImage("Graphic", box, isNoAds ? LudoArtFactory.GetNoAdsSprite() : LudoArtFactory.GetCoinStackSprite(), Color.white);
            UiKit.SetAnchor(graphic.rectTransform, new Vector2(0.5f, 0.54f), new Vector2(0.5f, 0.54f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(300f, 300f));

            var amt = UiKit.CreateText("Amount", box, rewardLabel, 60f, Palette.GoldBright);
            UiKit.SetAnchor(amt.rectTransform, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 0), new Vector2(0f, 194f), new Vector2(0, 86f));

            var btn = UiKit.CreateGlossyButton("CollectBtn", box, "COLLECT", "gold", 42f, () => Close());
            UiKit.SetAnchor(btn.GetComponent<RectTransform>(), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0f, 24f), new Vector2(580f, 128f));
        }

        // ==================== 11. PLAYER PROFILE ====================
        public void OpenProfile()
        {
            var box = PrepareModalBox(ModalId.Profile, 880f, 920f, true);
            var card = UiKit.CreatePanel("ProfileCard", box, "navy", false);
            UiKit.StretchFill(card.rectTransform);
            card.transform.SetAsFirstSibling();

            var title = UiKit.CreateText("Title", card.transform, "PLAYER PROFILE", 48f, Palette.TextGold);
            UiKit.SetAnchor(title.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0f, -34f), new Vector2(0, 68f));

            int selectedAvatar = _app.State.Data.AvatarIndex;
            var avRow = UiKit.CreateRect("AvChoices", card.transform);
            UiKit.SetAnchor(avRow, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0f, -138f), new Vector2(780f, 180f));
            var hlg = avRow.gameObject.AddComponent<UnityEngine.UI.HorizontalLayoutGroup>();
            hlg.spacing = 24f; hlg.childControlWidth = true; hlg.childControlHeight = true; hlg.childForceExpandWidth = true; hlg.childForceExpandHeight = true;

            var avBorders = new List<UnityEngine.UI.Image>();
            for (int i = 0; i < 4; i++)
            {
                int idx = i;
                var b = UiKit.CreateGlossyButton($"Av_{i}", avRow, string.Empty, i == selectedAvatar ? "orange" : "dark", 20f, () =>
                {
                    selectedAvatar = idx;
                    for (int k = 0; k < avBorders.Count; k++)
                        avBorders[k].sprite = LudoArtFactory.GetButtonSprite(k == selectedAvatar ? "orange" : "dark");
                });
                avBorders.Add(b.GetComponent<UnityEngine.UI.Image>());
                var img = UiKit.CreateImage("Portrait", b.transform, LudoArtFactory.GetAvatarSprite(i, true), Color.white);
                UiKit.StretchFill(img.rectTransform, 10f, 10f, 10f, 14f);
                img.preserveAspect = true;
            }

            // TMP_InputField for player name
            var inputBg = UiKit.CreatePanel("NameInputBg", card.transform, "pill", true);
            UiKit.SetAnchor(inputBg.rectTransform, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0f, -372f), new Vector2(760f, 108f));
            var input = inputBg.gameObject.AddComponent<TMP_InputField>();
            input.characterLimit = 16;

            var textArea = UiKit.CreateRect("TextArea", inputBg.transform);
            UiKit.StretchFill(textArea, 24f, 24f, 12f, 12f);
            var inputTxt = UiKit.CreateText("Text", textArea, _app.State.Data.PlayerName, 36f, Palette.TextLight);
            UiKit.StretchFill(inputTxt.rectTransform);
            input.textViewport = textArea;
            input.textComponent = inputTxt;
            input.text = _app.State.Data.PlayerName;

            var stats = UiKit.CreateText("Stats", card.transform,
                $"WINS: <color=#FFE629>{_app.State.Data.Wins}</color>    •    MATCHES: <color=#FFE629>{_app.State.Data.Matches}</color>    •    NO ADS: <color=#23FB43>{_app.State.Data.NoAdsDays}d</color>",
                29f, Palette.TextSoftBlue);
            UiKit.SetAnchor(stats.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0f, -528f), new Vector2(-40f, 64f));

            var saveBtn = UiKit.CreateGlossyButton("SaveProfileBtn", card.transform, "SAVE PROFILE", "gold", 38f, () =>
            {
                _app.State.SetProfile(input.text, selectedAvatar);
                _app.RefreshAllViews();
                _app.ShowToast("Profile Saved!");
                Close(true);
            });
            UiKit.SetAnchor(saveBtn.GetComponent<RectTransform>(), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0f, 52f), new Vector2(660f, 124f));
        }

        // ==================== 12. SETTINGS & PAUSE ====================
        public void OpenSettings(bool inMatch)
        {
            var box = PrepareModalBox(ModalId.Settings, 900f, inMatch ? 1240f : 1060f, true);
            var card = UiKit.CreatePanel("SettingsCard", box, "navy", false);
            UiKit.StretchFill(card.rectTransform);
            card.transform.SetAsFirstSibling();

            var title = UiKit.CreateText("Title", card.transform, inMatch ? "PAUSED & SETTINGS" : "SETTINGS", 48f, Palette.TextGold);
            UiKit.SetAnchor(title.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0f, -34f), new Vector2(0, 68f));

            // Sound Toggle Row
            var sfxRow = UiKit.CreatePanel("SfxToggleRow", card.transform, "pill", false);
            UiKit.SetAnchor(sfxRow.rectTransform, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0f, -124f), new Vector2(800f, 104f));
            var sfxLbl = UiKit.CreateText("Lbl", sfxRow.transform, "Master Sound", 34f, Palette.TextLight, TextAlignmentOptions.Left);
            UiKit.SetAnchor(sfxLbl.rectTransform, new Vector2(0, 0.5f), new Vector2(0.6f, 0.5f), new Vector2(0, 0.5f), new Vector2(30f, 0f), new Vector2(0, 60f));
            bool soundOn = _app.State.Data.SoundOn;
            var sfxBtn = UiKit.CreateGlossyButton("SoundToggle", sfxRow.transform, soundOn ? "ON" : "OFF", soundOn ? "green" : "red", 32f, () =>
            {
                _app.ToggleSound();
                OpenSettings(inMatch);
            });
            UiKit.SetAnchor(sfxBtn.GetComponent<RectTransform>(), new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-24f, 0f), new Vector2(180f, 76f));

            // Music & SFX Volume Sliders (bound to SfxManager gain layer)
            BuildVolumeSlider(card.transform, "Music Volume", -254f, _app.State.Data.MusicVolume, v => _app.SetMusicVolume(v));
            BuildVolumeSlider(card.transform, "SFX Volume",   -362f, _app.State.Data.SfxVolume,   v => _app.SetSfxVolume(v));

            // Arena Themes
            var themeLbl = UiKit.CreateText("ThemeLbl", card.transform, "LUDO ARENA THEME", 28f, Palette.TextSoftBlue);
            UiKit.SetAnchor(themeLbl.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0f, -482f), new Vector2(0, 44f));

            var themeRow = UiKit.CreateRect("ThemeRow", card.transform);
            UiKit.SetAnchor(themeRow, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0f, -536f), new Vector2(800f, 106f));
            var thlg = themeRow.gameObject.AddComponent<UnityEngine.UI.HorizontalLayoutGroup>();
            thlg.spacing = 20f; thlg.childControlWidth = true; thlg.childControlHeight = true; thlg.childForceExpandWidth = true; thlg.childForceExpandHeight = true;

            UiKit.CreateGlossyButton("ThemeBlue",  themeRow, "ROYAL BLUE", "blue",  27f, () => _app.SetArenaTheme(ArenaTheme.RoyalBlue));
            UiKit.CreateGlossyButton("ThemeRed",   themeRow, "CRIMSON",    "red",   27f, () => _app.SetArenaTheme(ArenaTheme.Crimson));
            UiKit.CreateGlossyButton("ThemeGreen", themeRow, "EMERALD",    "green", 27f, () => _app.SetArenaTheme(ArenaTheme.Emerald));

            // Quick LiveOps Shortcuts
            var shortRow = UiKit.CreateRect("ShortcutsRow", card.transform);
            UiKit.SetAnchor(shortRow, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0f, -680f), new Vector2(800f, 104f));
            var shlg = shortRow.gameObject.AddComponent<UnityEngine.UI.HorizontalLayoutGroup>();
            shlg.spacing = 22f; shlg.childControlWidth = true; shlg.childControlHeight = true; shlg.childForceExpandWidth = true; shlg.childForceExpandHeight = true;

            UiKit.CreateGlossyButton("GoDaily",  shortRow, "DAILY REWARDS",  "orange", 28f, OpenDailyRewards);
            UiKit.CreateGlossyButton("GoDiwali", shortRow, "DIWALI SPECIAL", "purple", 28f, OpenDiwaliSpecial);

            if (inMatch)
            {
                var resumeBtn = UiKit.CreateGlossyButton("ResumeBtn", card.transform, "RESUME MATCH", "green", 36f, () => Close());
                UiKit.SetAnchor(resumeBtn.GetComponent<RectTransform>(), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0f, 286f), new Vector2(760f, 110f));

                var restartBtn = UiKit.CreateGlossyButton("RestartBtn", card.transform, "RESTART MATCH", "blue", 34f, () =>
                {
                    Close(true);
                    _app.RestartActiveMatch();
                });
                UiKit.SetAnchor(restartBtn.GetComponent<RectTransform>(), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0f, 160f), new Vector2(760f, 106f));

                var leaveBtn = UiKit.CreateGlossyButton("LeaveBtn", card.transform, "LEAVE MATCH TO LOBBY", "red", 34f, () =>
                {
                    Close(true);
                    _app.LeaveActiveMatchToLobby();
                });
                UiKit.SetAnchor(leaveBtn.GetComponent<RectTransform>(), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0f, 38f), new Vector2(760f, 104f));
            }
            else
            {
                var doneBtn = UiKit.CreateGlossyButton("DoneBtn", card.transform, "DONE", "gold", 38f, () => Close());
                UiKit.SetAnchor(doneBtn.GetComponent<RectTransform>(), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0f, 54f), new Vector2(540f, 120f));
            }
        }

        private void BuildVolumeSlider(Transform parent, string label, float yOffset, float value, System.Action<float> onChanged)
        {
            var row = UiKit.CreatePanel($"Slider_{label}", parent, "pill", false);
            UiKit.SetAnchor(row.rectTransform, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0f, yOffset), new Vector2(800f, 88f));

            var lbl = UiKit.CreateText("Lbl", row.transform, label, 28f, Palette.TextLight, TextAlignmentOptions.Left);
            UiKit.SetAnchor(lbl.rectTransform, new Vector2(0, 0.5f), new Vector2(0.38f, 0.5f), new Vector2(0, 0.5f), new Vector2(26f, 0f), new Vector2(0, 56f));

            var sliderRt = UiKit.CreateRect("Slider", row.transform);
            UiKit.SetAnchor(sliderRt, new Vector2(0.40f, 0.5f), new Vector2(0.95f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(0f, 36f));

            var trackBg = UiKit.CreateImage("TrackBg", sliderRt, LudoArtFactory.GetRoundedPanelSprite("slider_bg", Palette.StageDark, Palette.StageDark, Palette.NeonBlue, 12f, 2f, 0f, default, false), Color.white, true, UnityEngine.UI.Image.Type.Sliced);
            UiKit.StretchFill(trackBg.rectTransform, 0, 0, 6, 6);

            var fillArea = UiKit.CreateRect("FillArea", sliderRt);
            UiKit.StretchFill(fillArea, 4, 4, 8, 8);
            var fillImg = UiKit.CreateImage("Fill", fillArea, LudoArtFactory.GetRoundedPanelSprite("slider_fill", Palette.GoldBright, Palette.GoldYellow, Palette.GoldSoft, 10f, 1f, 0f, default, false), Color.white, false, UnityEngine.UI.Image.Type.Sliced);
            UiKit.StretchFill(fillImg.rectTransform);

            var handleArea = UiKit.CreateRect("HandleArea", sliderRt);
            UiKit.StretchFill(handleArea, 18, 18, 0, 0);
            var handle = UiKit.CreateImage("Handle", handleArea, LudoArtFactory.GetCircleSprite(), Palette.GoldBright, true);
            handle.rectTransform.sizeDelta = new Vector2(46f, 46f);

            var slider = sliderRt.gameObject.AddComponent<UnityEngine.UI.Slider>();
            slider.fillRect = fillImg.rectTransform;
            slider.handleRect = handle.rectTransform;
            slider.minValue = 0f;
            slider.maxValue = 1f;
            slider.value = value;
            slider.onValueChanged.AddListener(v => onChanged?.Invoke(v));
        }

        // ==================== 13. VICTORY PODIUM ====================
        public void OpenVictory(GameMode mode, List<MatchRankingEntry> rankings, int humanPrize)
        {
            _lastVictoryMode = mode;
            _lastVictoryPrize = humanPrize;
            _victoryDoubled = false;

            var box = PrepareModalBox(ModalId.Victory, 920f, 1140f, false);
            var card = UiKit.CreatePanel("VictoryCard", box, "navy", false);
            UiKit.StretchFill(card.rectTransform, 0f, 0f, 54f, 0f);
            card.transform.SetAsFirstSibling();

            bool humanWon = rankings.Count > 0 && rankings[0].IsHuman;
            var ribbon = UiKit.CreateRedRibbon("VictoryRibbon", box, humanWon ? "VICTORY!" : "MATCH COMPLETE", 780f, 106f, 48f);
            UiKit.SetAnchor(ribbon, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 0.5f), new Vector2(0f, -48f), new Vector2(780f, 106f));

            var list = UiKit.CreateRect("PodiumList", card.transform);
            UiKit.SetAnchor(list, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0f, -108f), new Vector2(820f, 560f));
            var vlg = list.gameObject.AddComponent<UnityEngine.UI.VerticalLayoutGroup>();
            vlg.spacing = 20f; vlg.childControlWidth = true; vlg.childControlHeight = false; vlg.childForceExpandWidth = true;

            string[] ranks = { "#1", "#2", "#3", "#4" };
            for (int i = 0; i < rankings.Count; i++)
            {
                var r = rankings[i];
                var row = UiKit.CreatePanel($"Rank_{i}", list, i == 0 ? "orange" : "pill", false);
                row.rectTransform.sizeDelta = new Vector2(0f, 116f);

                var rk = UiKit.CreateText("Rk", row.transform, ranks[Mathf.Min(i, 3)], 42f, i == 0 ? Palette.GoldBright : Palette.TextSoftBlue);
                UiKit.SetAnchor(rk.rectTransform, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(22f, 0f), new Vector2(84f, 64f));

                var tok = UiKit.CreateImage("Tok", row.transform, LudoArtFactory.GetTokenSprite(_app.State.Data.EquippedToken, r.Color), Color.white);
                UiKit.SetAnchor(tok.rectTransform, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(114f, 0f), new Vector2(68f, 68f));
                tok.preserveAspect = true;

                var nm = UiKit.CreateText("Name", row.transform, r.Name, 34f, i == 0 ? Palette.GoldSoft : Palette.TextLight, TextAlignmentOptions.Left);
                UiKit.SetAnchor(nm.rectTransform, new Vector2(0, 0.5f), new Vector2(1, 0.5f), new Vector2(0, 0.5f), new Vector2(200f, 0f), new Vector2(-430f, 64f));

                var rw = UiKit.CreateText("Reward", row.transform, i == 0 ? $"+{r.Reward:N0}" : "—", 36f, Palette.GoldBright, TextAlignmentOptions.Right);
                UiKit.SetAnchor(rw.rectTransform, new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-28f, 0f), new Vector2(220f, 64f));
            }

            var btnRow = UiKit.CreateRect("VicBtns", card.transform);
            UiKit.SetAnchor(btnRow, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0f, 188f), new Vector2(820f, 122f));
            var bh = btnRow.gameObject.AddComponent<UnityEngine.UI.HorizontalLayoutGroup>();
            bh.spacing = 24f; bh.childControlWidth = true; bh.childControlHeight = true; bh.childForceExpandWidth = true; bh.childForceExpandHeight = true;

            UiKit.CreateGlossyButton("PlayAgainBtn", btnRow, "PLAY AGAIN", "blue", 34f, () =>
            {
                Close(true);
                _app.RestartActiveMatch();
            });

            if (humanPrize > 0)
            {
                UnityEngine.UI.Button dblBtn = null;
                dblBtn = UiKit.CreateGlossyButton("DoubleRewardBtn", btnRow, "2X REWARD", "gold", 34f, () =>
                {
                    if (_victoryDoubled) return;
                    _victoryDoubled = true;
                    _app.GrantCoins(_lastVictoryPrize, $"2X Bonus! +{_lastVictoryPrize:N0} Extra Coins!");
                    if (dblBtn != null) dblBtn.gameObject.SetActive(false);
                });
            }

            var lobbyBtn = UiKit.CreateGlossyButton("BackLobbyBtn", card.transform, "BACK TO LOBBY", "green", 36f, () =>
            {
                Close(true);
                _app.LeaveActiveMatchToLobby();
            });
            UiKit.SetAnchor(lobbyBtn.GetComponent<RectTransform>(), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0f, 44f), new Vector2(640f, 118f));
        }
    }
}
