using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace LudoVibe
{
    /// <summary>
    /// Owns all 13 interactive modals matching ludo.html 1:1: Match Setup, Reward Rush, Daily Rewards, Diwali Special,
    /// Renew No Ads, Facebook Group, 50K Coin Offer, Daily Spin Wheel, Item Preview, Congratulations, Profile,
    /// Settings/Pause, and Victory Podium — with folded red ribbons, circular close buttons, fairy lights, and rays.
    /// </summary>
    public sealed class ModalManager : MonoBehaviour
    {
        private LudoVibeApp _app;
        [SerializeField] private GameObject _backdropGo;
        [SerializeField] private RectTransform _modalHost;
        private ModalId _activeModal = ModalId.None;
        private bool _spinning;
        private float _wheelAngle;
        private bool _victoryDoubled;
        private int _lastVictoryPrize;
        private string _lastVictoryMatchId = string.Empty;
        private Coroutine _popCo;
        private Coroutine _spinCo;

        private TextMeshProUGUI _rrTimerText;
        private TextMeshProUGUI _diwaliTimerText;
        private RectTransform _congratsRaysRt;
        private readonly List<UnityEngine.UI.Image> _fairyBulbs = new List<UnityEngine.UI.Image>();

        public ModalId ActiveModal => _activeModal;

        public void Build(RectTransform parent)
        {
            var bg = UiKit.CreateImage("ModalBackdrop", parent, null, Palette.Hex("#040C22", 0.90f), true);
            UiKit.StretchFill(bg.rectTransform);
            _backdropGo = bg.gameObject;

            _modalHost = UiKit.CreateRect("ModalHost", bg.transform);
            UiKit.StretchFill(_modalHost, 44f, 44f, 64f, 64f);

            _backdropGo.SetActive(false);
        }

        public void BindRuntime(LudoVibeApp app)
        {
            _app = app;
        }

        public void Close(bool silent = false)
        {
            if (_activeModal == ModalId.None) return;
            if (!silent) SfxManager.Instance?.Play(SfxId.ModalClose, 0.03f);
            CancelActiveModalCoroutines();
            _activeModal = ModalId.None;
            _spinning = false;
            _rrTimerText = null;
            _diwaliTimerText = null;
            _congratsRaysRt = null;
            _fairyBulbs.Clear();
            ClearHost();
            _backdropGo.SetActive(false);
            _app.OnModalClosed();
        }

        private void CancelActiveModalCoroutines()
        {
            if (_popCo != null) { StopCoroutine(_popCo); _popCo = null; }
            if (_spinCo != null) { StopCoroutine(_spinCo); _spinCo = null; }
            _spinning = false;
        }

        private void ClearHost()
        {
            for (int i = _modalHost.childCount - 1; i >= 0; i--)
                Destroy(_modalHost.GetChild(i).gameObject);
        }

        private RectTransform PrepareModalBox(ModalId id, float width = 940f, float height = 1120f, bool animatePop = true)
        {
            CancelActiveModalCoroutines();
            ClearHost();
            _fairyBulbs.Clear();
            _congratsRaysRt = null;
            _rrTimerText = null;
            _diwaliTimerText = null;
            _activeModal = id;
            _backdropGo.SetActive(true);

            var box = UiKit.CreateRect($"Modal_{id}", _modalHost);
            UiKit.SetAnchor(box, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(width, height));

            if (animatePop)
            {
                _popCo = StartCoroutine(PopInRoutine(box));
                if (id != ModalId.Congrats && id != ModalId.Victory)
                    SfxManager.Instance?.Play(SfxId.ModalOpen, 0.03f);
            }
            return box;
        }

        private IEnumerator PopInRoutine(RectTransform rt)
        {
            if (rt == null) yield break;
            yield return Ease.Tween(0.22f, v =>
            {
                if (rt != null) rt.localScale = Vector3.one * Mathf.LerpUnclamped(0.84f, 1f, v);
            }, Ease.OutBack, true);
            if (rt != null) rt.localScale = Vector3.one;
        }

        public void UpdateTimers(string longTimer, string diwaliTimer)
        {
            if (_rrTimerText != null) _rrTimerText.text = $"Resets in  {longTimer}";
            if (_diwaliTimerText != null) _diwaliTimerText.text = diwaliTimer;
        }

        private void Update()
        {
            if (_congratsRaysRt != null)
                _congratsRaysRt.Rotate(0f, 0f, -36f * Time.unscaledDeltaTime);

            if (_fairyBulbs.Count > 0)
            {
                float t = Time.unscaledTime * 3.2f;
                for (int i = 0; i < _fairyBulbs.Count; i++)
                {
                    var b = _fairyBulbs[i];
                    if (b == null) continue;
                    float wave = 0.5f + 0.5f * Mathf.Sin(t + i * 0.9f);
                    b.rectTransform.localScale = Vector3.one * Mathf.Lerp(0.85f, 1.25f, wave);
                    Color c = b.color; c.a = Mathf.Lerp(0.55f, 1f, wave); b.color = c;
                }
            }
        }

        // ==================== 1. MATCH SETUP (exact 05.png right) ====================
        public void OpenMatchSetup(MatchSetupConfig cfg)
        {
            var box = PrepareModalBox(ModalId.MatchSetup, 960f, 1520f);

            // Top Row: Back + Gold-bordered CoinPill with '+'
            var back = UiKit.CreateGlossyButton("BackBtn", box, string.Empty, "dark", 28f, () => Close());
            UiKit.SetAnchor(back.GetComponent<RectTransform>(), new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), Vector2.zero, new Vector2(90f, 90f));
            var arr = UiKit.CreateImage("Arr", back.transform, LudoArtFactory.GetBackArrowSprite(), Color.white);
            UiKit.SetAnchor(arr.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(46f, 46f));

            var coinPill = UiKit.CreatePanel("SetupCoins", box, "coin_pill", true);
            UiKit.SetAnchor(coinPill.rectTransform, new Vector2(1, 1), new Vector2(1, 1), new Vector2(1, 1), Vector2.zero, new Vector2(300f, 82f));
            var cpBtn = coinPill.gameObject.AddComponent<UnityEngine.UI.Button>();
            cpBtn.targetGraphic = coinPill;
            cpBtn.onClick.AddListener(() => { Close(true); _app.GoScreen(ScreenId.Shop); });
            var ci = UiKit.CreateImage("Ic", coinPill.transform, LudoArtFactory.GetCoinSprite(), Color.white);
            UiKit.SetAnchor(ci.rectTransform, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(12f, 0f), new Vector2(56f, 56f));
            var ct = UiKit.CreateText("Val", coinPill.transform, _app.State.Data.Coins.ToString("N0"), 32f, Palette.TextLight, TextAlignmentOptions.Center, FontStyles.Bold, TextStroke.Small);
            UiKit.SetAnchor(ct.rectTransform, new Vector2(0, 0.5f), new Vector2(1, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-2f, 0f), new Vector2(-144f, 58f));
            var plusB = UiKit.CreatePanel("Plus", coinPill.transform, "gold_white", false);
            UiKit.SetAnchor(plusB.rectTransform, new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-9f, 0f), new Vector2(60f, 60f));
            var plusT = UiKit.CreateText("P", plusB.transform, "+", 38f, Color.white, TextAlignmentOptions.Center, FontStyles.Bold, TextStroke.Warm);
            UiKit.StretchFill(plusT.rectTransform, 0, 0, 0, 6);

            // Hero mode art & Golden Title
            string artKey = cfg.Mode == GameMode.VsComputer ? "ai" : cfg.Mode == GameMode.LocalMultiplayer ? "local" : "snake";
            var hero = UiKit.CreateImage("SetupHero", box, LudoArtFactory.GetModeArtSprite(artKey), Color.white);
            UiKit.SetAnchor(hero.rectTransform, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0f, -52f), new Vector2(226f, 190f));
            hero.preserveAspect = true;

            string titleStr = cfg.IsPractice
                ? (cfg.Mode == GameMode.VsComputer ? "PRACTICE MATCH" : cfg.Mode == GameMode.LocalMultiplayer ? "LOCAL PRACTICE" : "SNAKE PRACTICE")
                : (cfg.Mode == GameMode.VsComputer ? "CLASSIC MATCH" : cfg.Mode == GameMode.LocalMultiplayer ? "LOCAL MULTIPLAYER" : "SNAKE & LADDER");
            var title = UiKit.CreateText("SetupTitle", box, titleStr, 60f, Palette.Hex("#FFE46B"), TextAlignmentOptions.Center, FontStyles.Bold, TextStroke.Medium);
            UiKit.SetAnchor(title.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0f, -240f), new Vector2(0, 74f));

            // Glowing Royal-Navy Setup Card
            var card = UiKit.CreatePanel("SetupCard", box, "navy", false);
            UiKit.SetAnchor(card.rectTransform, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0f, -330f), new Vector2(936f, 996f));

            // 1) SELECT PLAYER (with 2 / 3 / 4 white player silhouette icons!)
            var l1 = UiKit.CreateText("LblP", card.transform, "SELECT PLAYER", 28f, Palette.Hex("#A8DAFF"), TextAlignmentOptions.Center, FontStyles.Bold, TextStroke.Small);
            UiKit.SetAnchor(l1.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0f, -26f), new Vector2(0, 42f));

            var pRow = UiKit.CreateRect("PlayerRow", card.transform);
            UiKit.SetAnchor(pRow, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0f, -80f), new Vector2(844f, 108f));
            var phlg = pRow.gameObject.AddComponent<UnityEngine.UI.HorizontalLayoutGroup>();
            phlg.spacing = 24f; phlg.childControlWidth = true; phlg.childControlHeight = true; phlg.childForceExpandWidth = true; phlg.childForceExpandHeight = true;

            Sprite silSpr = LudoArtFactory.GetSilhouetteSprite();
            for (int n = 2; n <= 4; n++)
            {
                int capturedN = n;
                var pb = UiKit.CreateGlossyButton($"P_{n}", pRow, string.Empty, cfg.PlayerCount == n ? "orange" : "blue", 30f, () =>
                {
                    cfg.PlayerCount = capturedN;
                    OpenMatchSetup(cfg);
                });
                var silGroup = UiKit.CreateRect("Silhouettes", pb.transform);
                UiKit.SetAnchor(silGroup, new Vector2(0.5f, 0.52f), new Vector2(0.5f, 0.52f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(n * 44f, 52f));
                var sh = silGroup.gameObject.AddComponent<UnityEngine.UI.HorizontalLayoutGroup>();
                sh.spacing = 4f; sh.childAlignment = TextAnchor.MiddleCenter;
                sh.childControlWidth = false; sh.childControlHeight = false;
                for (int k = 0; k < n; k++)
                {
                    var sImg = UiKit.CreateImage($"S_{k}", silGroup, silSpr, Color.white);
                    sImg.rectTransform.sizeDelta = new Vector2(40f, 46f);
                }
            }

            AddSetupDivider(card.transform, -214f);

            // 2) SELECT TOKEN / COLOR
            var l2 = UiKit.CreateText("LblC", card.transform, "SELECT TOKEN / COLOR", 28f, Palette.Hex("#A8DAFF"), TextAlignmentOptions.Center, FontStyles.Bold, TextStroke.Small);
            UiKit.SetAnchor(l2.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0f, -234f), new Vector2(0, 42f));

            var cRow = UiKit.CreateRect("ColorRow", card.transform);
            UiKit.SetAnchor(cRow, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0f, -290f), new Vector2(844f, 140f));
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
                UiKit.StretchFill(ic.rectTransform, 18f, 18f, 14f, 20f);
                ic.preserveAspect = true;
            }

            // Skin Carousel Row: 2x2 mini colored token grids + corner gold-rimmed padlock badge!
            var sRow = UiKit.CreateRect("SkinRow", card.transform);
            UiKit.SetAnchor(sRow, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0f, -456f), new Vector2(844f, 144f));

            var prevBtn = UiKit.CreateGlossyButton("PrevSkin", sRow, "<", "dark", 42f, () =>
            {
                cfg.SkinOffset = Mathf.Max(0, cfg.SkinOffset - 2);
                OpenMatchSetup(cfg);
            }, Palette.GoldBright);
            UiKit.SetAnchor(prevBtn.GetComponent<RectTransform>(), new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0.5f), Vector2.zero, new Vector2(76f, 128f));

            var thumbs = UiKit.CreateRect("SkinThumbs", sRow);
            UiKit.SetAnchor(thumbs, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(652f, 140f));
            var thlg = thumbs.gameObject.AddComponent<UnityEngine.UI.HorizontalLayoutGroup>();
            thlg.spacing = 24f; thlg.childControlWidth = true; thlg.childControlHeight = true; thlg.childForceExpandWidth = true; thlg.childForceExpandHeight = true;

            int maxVis = Mathf.Min(4, GameCatalog.TokenSkins.Length - cfg.SkinOffset);
            PlayerColor[] quadCols = { PlayerColor.Yellow, PlayerColor.Red, PlayerColor.Green, PlayerColor.Blue };
            for (int i = 0; i < maxVis; i++)
            {
                var sk = GameCatalog.TokenSkins[cfg.SkinOffset + i];
                bool owned = _app.State.OwnsToken(sk.Id);
                bool eq = _app.State.Data.EquippedToken == sk.Id;
                var sb = UiKit.CreateGlossyButton($"Skin_{sk.Id}", thumbs, string.Empty, eq ? "orange" : "dark", 20f, () =>
                {
                    if (!owned) OpenItemPreview(false, sk.Id);
                    else { _app.State.EquipToken(sk.Id); SfxManager.Instance?.Play(SfxId.Equip); OpenMatchSetup(cfg); }
                });

                var qGrid = UiKit.CreateRect("Quad", sb.transform);
                UiKit.StretchFill(qGrid, 14f, 14f, 12f, 16f);
                var qg = qGrid.gameObject.AddComponent<UnityEngine.UI.GridLayoutGroup>();
                qg.constraint = UnityEngine.UI.GridLayoutGroup.Constraint.FixedColumnCount;
                qg.constraintCount = 2;
                qg.cellSize = new Vector2(52f, 52f);
                qg.spacing = new Vector2(6f, 6f);
                qg.childAlignment = TextAnchor.MiddleCenter;
                foreach (var qc in quadCols)
                {
                    var ti = UiKit.CreateImage($"Q_{qc}", qGrid, LudoArtFactory.GetTokenSprite(sk.Id, qc), Color.white);
                    ti.preserveAspect = true;
                }

                if (!owned)
                {
                    var lockCircle = UiKit.CreateImage("LockBadge", sb.transform, LudoArtFactory.GetCircleSprite(), Palette.Hex("#142857"));
                    UiKit.SetAnchor(lockCircle.rectTransform, new Vector2(0, 0), new Vector2(0, 0), new Vector2(0.5f, 0.5f), new Vector2(10f, 10f), new Vector2(46f, 46f));
                    var lockIc = UiKit.CreateImage("LockIc", lockCircle.transform, LudoArtFactory.GetNavLockSprite(), Palette.GoldBright);
                    UiKit.StretchFill(lockIc.rectTransform, 8f, 8f, 8f, 8f);
                }
            }

            var nextBtn = UiKit.CreateGlossyButton("NextSkin", sRow, ">", "dark", 42f, () =>
            {
                cfg.SkinOffset = Mathf.Min(GameCatalog.TokenSkins.Length - 4, cfg.SkinOffset + 2);
                OpenMatchSetup(cfg);
            }, Palette.GoldBright);
            UiKit.SetAnchor(nextBtn.GetComponent<RectTransform>(), new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(1, 0.5f), Vector2.zero, new Vector2(76f, 128f));

            AddSetupDivider(card.transform, -626f);

            // 3) Entry Fee
            var l3 = UiKit.CreateText("LblFee", card.transform, "Entry Fee", 29f, Palette.Hex("#A8DAFF"), TextAlignmentOptions.Center, FontStyles.Bold, TextStroke.Small);
            UiKit.SetAnchor(l3.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0f, -646f), new Vector2(0, 42f));

            var feeRow = UiKit.CreateRect("FeeRow", card.transform);
            UiKit.SetAnchor(feeRow, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0f, -704f), new Vector2(540f, 92f));

            var minus = UiKit.CreateGlossyButton("FeeMinus", feeRow, "-", "green", 48f, () =>
            {
                // Below the cheapest paid fee is Free Practice
                if (cfg.FeeIndex <= 0) cfg.IsPractice = true;
                else cfg.FeeIndex = Mathf.Max(0, cfg.FeeIndex - 1);
                _app.NotifySetupFeeChangedManually();
                OpenMatchSetup(cfg);
            });
            UiKit.SetAnchor(minus.GetComponent<RectTransform>(), new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0.5f), Vector2.zero, new Vector2(92f, 92f));

            var feeBox = UiKit.CreatePanel("FeeVal", feeRow, "pill", false);
            UiKit.SetAnchor(feeBox.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(316f, 88f));
            var fCoin = UiKit.CreateImage("FeeCoin", feeBox.transform, LudoArtFactory.GetCoinSprite(), Color.white);
            UiKit.SetAnchor(fCoin.rectTransform, new Vector2(0.24f, 0.5f), new Vector2(0.24f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(50f, 50f));
            var feeTxt = UiKit.CreateText("Txt", feeBox.transform, $"{cfg.EntryFee:N0}", 38f, Palette.TextLight, TextAlignmentOptions.Left, FontStyles.Bold, TextStroke.Small);
            UiKit.SetAnchor(feeTxt.rectTransform, new Vector2(0.38f, 0), new Vector2(0.96f, 1), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            if (cfg.IsPractice)
            {
                fCoin.gameObject.SetActive(false);
                feeTxt.text = "PRACTICE";
                feeTxt.fontSize = 32f;
                feeTxt.alignment = TextAlignmentOptions.Center;
                UiKit.SetAnchor(feeTxt.rectTransform, new Vector2(0.04f, 0), new Vector2(0.96f, 1), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            }

            var plus = UiKit.CreateGlossyButton("FeePlus", feeRow, "+", "green", 48f, () =>
            {
                if (cfg.IsPractice) cfg.IsPractice = false; // Back up to the cheapest paid fee
                else cfg.FeeIndex = Mathf.Min(GameCatalog.EntryFees.Length - 1, cfg.FeeIndex + 1);
                _app.NotifySetupFeeChangedManually();
                OpenMatchSetup(cfg);
            });
            UiKit.SetAnchor(plus.GetComponent<RectTransform>(), new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(1, 0.5f), Vector2.zero, new Vector2(92f, 92f));

            if (_app.State.Data.Coins < cfg.EntryFee)
            {
                var warn = UiKit.CreateText("LowWarn", card.transform, "Not Enough Coins! Try Free Practice", 26f, Palette.Hex("#FF4D64"), TextAlignmentOptions.Center, FontStyles.Bold, TextStroke.Small);
                UiKit.SetAnchor(warn.rectTransform, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0f, -810f), new Vector2(520f, 44f));
                var get500 = UiKit.CreateGlossyButton("Get500Btn", card.transform, string.Empty, "blue", 28f, () =>
                {
                    _app.ClaimMatchSetupBonusCoins(() => OpenMatchSetup(cfg));
                });
                UiKit.SetAnchor(get500.GetComponent<RectTransform>(), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0f, -864f), new Vector2(360f, 88f));
                var pIc = UiKit.CreateImage("Play", get500.transform, LudoArtFactory.GetPlayTriangleSprite(), Color.white);
                UiKit.SetAnchor(pIc.rectTransform, new Vector2(0.14f, 0.52f), new Vector2(0.14f, 0.52f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(26f, 26f));
                var gTxt = UiKit.CreateText("Txt", get500.transform, "GET  500", 32f, Color.white, TextAlignmentOptions.Center, FontStyles.Bold, TextStroke.Small);
                UiKit.SetAnchor(gTxt.rectTransform, new Vector2(0.22f, 0), new Vector2(0.95f, 1), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            }
            else
            {
                string potStr = cfg.IsPractice
                    ? "Practice: no coins won or lost"
                    : $"Winner Pot: {cfg.EntryFee * cfg.PlayerCount:N0} Coins";
                var potInfo = UiKit.CreateText("PotInfo", card.transform, potStr, 30f, Palette.HighlightGreen, TextAlignmentOptions.Center, FontStyles.Bold, TextStroke.Small);
                UiKit.SetAnchor(potInfo.rectTransform, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0f, -836f), new Vector2(720f, 52f));
            }

            // Big Gold-White START MATCH button (exact .btn-gold-white!)
            var startBtn = UiKit.CreateGlossyButton("StartMatchBtn", box, "START MATCH", "gold_white", 50f, () => _app.StartConfiguredMatch(cfg));
            UiKit.SetAnchor(startBtn.GetComponent<RectTransform>(), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0f, 20f), new Vector2(710f, 136f));
        }

        private static void AddSetupDivider(Transform parent, float yPos)
        {
            var div = UiKit.CreateImage("Divider", parent, null, Palette.Hex("#48C2FF", 0.25f));
            UiKit.SetAnchor(div.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0f, yPos), new Vector2(-64f, 3f));
        }

        // ==================== 2. REWARD RUSH (exact 05.png center) ====================
        public void OpenRewardRush()
        {
            if (!_app.State.LiveOpsEnabled)
            {
                SfxManager.Instance?.Play(SfxId.Invalid);
                _app.ShowToast("Live events are currently unavailable.");
                return;
            }
            var box = PrepareModalBox(ModalId.RewardRush, 940f, 1460f);

            var sheet = UiKit.CreatePanel("RRSheet", box, "cream", false);
            UiKit.StretchFill(sheet.rectTransform, 0f, 0f, 136f, 0f);

            // Protruding Clapperboard + Coins Hero Graphic at Top
            var hero = UiKit.CreateImage("RRHero", box, LudoArtFactory.GetClapperCoinsHeroSprite(), Color.white);
            UiKit.SetAnchor(hero.rectTransform, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0f, 22f), new Vector2(460f, 252f));
            hero.preserveAspect = true;

            // Folded Red Ribbon overlapping top of cream sheet
            var ribbon = UiKit.CreateRedRibbon("RRRibbon", box, "REWARD RUSH", 860f, 136f, 48f);
            UiKit.SetAnchor(ribbon, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 0.5f), new Vector2(0f, -214f), new Vector2(860f, 136f));

            UiKit.CreateCloseButton(box, () => Close(), new Vector2(-12f, -142f));

            _rrTimerText = UiKit.CreateText("RRTimer", sheet.transform, "Resets in  11h 59m 54s", 31f, Palette.Hex("#6E3A0D"), TextAlignmentOptions.Center, FontStyles.Bold, TextStroke.None);
            UiKit.SetAnchor(_rrTimerText.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0f, -152f), new Vector2(0, 48f));

            var list = UiKit.CreateRect("Tiers", sheet.transform);
            UiKit.SetAnchor(list, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0f, -216f), new Vector2(836f, 840f));
            var vlg = list.gameObject.AddComponent<UnityEngine.UI.VerticalLayoutGroup>();
            vlg.spacing = 12f; vlg.childControlWidth = true; vlg.childControlHeight = false; vlg.childForceExpandWidth = true;

            var data = _app.State.Data;
            for (int rev = GameCatalog.RewardRushTiers.Length - 1; rev >= 0; rev--)
            {
                int tierIdx = rev;
                var tier = GameCatalog.RewardRushTiers[tierIdx];
                bool claimed = data.RewardRushClaimed.Contains(tierIdx);
                bool unlocked = tierIdx <= data.RewardRushUnlocked;

                var tierWrap = UiKit.CreateRect($"TierWrap_{tierIdx}", list);
                tierWrap.sizeDelta = new Vector2(0f, tierIdx > 0 ? 196f : 144f);

                string style = claimed ? "dark" : "blue";
                var row = UiKit.CreatePanel($"Tier_{tierIdx}", tierWrap, style, false);
                UiKit.SetAnchor(row.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), Vector2.zero, new Vector2(0f, 136f));

                if (claimed)
                {
                    var chk = UiKit.CreateImage("Check", row.transform, LudoArtFactory.GetCheckmarkSprite(), Color.white);
                    UiKit.SetAnchor(chk.rectTransform, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(36f, 0f), new Vector2(54f, 54f));
                }
                else if (!unlocked)
                {
                    var lk = UiKit.CreateImage("Lock", row.transform, LudoArtFactory.GetNavLockSprite(), Palette.GoldBright);
                    UiKit.SetAnchor(lk.rectTransform, new Vector2(1, 1), new Vector2(1, 1), new Vector2(0.5f, 0.5f), new Vector2(-34f, -18f), new Vector2(50f, 50f));
                }

                var coinIc = UiKit.CreateImage("Coin", row.transform, LudoArtFactory.GetCoinSprite(), Color.white);
                UiKit.SetAnchor(coinIc.rectTransform, new Vector2(0.36f, 0.52f), new Vector2(0.36f, 0.52f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(74f, 74f));

                var amtTxt = UiKit.CreateText("Amt", row.transform, tier.Coins.ToString(), 52f, claimed ? new Color(1, 1, 1, 0.65f) : Color.white, TextAlignmentOptions.Left, FontStyles.Bold, TextStroke.Medium);
                UiKit.SetAnchor(amtTxt.rectTransform, new Vector2(0.43f, 0.52f), new Vector2(0.75f, 0.52f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(0, 74f));

                if (unlocked && !claimed)
                {
                    var claimBtn = UiKit.CreateGlossyButton("ClaimBtn", row.transform, "CLAIM", "gold", 30f, () =>
                    {
                        if (!_app.State.LiveOpsEnabled) { _app.ShowToast("Live events are currently unavailable."); Close(true); return; }
                        if (data.RewardRushClaimed.Contains(tierIdx)) return;
                        data.RewardRushClaimed.Add(tierIdx);
                        _app.GrantCoins(tier.Coins, null);
                        OpenCongrats("REWARD CLAIMED", $"+{tier.Coins:N0} COINS", false);
                    });
                    UiKit.SetAnchor(claimBtn.GetComponent<RectTransform>(), new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-22f, 2f), new Vector2(198f, 84f));
                }

                // Exact ludo.html brown/green ▶ ad-chips between tiers!
                if (tierIdx > 0)
                {
                    var chipsRow = UiKit.CreateRect("AdChips", tierWrap);
                    UiKit.SetAnchor(chipsRow, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0f, 4f), new Vector2(tier.AdsNeeded * 86f, 48f));
                    var ch = chipsRow.gameObject.AddComponent<UnityEngine.UI.HorizontalLayoutGroup>();
                    ch.spacing = 16f; ch.childAlignment = TextAnchor.MiddleCenter;
                    ch.childControlWidth = false; ch.childControlHeight = false;

                    bool ready = unlocked && !claimed;
                    Sprite chipSpr = LudoArtFactory.GetRoundedPanelSprite(ready ? "rr_chip_ready" : "rr_chip_brown",
                        ready ? Palette.Hex("#23E63C") : Palette.Hex("#7A4B33"),
                        ready ? Palette.Hex("#0E9E1F") : Palette.Hex("#5E3520"),
                        ready ? Palette.Hex("#9BFF94") : Palette.Hex("#522E1B"), 10f, 2f, 2f, Palette.Hex("#361B0E"), false);

                    for (int a = 0; a < tier.AdsNeeded; a++)
                    {
                        var chip = UiKit.CreateImage($"Chip_{a}", chipsRow, chipSpr, Color.white, false, UnityEngine.UI.Image.Type.Sliced);
                        chip.rectTransform.sizeDelta = new Vector2(68f, 42f);
                        var pIc = UiKit.CreateImage("Play", chip.transform, LudoArtFactory.GetPlayTriangleSprite(), Color.white);
                        UiKit.SetAnchor(pIc.rectTransform, new Vector2(0.5f, 0.52f), new Vector2(0.5f, 0.52f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(22f, 22f));
                    }
                }
            }

            // Bottom Golden ▶ WATCH button + caption
            var watchBtn = UiKit.CreateGlossyButton("WatchRRBtn", sheet.transform, string.Empty, "gold", 40f, () =>
            {
                if (!_app.State.LiveOpsEnabled) { _app.ShowToast("Live events are currently unavailable."); Close(true); return; }
                if (data.RewardRushUnlocked < GameCatalog.RewardRushTiers.Length - 1)
                {
                    if (_app.Ads == null || !_app.Ads.IsRewardedReady("reward_rush"))
                    {
                        SfxManager.Instance?.Play(SfxId.Invalid);
                        _app.ShowToast("Rewarded ads are currently unavailable.");
                        return;
                    }
                    bool handled = false;
                    _app.Ads.ShowRewardedVerified("reward_rush", res =>
                    {
                        if (handled) return;
                        handled = true;
                        if (!_app.State.LiveOpsEnabled) { Close(true); return; }
                        if (!res.Completed || string.IsNullOrEmpty(res.VerificationToken))
                        {
                            SfxManager.Instance?.Play(SfxId.Invalid);
                            _app.ShowToast(string.IsNullOrEmpty(res.FailureReason) ? "Watch full ad to unlock next tier!" : res.FailureReason);
                            return;
                        }
                        if (!_app.State.RecordTransactionId($"rr_ad_{res.VerificationToken}")) return;
                        data.RewardRushUnlocked++;
                        _app.State.Save();
                        SfxManager.Instance?.Play(SfxId.Coin);
                        _app.ShowToast("Ad Watched! Next Reward Rush Tier Unlocked!");
                        OpenRewardRush();
                    });
                }
                else
                {
                    _app.ShowToast("All Reward Rush tiers unlocked — tap CLAIM!");
                }
            });
            UiKit.SetAnchor(watchBtn.GetComponent<RectTransform>(), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0f, 92f), new Vector2(580f, 122f));
            var wpIc = UiKit.CreateImage("Play", watchBtn.transform, LudoArtFactory.GetPlayTriangleSprite(), Palette.WarmBrownText);
            UiKit.SetAnchor(wpIc.rectTransform, new Vector2(0.28f, 0.54f), new Vector2(0.28f, 0.54f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(34f, 34f));
            var wTxt = UiKit.CreateText("Txt", watchBtn.transform, "WATCH", 44f, Palette.WarmBrownText, TextAlignmentOptions.Left, FontStyles.Bold, TextStroke.None);
            UiKit.SetAnchor(wTxt.rectTransform, new Vector2(0.36f, 0), new Vector2(0.95f, 1), new Vector2(0.5f, 0.5f), new Vector2(0, 4f), new Vector2(0, -10f));

            var note = UiKit.CreateText("RRNote", sheet.transform, "Watch Ads to unlock rewards and claim it!", 26f, Palette.Hex("#824816"), TextAlignmentOptions.Center, FontStyles.Bold, TextStroke.None);
            UiKit.SetAnchor(note.rectTransform, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 0), new Vector2(0f, 26f), new Vector2(-24f, 44f));
        }

        // ==================== 3. DAILY REWARDS (exact 06_part1.png center — floating directly on scrim!) ====================
        public void OpenDailyRewards()
        {
            if (!_app.State.LiveOpsEnabled)
            {
                SfxManager.Instance?.Play(SfxId.Invalid);
                _app.ShowToast("Live events are currently unavailable.");
                return;
            }
            var box = PrepareModalBox(ModalId.DailyRewards, 940f, 1280f);

            var ribbon = UiKit.CreateRedRibbon("DailyRibbon", box, "DAILY REWARDS", 840f, 136f, 48f);
            UiKit.SetAnchor(ribbon, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0f, -8f), new Vector2(840f, 136f));
            UiKit.CreateCloseButton(box, () => Close(), new Vector2(-10f, -20f));

            var gridRt = UiKit.CreateRect("DailyGrid6", box);
            UiKit.SetAnchor(gridRt, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0f, -174f), new Vector2(910f, 650f));
            var glg = gridRt.gameObject.AddComponent<UnityEngine.UI.GridLayoutGroup>();
            glg.constraint = UnityEngine.UI.GridLayoutGroup.Constraint.FixedColumnCount;
            glg.constraintCount = 3;
            glg.cellSize = new Vector2(286f, 308f);
            glg.spacing = new Vector2(24f, 24f);
            glg.childAlignment = TextAnchor.MiddleCenter;

            string[] labels = { "Today", "Tomorrow", "Day 03", "Day 04", "Day 05", "Day 06" };
            for (int i = 0; i < 6; i++)
            {
                int day = i + 1;
                int amt = GameCatalog.DailyRewardAmounts[i];
                bool claimed = _app.State.Data.DailyClaimed.Contains(day);
                string style = claimed ? "dark" : (i == 0 ? "day_today" : i == 1 ? "day_tomorrow" : "day_blue");

                var btn = UiKit.CreateGlossyButton($"Day_{day}", gridRt, string.Empty, style, 26f, () => ClaimDaily(day));
                var lt = UiKit.CreateText("Lbl", btn.transform, labels[i], 30f, Color.white, TextAlignmentOptions.Center, FontStyles.Bold, TextStroke.Small);
                UiKit.SetAnchor(lt.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0, -16f), new Vector2(0, 44f));

                var ic = UiKit.CreateImage("Ic", btn.transform, i < 3 ? LudoArtFactory.GetCoinSprite() : LudoArtFactory.GetCoinStackSprite(), Color.white);
                UiKit.SetAnchor(ic.rectTransform, new Vector2(0.5f, 0.53f), new Vector2(0.5f, 0.53f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(124f, 124f));

                var pill = UiKit.CreatePanel("AmtPill", btn.transform, "pill", false);
                UiKit.SetAnchor(pill.rectTransform, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 22f), new Vector2(214f, 52f));
                var at = UiKit.CreateText("Amt", pill.transform, claimed ? "CLAIMED" : $"+{amt}", 28f, claimed ? Palette.HighlightGreen : Color.white, TextAlignmentOptions.Center, FontStyles.Bold, TextStroke.Small);
                UiKit.StretchFill(at.rectTransform);
            }

            // Wide Golden Day 07 Card with Orange Header Strip
            bool d7Claimed = _app.State.Data.DailyClaimed.Contains(7);
            var day7 = UiKit.CreateGlossyButton("Day7Card", box, string.Empty, d7Claimed ? "dark" : "day7", 30f, () => ClaimDaily(7));
            UiKit.SetAnchor(day7.GetComponent<RectTransform>(), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0f, 108f), new Vector2(910f, 306f));

            var d7Hdr = UiKit.CreateImage("D7Hdr", day7.transform,
                LudoArtFactory.GetTopRoundedPanelSprite("d7_hdr", Palette.Hex("#F08F00"), Palette.Hex("#D97400"), Palette.Hex("#FFE680"), 14f, 0f),
                Color.white, false, UnityEngine.UI.Image.Type.Sliced);
            UiKit.SetAnchor(d7Hdr.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0f, -6f), new Vector2(-12f, 64f));
            var d7Title = UiKit.CreateText("D7Title", d7Hdr.transform, d7Claimed ? "Day 07 — CLAIMED" : "Day 07", 34f, Color.white, TextAlignmentOptions.Center, FontStyles.Bold, TextStroke.Small);
            UiKit.StretchFill(d7Title.rectTransform);

            var d7Row = UiKit.CreateRect("D7Items", day7.transform);
            UiKit.SetAnchor(d7Row, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 0), new Vector2(0, 24f), new Vector2(-36f, 200f));
            var d7h = d7Row.gameObject.AddComponent<UnityEngine.UI.HorizontalLayoutGroup>();
            d7h.spacing = 8f; d7h.childAlignment = TextAnchor.MiddleCenter;
            d7h.childControlWidth = true; d7h.childControlHeight = true; d7h.childForceExpandWidth = false; d7h.childForceExpandHeight = true;

            void D7Item(Sprite spr, string sub)
            {
                var it = UiKit.CreateRect("Item", d7Row);
                var le = it.gameObject.AddComponent<UnityEngine.UI.LayoutElement>();
                le.flexibleWidth = 1f;
                var img = UiKit.CreateImage("Ic", it, spr, Color.white);
                UiKit.SetAnchor(img.rectTransform, new Vector2(0.5f, 0.64f), new Vector2(0.5f, 0.64f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(118f, 118f));
                img.preserveAspect = true;
                var txt = UiKit.CreateText("Sub", it, sub, 24f, d7Claimed ? Color.white : Palette.Hex("#5C2800"), TextAlignmentOptions.Center, FontStyles.Bold, TextStroke.None);
                UiKit.SetAnchor(txt.rectTransform, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 0), Vector2.zero, new Vector2(0, 44f));
            }
            void D7Plus()
            {
                var p = UiKit.CreateText("Plus", d7Row, "+", 44f, d7Claimed ? Color.white : Palette.Hex("#5C2800"), TextAlignmentOptions.Center, FontStyles.Bold, TextStroke.None);
                var le = p.gameObject.AddComponent<UnityEngine.UI.LayoutElement>();
                le.preferredWidth = 36f; le.flexibleWidth = 0f;
            }
            D7Item(LudoArtFactory.GetCoinStackSprite(), "+3000");
            D7Plus();
            D7Item(LudoArtFactory.GetNoAdsSprite(), "3 Days");
            D7Plus();
            D7Item(LudoArtFactory.GetTokenSprite("balloon", PlayerColor.Red), "Balloon Pawn");

            var subNote = UiKit.CreateText("DailyNote", box, "Log in 7 days straight to get awesome surprise!", 29f, Palette.Hex("#D6E8FF"), TextAlignmentOptions.Center, FontStyles.Bold, TextStroke.Small);
            UiKit.SetAnchor(subNote.rectTransform, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 0), new Vector2(0f, 24f), new Vector2(-24f, 52f));
        }

        private void ClaimDaily(int day)
        {
            if (!_app.State.LiveOpsEnabled)
            {
                SfxManager.Instance?.Play(SfxId.Invalid);
                _app.ShowToast("Live events are currently unavailable.");
                Close(true);
                return;
            }
            if (!_app.State.TryClaimDailyDay(day, out string reason))
            {
                SfxManager.Instance?.Play(SfxId.Invalid);
                _app.ShowToast(reason ?? "Daily reward not available yet!");
                return;
            }
            if (day == 7)
            {
                _app.State.GrantNoAdsHours(72.0);
                _app.State.UnlockAndEquipToken("balloon");
                _app.GrantCoins(3000, null);
                OpenCongrats("DAY 07 SURPRISE!", "+3000 + BALLOON PAWN", false);
            }
            else
            {
                int amt = GameCatalog.DailyRewardAmounts[day - 1];
                _app.GrantCoins(amt, null);
                OpenCongrats($"DAY 0{day} REWARD", $"+{amt} COINS", false);
            }
        }

        // ==================== 4. DIWALI SPECIAL (exact 06_part1.png left) ====================
        public void OpenDiwaliSpecial()
        {
            if (!_app.State.LiveOpsEnabled)
            {
                SfxManager.Instance?.Play(SfxId.Invalid);
                _app.ShowToast("Live events are currently unavailable.");
                return;
            }
            var box = PrepareModalBox(ModalId.DiwaliSpecial, 920f, 1260f);

            var frame = UiKit.CreatePanel("DiwaliFrame", box, "diwali", false);
            UiKit.StretchFill(frame.rectTransform, 0f, 0f, 0f, 244f);
            UiKit.CreateCloseButton(box, () => Close(), new Vector2(-12f, -12f));

            // 9 Twinkling Fairy Light Bulbs across top of Diwali frame!
            var bulbsRow = UiKit.CreateRect("FairyLights", frame.transform);
            UiKit.SetAnchor(bulbsRow, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0f, -24f), new Vector2(-72f, 28f));
            var bh = bulbsRow.gameObject.AddComponent<UnityEngine.UI.HorizontalLayoutGroup>();
            bh.childAlignment = TextAnchor.MiddleCenter; bh.childControlWidth = false; bh.childControlHeight = false; bh.spacing = 68f;
            Sprite circle = LudoArtFactory.GetCircleSprite();
            for (int i = 0; i < 9; i++)
            {
                var bulb = UiKit.CreateImage($"Bulb_{i}", bulbsRow, circle, i % 2 == 0 ? Palette.Hex("#FFF6A8") : Palette.Hex("#FF94D2"));
                bulb.rectTransform.sizeDelta = new Vector2(22f, 22f);
                _fairyBulbs.Add(bulb);
            }

            var diwaliTitle = UiKit.CreateText("DiwaliTitle", frame.transform, "Diwali", 94f, Palette.Hex("#FFD233"), TextAlignmentOptions.Center, FontStyles.Bold | FontStyles.Italic, TextStroke.Warm);
            UiKit.SetAnchor(diwaliTitle.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0f, -54f), new Vector2(-40f, 114f));
            var diwaliSub = UiKit.CreateText("DiwaliSub", frame.transform, "S P E C I A L", 38f, Palette.Hex("#FFF4C2"), TextAlignmentOptions.Center, FontStyles.Bold, TextStroke.Small);
            UiKit.SetAnchor(diwaliSub.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0f, -162f), new Vector2(-40f, 54f));

            // Items Row with '+' signs
            var itemsPanel = UiKit.CreatePanel("DiwaliItems", frame.transform, "pill", false);
            UiKit.SetAnchor(itemsPanel.rectTransform, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0f, -246f), new Vector2(856f, 290f));
            var hlg = itemsPanel.gameObject.AddComponent<UnityEngine.UI.HorizontalLayoutGroup>();
            hlg.spacing = 6f; hlg.padding = new RectOffset(14, 14, 22, 22);
            hlg.childControlWidth = true; hlg.childControlHeight = true; hlg.childForceExpandWidth = true; hlg.childForceExpandHeight = true;

            void AddDiwaliItem(Sprite spr, string name)
            {
                var it = UiKit.CreateRect(name, itemsPanel.transform);
                var ic = UiKit.CreateImage("Ic", it, spr, Color.white);
                UiKit.SetAnchor(ic.rectTransform, new Vector2(0.5f, 0.62f), new Vector2(0.5f, 0.62f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(138f, 138f));
                ic.preserveAspect = true;
                var lb = UiKit.CreateText("Lb", it, name, 23f, Color.white, TextAlignmentOptions.Center, FontStyles.Bold, TextStroke.Small);
                UiKit.SetAnchor(lb.rectTransform, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 0), Vector2.zero, new Vector2(0, 46f));
            }
            void AddPlus()
            {
                var p = UiKit.CreateText("Plus", itemsPanel.transform, "+", 44f, Palette.GoldBright, TextAlignmentOptions.Center, FontStyles.Bold, TextStroke.Small);
                var le = p.gameObject.AddComponent<UnityEngine.UI.LayoutElement>();
                le.preferredWidth = 30f; le.flexibleWidth = 0f;
            }
            AddDiwaliItem(LudoArtFactory.GetTokenSprite("lantern", PlayerColor.Blue), "Lamp Pawn");
            AddPlus();
            AddDiwaliItem(LudoArtFactory.GetDiceSprite("diwali", 6), "Diwali Dice");
            AddPlus();
            AddDiwaliItem(LudoArtFactory.GetTokenSprite("diya", PlayerColor.Red), "Dia Pawn");

            // 2 Bonus Cards with red "Bonus" corner pills!
            var bonusRow = UiKit.CreateRect("BonusRow", frame.transform);
            UiKit.SetAnchor(bonusRow, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0f, 56f), new Vector2(836f, 250f));
            var bhlg = bonusRow.gameObject.AddComponent<UnityEngine.UI.HorizontalLayoutGroup>();
            bhlg.spacing = 28f; bhlg.childControlWidth = true; bhlg.childControlHeight = true; bhlg.childForceExpandWidth = true; bhlg.childForceExpandHeight = true;

            void AddBonus(Sprite spr, string txt)
            {
                var card = UiKit.CreateImage("BonusCard", bonusRow,
                    LudoArtFactory.GetRoundedPanelSprite("diwali_bonus_card", Palette.Hex("#280A66", 0.85f), Palette.Hex("#1E0652", 0.90f), Palette.Hex("#FFC438", 0.55f), 16f, 2.5f, 0f, default, false),
                    Color.white, false, UnityEngine.UI.Image.Type.Sliced);
                var pill = UiKit.CreatePanel("BonusPill", card.transform, "tag_red", false);
                UiKit.SetAnchor(pill.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 0.5f), new Vector2(20f, 4f), new Vector2(114f, 40f));
                var pt = UiKit.CreateText("Txt", pill.transform, "Bonus", 21f, Color.white, TextAlignmentOptions.Center, FontStyles.Bold, TextStroke.Small);
                UiKit.StretchFill(pt.rectTransform);

                var ic = UiKit.CreateImage("Ic", card.transform, spr, Color.white);
                UiKit.SetAnchor(ic.rectTransform, new Vector2(0.5f, 0.60f), new Vector2(0.5f, 0.60f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(112f, 112f));
                var lb = UiKit.CreateText("Lb", card.transform, txt, 36f, Color.white, TextAlignmentOptions.Center, FontStyles.Bold, TextStroke.Small);
                UiKit.SetAnchor(lb.rectTransform, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 0), new Vector2(0, 18f), new Vector2(0, 52f));
            }
            AddBonus(LudoArtFactory.GetNoAdsSprite(), "3 Days");
            AddBonus(LudoArtFactory.GetCoinStackSprite(), "6000");

            // Golden $0.99 Button with circular SPECIAL OFFER badge + Timer underneath
            var cta = UiKit.CreateGlossyButton("BuyDiwaliBtn", box, "$0.99", "gold", 48f, () =>
            {
                if (!_app.State.LiveOpsEnabled) { _app.ShowToast("Live events are currently unavailable."); Close(true); return; }
                if (_app.Iap == null || !_app.Iap.IsStoreAvailable)
                {
                    SfxManager.Instance?.Play(SfxId.Invalid);
                    _app.ShowToast("In-app purchases are currently unavailable.");
                    return;
                }
                bool handled = false;
                _app.Iap.PurchaseProductVerified("diwali_special", res =>
                {
                    if (handled) return;
                    handled = true;
                    if (!_app.State.LiveOpsEnabled) { Close(true); return; }
                    if (!res.Succeeded || string.IsNullOrEmpty(res.VerifiedReceiptId))
                    {
                        SfxManager.Instance?.Play(SfxId.Invalid);
                        _app.ShowToast(string.IsNullOrEmpty(res.FailureReason) ? "Purchase cancelled or unavailable." : res.FailureReason);
                        return;
                    }
                    string txId = res.VerifiedReceiptId;
                    if (!_app.State.Data.OwnedTokens.Contains("lantern")) _app.State.Data.OwnedTokens.Add("lantern");
                    if (!_app.State.Data.OwnedTokens.Contains("diya")) _app.State.Data.OwnedTokens.Add("diya");
                    if (!_app.State.Data.OwnedDice.Contains("diwali")) _app.State.Data.OwnedDice.Add("diwali");
                    _app.State.Data.EquippedToken = "diya";
                    _app.State.Data.EquippedDice = "diwali";
                    _app.State.GrantNoAdsHours(72.0, $"{txId}_noads");
                    _app.GrantCoins(6000, null, $"{txId}_coins");
                    OpenCongrats("DIWALI SPECIAL!", "DIWALI SET + 6,000", false);
                });
            });
            UiKit.SetAnchor(cta.GetComponent<RectTransform>(), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0f, 84f), new Vector2(560f, 126f));

            var spBadge = UiKit.CreateCircularBadge("SpecialOfferBadge", cta.transform, "SPECIAL\nOFFER", 98f, true, 16f);
            UiKit.SetAnchor(spBadge.rectTransform, new Vector2(1, 1), new Vector2(1, 1), new Vector2(0.5f, 0.5f), new Vector2(6f, -6f), new Vector2(98f, 98f));

            _diwaliTimerText = UiKit.CreateText("DiwaliTimer", box, "24h : 30m : 10s", 32f, Palette.Hex("#FFE48A"), TextAlignmentOptions.Center, FontStyles.Bold, TextStroke.Small);
            UiKit.SetAnchor(_diwaliTimerText.rectTransform, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 0), new Vector2(0f, 14f), new Vector2(0, 50f));
        }

        // ==================== 5. RENEW NO ADS (exact 06_part1.png right — Retro TV + Brown Wood Card!) ====================
        public void OpenRenewNoAds()
        {
            var box = PrepareModalBox(ModalId.RenewNoAds, 920f, 1240f);

            // Warm Brown Wood Card (exact .renew-card)
            var card = UiKit.CreatePanel("RenewCard", box, "wood", false);
            UiKit.StretchFill(card.rectTransform, 0f, 0f, 260f, 174f);

            // Retro Yellow/Blue TV perched atop the folded ribbon
            var tv = UiKit.CreateImage("RetroTV", box, LudoArtFactory.GetRetroTvSprite(), Color.white);
            UiKit.SetAnchor(tv.rectTransform, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0f, -4f), new Vector2(340f, 250f));
            tv.preserveAspect = true;

            // Folded Red Ribbon
            var ribbon = UiKit.CreateRedRibbon("RenewRibbon", box, "RENEW NO AD!", 840f, 134f, 48f);
            UiKit.SetAnchor(ribbon, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 0.5f), new Vector2(0f, -242f), new Vector2(840f, 134f));

            UiKit.CreateCloseButton(box, () => Close(), new Vector2(-10f, -250f));

            var sub1 = UiKit.CreateText("Sub1", card.transform, "AD FREE DAYS ARE ALMOST OVER!", 28f, Palette.Hex("#FFD599"), TextAlignmentOptions.Center, FontStyles.Bold, TextStroke.Small);
            UiKit.SetAnchor(sub1.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0f, -74f), new Vector2(-40f, 44f));
            var sub2 = UiKit.CreateText("Sub2", card.transform, "1 DAY LEFT!", 48f, Palette.GoldBright, TextAlignmentOptions.Center, FontStyles.Bold, TextStroke.Medium);
            UiKit.SetAnchor(sub2.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0f, -120f), new Vector2(-40f, 64f));

            // Side-by-Side Comparison: CURRENT (blue-gray) vs EXTEND! (glowing orange + SAVE 50%)
            var comp = UiKit.CreateRect("Compare", card.transform);
            UiKit.SetAnchor(comp, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0f, 42f), new Vector2(836f, 510f));

            var left = UiKit.CreatePanel("CurrentCard", comp, "renew_left", false);
            UiKit.SetAnchor(left.rectTransform, new Vector2(0, 0), new Vector2(0.47f, 1), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(0f, -24f));
            var lt1 = UiKit.CreateText("T1", left.transform, "CURRENT", 28f, Color.white, TextAlignmentOptions.Center, FontStyles.Bold, TextStroke.Small);
            UiKit.SetAnchor(lt1.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0, -24f), new Vector2(0, 44f));
            var lic = UiKit.CreateImage("Ic", left.transform, LudoArtFactory.GetNoAdsSprite(), new Color(0.75f, 0.78f, 0.84f, 0.9f));
            UiKit.SetAnchor(lic.rectTransform, new Vector2(0.5f, 0.54f), new Vector2(0.5f, 0.54f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(144f, 144f));
            var lt2 = UiKit.CreateText("T2", left.transform, "5 DAYS\n<size=22>ENDING IN 1 DAY</size>", 38f, Color.white, TextAlignmentOptions.Center, FontStyles.Bold, TextStroke.Small);
            UiKit.SetAnchor(lt2.rectTransform, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 0), new Vector2(0, 26f), new Vector2(-12f, 104f));

            var right = UiKit.CreatePanel("ExtendCard", comp, "renew_right", false);
            UiKit.SetAnchor(right.rectTransform, new Vector2(0.50f, 0), new Vector2(1, 1), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            var rt1 = UiKit.CreateText("T1", right.transform, "EXTEND!", 34f, Color.white, TextAlignmentOptions.Center, FontStyles.Bold, TextStroke.Small);
            UiKit.SetAnchor(rt1.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0, -24f), new Vector2(0, 48f));
            var ric = UiKit.CreateImage("Ic", right.transform, LudoArtFactory.GetNoAdsSprite(), Color.white);
            UiKit.SetAnchor(ric.rectTransform, new Vector2(0.5f, 0.54f), new Vector2(0.5f, 0.54f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(154f, 154f));
            var rt2 = UiKit.CreateText("T2", right.transform, "5 DAYS\n<size=28><color=#FFE8C2><s>$1.21</s></color>  $0.21</size>", 42f, Color.white, TextAlignmentOptions.Center, FontStyles.Bold, TextStroke.Small);
            UiKit.SetAnchor(rt2.rectTransform, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 0), new Vector2(0, 26f), new Vector2(-12f, 108f));

            var save50 = UiKit.CreateCircularBadge("Save50", right.transform, "SAVE\n50%", 94f, true, 19f);
            UiKit.SetAnchor(save50.rectTransform, new Vector2(1, 1), new Vector2(1, 1), new Vector2(0.5f, 0.5f), new Vector2(-8f, -4f), new Vector2(94f, 94f));

            // Green two-line CTA ($0.21 / strikethrough $1.21)
            var cta = UiKit.CreateGlossyButton("RenewCta", box, string.Empty, "green", 38f, () =>
                _app.BuyPack("Renew No Ads", 0, 5, "5 DAYS"));
            UiKit.SetAnchor(cta.GetComponent<RectTransform>(), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0f, 18f), new Vector2(540f, 130f));
            var p1 = UiKit.CreateText("P1", cta.transform, "$0.21", 50f, Color.white, TextAlignmentOptions.Center, FontStyles.Bold, TextStroke.Small);
            UiKit.SetAnchor(p1.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0, -12f), new Vector2(0, 62f));
            var p2 = UiKit.CreateText("P2", cta.transform, "<s>$1.21</s>", 26f, new Color(1, 1, 1, 0.85f), TextAlignmentOptions.Center, FontStyles.Bold, TextStroke.None);
            UiKit.SetAnchor(p2.rectTransform, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 0), new Vector2(0, 16f), new Vector2(0, 36f));
        }

        // ==================== 6. FACEBOOK GROUP (exact 06_part2.png left) ====================
        public void OpenFacebookGroup()
        {
            var box = PrepareModalBox(ModalId.FacebookGroup, 900f, 1020f);

            var card = UiKit.CreatePanel("FBCard", box, "fb_card", false);
            UiKit.StretchFill(card.rectTransform, 0f, 0f, 0f, 178f);
            UiKit.CreateCloseButton(box, () => Close(), new Vector2(-12f, -12f));

            var hero = UiKit.CreateImage("FBHero", card.transform, LudoArtFactory.GetFbHeroSprite(), Color.white);
            UiKit.SetAnchor(hero.rectTransform, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0f, -42f), new Vector2(460f, 280f));
            hero.preserveAspect = true;

            var msg = UiKit.CreateText("FBMsg", card.transform, "<color=#FFE44D>JOIN</color>\nFACEBOOK GROUP\n<color=#FFE44D>GET 500 COINS!</color>", 54f, Color.white, TextAlignmentOptions.Center, FontStyles.Bold, TextStroke.Medium);
            UiKit.SetAnchor(msg.rectTransform, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 0), new Vector2(0f, 128f), new Vector2(-48f, 254f));

            var sub = UiKit.CreateText("FBSub", card.transform, "BECOME MEMBER OF OUR LUDO VIBE COMMUNITY!", 25f, new Color(1f, 1f, 1f, 0.92f), TextAlignmentOptions.Center, FontStyles.Bold, TextStroke.Small);
            UiKit.SetAnchor(sub.rectTransform, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 0), new Vector2(0f, 44f), new Vector2(-40f, 50f));

            // Glossy Blue "f JOIN ON Facebook" button
            var btn = UiKit.CreateGlossyButton("FBJoinBtn", box, string.Empty, "blue", 36f, () =>
            {
                if (_app.State.Data.FbClaimed) { _app.ShowToast("Already joined Ludo Vibe Community!"); Close(); return; }
                _app.State.Data.FbClaimed = true;
                _app.GrantCoins(500, null);
                OpenCongrats("WELCOME TO COMMUNITY", "+500 COINS", false);
            });
            UiKit.SetAnchor(btn.GetComponent<RectTransform>(), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0f, 16f), new Vector2(620f, 130f));

            var fCircle = UiKit.CreateImage("FCircle", btn.transform, LudoArtFactory.GetCircleSprite(), Color.white);
            UiKit.SetAnchor(fCircle.rectTransform, new Vector2(0, 0.52f), new Vector2(0, 0.52f), new Vector2(0, 0.5f), new Vector2(56f, 0f), new Vector2(64f, 64f));
            var fTxt = UiKit.CreateText("F", fCircle.transform, "f", 46f, Palette.PrimaryBlue, TextAlignmentOptions.Center, FontStyles.Bold, TextStroke.None);
            UiKit.StretchFill(fTxt.rectTransform, 0, 0, 2, 0);

            var joinTxt = UiKit.CreateText("JoinTxt", btn.transform, _app.State.Data.FbClaimed ? "ALREADY JOINED" : "JOIN ON Facebook", 38f, Color.white, TextAlignmentOptions.Left, FontStyles.Bold, TextStroke.Small);
            UiKit.SetAnchor(joinTxt.rectTransform, new Vector2(0, 0), new Vector2(1, 1), new Vector2(0.5f, 0.5f), new Vector2(72f, 4f), new Vector2(-148f, -12f));
        }

        // ==================== 7. SPECIAL 50K COIN OFFER (exact 06_part2.png right) ====================
        public void OpenCoinOffer()
        {
            var box = PrepareModalBox(ModalId.CoinOffer, 900f, 1120f);

            var card = UiKit.CreatePanel("ChestCard", box, "chest_card", false);
            UiKit.StretchFill(card.rectTransform, 0f, 0f, 76f, 184f);

            var ribbon = UiKit.CreateRedRibbon("OfferRibbon", box, "SPECIAL COIN OFFER", 800f, 128f, 38f);
            UiKit.SetAnchor(ribbon, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 0.5f), new Vector2(0f, -68f), new Vector2(800f, 128f));
            UiKit.CreateCloseButton(box, () => Close(), new Vector2(-10f, -72f));

            var amt = UiKit.CreateText("ChestAmt", card.transform, "50,000 COINS", 72f, Color.white, TextAlignmentOptions.Center, FontStyles.Bold, TextStroke.Medium);
            UiKit.SetAnchor(amt.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0f, -86f), new Vector2(0, 96f));

            var chest = UiKit.CreateImage("ChestHero", card.transform, LudoArtFactory.GetTreasureChestSprite(), Color.white);
            UiKit.SetAnchor(chest.rectTransform, new Vector2(0.5f, 0.40f), new Vector2(0.5f, 0.40f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(460f, 460f));
            chest.preserveAspect = true;

            var btn = UiKit.CreateGlossyButton("BuyChestBtn", box, string.Empty, "green", 38f, () =>
                _app.BuyPack("50,000 Coin Chest", 50000, 0, "50,000 COINS"));
            UiKit.SetAnchor(btn.GetComponent<RectTransform>(), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0f, 18f), new Vector2(540f, 128f));
            var p1 = UiKit.CreateText("P1", btn.transform, "$0.21", 50f, Color.white, TextAlignmentOptions.Center, FontStyles.Bold, TextStroke.Small);
            UiKit.SetAnchor(p1.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0, -10f), new Vector2(0, 62f));
            var p2 = UiKit.CreateText("P2", btn.transform, "<s>$1.21</s>", 25f, new Color(1, 1, 1, 0.82f), TextAlignmentOptions.Center, FontStyles.Bold, TextStroke.None);
            UiKit.SetAnchor(p2.rectTransform, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 0), new Vector2(0, 14f), new Vector2(0, 34f));

            var save54 = UiKit.CreateCircularBadge("Save54", btn.transform, "SAVE\n54%", 94f, true, 19f);
            UiKit.SetAnchor(save54.rectTransform, new Vector2(1, 1), new Vector2(1, 1), new Vector2(0.5f, 0.5f), new Vector2(8f, -4f), new Vector2(94f, 94f));
        }

        // ==================== 8. DAILY SPIN WHEEL (floating cleanly on scrim — exact ludo.html!) ====================
        public void OpenDailySpin()
        {
            if (!_app.State.LiveOpsEnabled)
            {
                SfxManager.Instance?.Play(SfxId.Invalid);
                _app.ShowToast("Live events are currently unavailable.");
                return;
            }
            var box = PrepareModalBox(ModalId.DailySpin, 920f, 1140f);

            var ribbon = UiKit.CreateRedRibbon("SpinRibbon", box, "DAILY SPIN", 780f, 132f, 50f);
            UiKit.SetAnchor(ribbon, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0f, -12f), new Vector2(780f, 132f));
            UiKit.CreateCloseButton(box, () => Close(), new Vector2(-12f, -24f));

            var wheelImg = UiKit.CreateImage("SpinWheel", box, LudoArtFactory.GetSpinWheelSprite(), Color.white);
            RectTransform wheelRt = wheelImg.rectTransform;
            UiKit.SetAnchor(wheelRt, new Vector2(0.5f, 0.52f), new Vector2(0.5f, 0.52f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(680f, 680f));
            wheelRt.localRotation = Quaternion.Euler(0f, 0f, _wheelAngle);

            var prizes = GameCatalog.SpinWheelPrizes;
            float step = 360f / prizes.Length;
            for (int i = 0; i < prizes.Length; i++)
            {
                float deg = -i * step;
                float rad = (90f + deg) * Mathf.Deg2Rad;
                var lt = UiKit.CreateText($"P_{i}", wheelRt, prizes[i].Coins.ToString(), 36f, Palette.TextLight, TextAlignmentOptions.Center, FontStyles.Bold, TextStroke.Medium);
                UiKit.SetAnchor(lt.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                    new Vector2(Mathf.Cos(rad) * 212f, Mathf.Sin(rad) * 212f), new Vector2(140f, 56f));
                lt.rectTransform.localRotation = Quaternion.Euler(0f, 0f, deg);
            }

            var hubTxt = UiKit.CreateText("HubSpin", wheelRt, "SPIN", 28f, Palette.Hex("#5C2200"), TextAlignmentOptions.Center, FontStyles.Bold, TextStroke.None);
            UiKit.SetAnchor(hubTxt.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(110f, 50f));

            // Sharp Triangular Red Pointer at Top
            var ptr = UiKit.CreateImage("Pointer", box, LudoArtFactory.GetWheelPointerSprite(), Color.white);
            UiKit.SetAnchor(ptr.rectTransform, new Vector2(0.5f, 0.52f), new Vector2(0.5f, 0.52f), new Vector2(0.5f, 0.5f), new Vector2(0f, 344f), new Vector2(82f, 82f));

            bool canSpin = _app.State.CanSpinDailyNow(out TimeSpan spinCooldown);
            string spinLabel = canSpin ? "SPIN NOW!" : $"NEXT SPIN {(int)spinCooldown.TotalHours:00}:{spinCooldown.Minutes:00}:{spinCooldown.Seconds:00}";
            var spinBtn = UiKit.CreateGlossyButton("SpinGoBtn", box, spinLabel, canSpin ? "gold_white" : "dark", canSpin ? 50f : 34f, null);
            UiKit.SetAnchor(spinBtn.GetComponent<RectTransform>(), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0f, 18f), new Vector2(610f, 134f));
            spinBtn.interactable = canSpin;
            spinBtn.onClick.AddListener(() =>
            {
                if (!_app.State.LiveOpsEnabled) { _app.ShowToast("Live events are currently unavailable."); Close(true); return; }
                if (_spinning) return;
                if (!_app.State.CanSpinDailyNow(out TimeSpan rem))
                {
                    SfxManager.Instance?.Play(SfxId.Invalid);
                    _app.ShowToast($"Next spin in {(int)rem.TotalHours}h {rem.Minutes:00}m!");
                    return;
                }
                SfxManager.Instance?.Play(SfxId.Click);
                _spinCo = StartCoroutine(SpinWheelRoutine(wheelRt, spinBtn));
            });
        }

        private IEnumerator SpinWheelRoutine(RectTransform wheelRt, UnityEngine.UI.Button spinBtn)
        {
            _spinning = true;
            if (spinBtn != null) spinBtn.interactable = false;

            var prizes = GameCatalog.SpinWheelPrizes;
            int winIdx = UnityEngine.Random.Range(0, prizes.Length);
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

            _spinCo = null;
            _spinning = false;
            if (_activeModal != ModalId.DailySpin || wheelRt == null || !_app.State.LiveOpsEnabled) yield break;

            _wheelAngle = targetAngle % 360f;
            int won = prizes[winIdx].Coins;
            _app.MarkSpinClaimed();
            _app.GrantCoins(won, null);
            OpenCongrats("DAILY SPIN WIN!", $"+{won:N0} COINS", false);
        }

        // ==================== 9. ITEM PREVIEW (exact 07_part2.png right) ====================
        public void OpenItemPreview(bool isDice, string id)
        {
            var box = PrepareModalBox(ModalId.ItemPreview, 860f, 960f);

            var card = UiKit.CreatePanel("PreviewCard", box, "cream", false);
            UiKit.StretchFill(card.rectTransform);
            UiKit.CreateCloseButton(box, () => Close(), new Vector2(-12f, -12f));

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

            var title = UiKit.CreateText("ItemTitle", card.transform, itemName, 58f, Palette.Hex("#301A08"), TextAlignmentOptions.Center, FontStyles.Bold, TextStroke.None);
            UiKit.SetAnchor(title.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0f, -48f), new Vector2(0, 74f));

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
            string btnTxt = equipped ? "EQUIPPED" : owned ? "EQUIP NOW" : $"WATCH ADS ({prog}/{req})";
            var cta = UiKit.CreateGlossyButton("ItemCta", card.transform, btnTxt, btnStyle, 38f, () =>
            {
                if (equipped) { Close(); return; }
                if (owned)
                {
                    if (isDice) _app.State.EquipDice(id); else _app.State.EquipToken(id);
                    SfxManager.Instance?.Play(SfxId.Equip);
                    _app.ShowToast($"Equipped {itemName}!");
                    _app.RefreshAllViews();
                    Close(true);
                    return;
                }
                if (_app.Ads == null || !_app.Ads.IsRewardedReady("unlock_skin"))
                {
                    SfxManager.Instance?.Play(SfxId.Invalid);
                    _app.ShowToast("Rewarded ads are currently unavailable.");
                    return;
                }
                bool handled = false;
                _app.Ads.ShowRewardedVerified("unlock_skin", res =>
                {
                    if (handled) return;
                    handled = true;
                    if (!res.Completed || string.IsNullOrEmpty(res.VerificationToken))
                    {
                        SfxManager.Instance?.Play(SfxId.Invalid);
                        _app.ShowToast(string.IsNullOrEmpty(res.FailureReason) ? "Watch full ad to unlock!" : res.FailureReason);
                        return;
                    }
                    if (!_app.State.RecordTransactionId($"skin_ad_{res.VerificationToken}")) return;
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
            });
            UiKit.SetAnchor(cta.GetComponent<RectTransform>(), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0f, 48f), new Vector2(700f, 128f));

            if (!owned)
            {
                var pIc = UiKit.CreateImage("Play", cta.transform, LudoArtFactory.GetPlayTriangleSprite(), Palette.WarmBrownText);
                UiKit.SetAnchor(pIc.rectTransform, new Vector2(0.11f, 0.54f), new Vector2(0.11f, 0.54f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(30f, 30f));
            }
            else if (equipped)
            {
                var chk = UiKit.CreateImage("Chk", cta.transform, LudoArtFactory.GetCheckmarkSprite(), Color.white);
                UiKit.SetAnchor(chk.rectTransform, new Vector2(0.24f, 0.54f), new Vector2(0.24f, 0.54f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(38f, 38f));
            }
        }

        // ==================== 10. CONGRATULATIONS (exact 07_part3.png bottom) ====================
        public void OpenCongrats(string subtitle, string rewardLabel, bool isNoAds)
        {
            SfxManager.Instance?.Play(SfxId.Win);
            var box = PrepareModalBox(ModalId.Congrats, 940f, 1080f);

            var ribbon = UiKit.CreateRedRibbon("CongratsRibbon", box, "CONGRATULATIONS!", 890f, 140f, 46f);
            UiKit.SetAnchor(ribbon, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0f, -10f), new Vector2(890f, 140f));

            var sub = UiKit.CreateText("Sub", box, subtitle, 34f, Palette.Hex("#BFD8FF"), TextAlignmentOptions.Center, FontStyles.Bold, TextStroke.Small);
            UiKit.SetAnchor(sub.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0f, -168f), new Vector2(0, 52f));

            var rays = UiKit.CreateImage("Rays", box, LudoArtFactory.GetSunburstSprite("sun_congrats", new Color(1f, 0.9f, 0.36f, 0.38f), Color.clear, true), Color.white);
            _congratsRaysRt = rays.rectTransform;
            UiKit.SetAnchor(_congratsRaysRt, new Vector2(0.5f, 0.52f), new Vector2(0.5f, 0.52f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(600f, 600f));

            var graphic = UiKit.CreateImage("Graphic", box, isNoAds ? LudoArtFactory.GetNoAdsSprite() : LudoArtFactory.GetCoinStackSprite(), Color.white);
            UiKit.SetAnchor(graphic.rectTransform, new Vector2(0.5f, 0.52f), new Vector2(0.5f, 0.52f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(330f, 330f));

            var amt = UiKit.CreateText("Amount", box, rewardLabel, 68f, Palette.Hex("#FFE047"), TextAlignmentOptions.Center, FontStyles.Bold, TextStroke.Medium);
            UiKit.SetAnchor(amt.rectTransform, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 0), new Vector2(0f, 198f), new Vector2(0, 92f));

            var btn = UiKit.CreateGlossyButton("CollectBtn", box, "COLLECT", "gold", 46f, () => Close());
            UiKit.SetAnchor(btn.GetComponent<RectTransform>(), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0f, 24f), new Vector2(600f, 132f));
        }

        // ==================== 11. PLAYER PROFILE ====================
        public void OpenProfile()
        {
            var box = PrepareModalBox(ModalId.Profile, 880f, 920f);
            var card = UiKit.CreatePanel("ProfileCard", box, "navy", false);
            UiKit.StretchFill(card.rectTransform);
            UiKit.CreateCloseButton(box, () => Close(), new Vector2(-12f, -12f));

            var title = UiKit.CreateText("Title", card.transform, "PLAYER PROFILE", 50f, Palette.TextGold, TextAlignmentOptions.Center, FontStyles.Bold, TextStroke.Medium);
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

            var inputBg = UiKit.CreatePanel("NameInputBg", card.transform, "pill", true);
            UiKit.SetAnchor(inputBg.rectTransform, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0f, -372f), new Vector2(760f, 108f));
            var input = inputBg.gameObject.AddComponent<TMP_InputField>();
            input.characterLimit = 16;

            var textArea = UiKit.CreateRect("TextArea", inputBg.transform);
            UiKit.StretchFill(textArea, 24f, 24f, 12f, 12f);
            var inputTxt = UiKit.CreateText("Text", textArea, _app.State.Data.PlayerName, 36f, Palette.TextLight, TextAlignmentOptions.Center, FontStyles.Bold, TextStroke.Small);
            UiKit.StretchFill(inputTxt.rectTransform);
            input.textViewport = textArea;
            input.textComponent = inputTxt;
            input.text = _app.State.Data.PlayerName;

            var stats = UiKit.CreateText("Stats", card.transform,
                $"Wins: <color=#FFE047>{_app.State.Data.Wins}</color>    •    Matches: <color=#FFE047>{_app.State.Data.Matches}</color>    •    No Ads: <color=#23FB43>{_app.State.Data.NoAdsDays}d</color>",
                30f, Palette.Hex("#B8DCFF"), TextAlignmentOptions.Center, FontStyles.Bold, TextStroke.Small);
            UiKit.SetAnchor(stats.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0f, -528f), new Vector2(-40f, 64f));

            var saveBtn = UiKit.CreateGlossyButton("SaveProfileBtn", card.transform, "SAVE PROFILE", "gold", 40f, () =>
            {
                _app.State.SetProfile(input.text, selectedAvatar);
                _app.RefreshAllViews();
                _app.ShowToast("Profile Updated!");
                Close(true);
            });
            UiKit.SetAnchor(saveBtn.GetComponent<RectTransform>(), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0f, 52f), new Vector2(680f, 124f));
        }

        // ==================== 12. SETTINGS & PAUSE ====================
        public void OpenSettings(bool inMatch)
        {
            var box = PrepareModalBox(ModalId.Settings, 900f, inMatch ? 1240f : 1060f);
            var card = UiKit.CreatePanel("SettingsCard", box, "navy", false);
            UiKit.StretchFill(card.rectTransform);
            UiKit.CreateCloseButton(box, () => Close(), new Vector2(-12f, -12f));

            var title = UiKit.CreateText("Title", card.transform, inMatch ? "PAUSED & SETTINGS" : "SETTINGS", 50f, Palette.TextGold, TextAlignmentOptions.Center, FontStyles.Bold, TextStroke.Medium);
            UiKit.SetAnchor(title.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0f, -34f), new Vector2(0, 68f));

            var sfxRow = UiKit.CreatePanel("SfxToggleRow", card.transform, "pill", false);
            UiKit.SetAnchor(sfxRow.rectTransform, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0f, -124f), new Vector2(800f, 104f));
            var sfxLbl = UiKit.CreateText("Lbl", sfxRow.transform, "Sound Effects", 34f, Palette.TextLight, TextAlignmentOptions.Left, FontStyles.Bold, TextStroke.Small);
            UiKit.SetAnchor(sfxLbl.rectTransform, new Vector2(0, 0.5f), new Vector2(0.6f, 0.5f), new Vector2(0, 0.5f), new Vector2(30f, 0f), new Vector2(0, 60f));
            bool soundOn = _app.State.Data.SoundOn;
            var sfxBtn = UiKit.CreateGlossyButton("SoundToggle", sfxRow.transform, soundOn ? "ON" : "OFF", soundOn ? "green" : "red", 32f, () =>
            {
                _app.ToggleSound();
                OpenSettings(inMatch);
            });
            UiKit.SetAnchor(sfxBtn.GetComponent<RectTransform>(), new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-24f, 0f), new Vector2(180f, 76f));

            BuildVolumeSlider(card.transform, "Music Volume", -254f, _app.State.Data.MusicVolume, v => _app.SetMusicVolume(v));
            BuildVolumeSlider(card.transform, "SFX Volume",   -362f, _app.State.Data.SfxVolume,   v => _app.SetSfxVolume(v));

            var themeLbl = UiKit.CreateText("ThemeLbl", card.transform, "LUDO ARENA THEME", 28f, Palette.Hex("#A8DAFF"), TextAlignmentOptions.Center, FontStyles.Bold, TextStroke.Small);
            UiKit.SetAnchor(themeLbl.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0f, -482f), new Vector2(0, 44f));

            var themeRow = UiKit.CreateRect("ThemeRow", card.transform);
            UiKit.SetAnchor(themeRow, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0f, -536f), new Vector2(800f, 106f));
            var thlg = themeRow.gameObject.AddComponent<UnityEngine.UI.HorizontalLayoutGroup>();
            thlg.spacing = 20f; thlg.childControlWidth = true; thlg.childControlHeight = true; thlg.childForceExpandWidth = true; thlg.childForceExpandHeight = true;

            UiKit.CreateGlossyButton("ThemeBlue",  themeRow, "Royal Blue", "blue",  29f, () => _app.SetArenaTheme(ArenaTheme.RoyalBlue));
            UiKit.CreateGlossyButton("ThemeRed",   themeRow, "Crimson",    "red",   29f, () => _app.SetArenaTheme(ArenaTheme.Crimson));
            UiKit.CreateGlossyButton("ThemeGreen", themeRow, "Emerald",    "green", 29f, () => _app.SetArenaTheme(ArenaTheme.Emerald));

            if (_app.State.LiveOpsEnabled)
            {
                var shortRow = UiKit.CreateRect("ShortcutsRow", card.transform);
                UiKit.SetAnchor(shortRow, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0f, -680f), new Vector2(800f, 104f));
                var shlg = shortRow.gameObject.AddComponent<UnityEngine.UI.HorizontalLayoutGroup>();
                shlg.spacing = 22f; shlg.childControlWidth = true; shlg.childControlHeight = true; shlg.childForceExpandWidth = true; shlg.childForceExpandHeight = true;

                UiKit.CreateGlossyButton("GoDaily",  shortRow, "Daily Rewards",  "orange", 30f, OpenDailyRewards);
                UiKit.CreateGlossyButton("GoDiwali", shortRow, "Diwali Special", "blue",   30f, OpenDiwaliSpecial);
            }

            if (inMatch)
            {
                bool isOnline = _app.LudoView != null && _app.LudoView.IsOnlineMatch;
                var resumeBtn = UiKit.CreateGlossyButton("ResumeBtn", card.transform, "RESUME MATCH", "green", 36f, () => Close());
                UiKit.SetAnchor(resumeBtn.GetComponent<RectTransform>(), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0f, isOnline ? 180f : 286f), new Vector2(760f, 110f));

                if (!isOnline)
                {
                    var restartBtn = UiKit.CreateGlossyButton("RestartBtn", card.transform, "RESTART MATCH", "blue", 34f, () =>
                    {
                        Close(true);
                        _app.RestartActiveMatch();
                    });
                    UiKit.SetAnchor(restartBtn.GetComponent<RectTransform>(), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0f, 160f), new Vector2(760f, 106f));
                }

                var leaveBtn = UiKit.CreateGlossyButton("LeaveBtn", card.transform, isOnline ? "LEAVE ONLINE MATCH" : "LEAVE MATCH TO LOBBY", "red", 34f, () =>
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

            var lbl = UiKit.CreateText("Lbl", row.transform, label, 28f, Palette.TextLight, TextAlignmentOptions.Left, FontStyles.Bold, TextStroke.Small);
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

        // ==================== 13. VICTORY PODIUM (exact wireframe 04.png right) ====================
        public void OpenVictory(GameMode mode, List<MatchRankingEntry> rankings, int humanPrize, string matchId = null, bool isOnlineFriendly = false)
        {
            _lastVictoryPrize = humanPrize;
            _lastVictoryMatchId = matchId ?? string.Empty;
            _victoryDoubled = false;

            var box = PrepareModalBox(ModalId.Victory, 920f, 1180f);

            bool humanWon = rankings != null && rankings.Count > 0 && rankings[0].IsHuman;
            var vTx = string.IsNullOrEmpty(matchId) ? null : _app.Transactions.FindTransaction(matchId);
            bool isPractice = vTx != null && vTx.IsPractice;
            string ribbonTitle;
            if (isOnlineFriendly && rankings != null && rankings.Count > 0)
                ribbonTitle = $"{rankings[0].Name} WINS!";
            else if (humanWon && mode == GameMode.LocalMultiplayer)
                ribbonTitle = $"{rankings[0].Name} WINS!";
            else if (isPractice)
                ribbonTitle = humanWon ? "PRACTICE WIN!" : "PRACTICE COMPLETE";
            else
                ribbonTitle = humanWon ? "VICTORY!" : "MATCH COMPLETE";
            var ribbon = UiKit.CreateRedRibbon("VictoryRibbon", box, ribbonTitle, 840f, 138f, (mode == GameMode.LocalMultiplayer || isOnlineFriendly) ? 42f : 52f);
            UiKit.SetAnchor(ribbon, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), Vector2.zero, new Vector2(840f, 138f));

            var card = UiKit.CreatePanel("VictoryCard", box, "navy", false);
            UiKit.SetAnchor(card.rectTransform, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0f, -156f), new Vector2(900f, 640f));

            var list = UiKit.CreateRect("PodiumList", card.transform);
            UiKit.StretchFill(list, 36f, 36f, 36f, 36f);
            var vlg = list.gameObject.AddComponent<UnityEngine.UI.VerticalLayoutGroup>();
            vlg.spacing = 22f; vlg.childControlWidth = true; vlg.childControlHeight = false; vlg.childForceExpandWidth = true;

            string[] ranks = { "#1", "#2", "#3", "#4" };
            for (int i = 0; i < rankings.Count; i++)
            {
                var r = rankings[i];
                var row = UiKit.CreatePanel($"Rank_{i}", list, i == 0 ? "orange" : "pill", false);
                row.rectTransform.sizeDelta = new Vector2(0f, 122f);

                if (i == 0)
                {
                    var cr = UiKit.CreateImage("Crown", row.transform, LudoArtFactory.GetCrownSprite(), Color.white);
                    UiKit.SetAnchor(cr.rectTransform, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(28f, 2f), new Vector2(64f, 64f));
                }
                else
                {
                    var rk = UiKit.CreateText("Rk", row.transform, ranks[Mathf.Min(i, 3)], 42f, Palette.TextSoftBlue, TextAlignmentOptions.Center, FontStyles.Bold, TextStroke.Small);
                    UiKit.SetAnchor(rk.rectTransform, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(18f, 0f), new Vector2(84f, 64f));
                }

                var tok = UiKit.CreateImage("Tok", row.transform, LudoArtFactory.GetTokenSprite(_app.State.Data.EquippedToken, r.Color), Color.white);
                UiKit.SetAnchor(tok.rectTransform, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(114f, 0f), new Vector2(68f, 68f));
                tok.preserveAspect = true;

                var nm = UiKit.CreateText("Name", row.transform, r.Name, 36f, i == 0 ? Palette.GoldSoft : Palette.TextLight, TextAlignmentOptions.Left, FontStyles.Bold, TextStroke.Small);
                UiKit.SetAnchor(nm.rectTransform, new Vector2(0, 0.5f), new Vector2(1, 0.5f), new Vector2(0, 0.5f), new Vector2(202f, 0f), new Vector2(-460f, 64f));

                if (i == 0 && (isPractice || isOnlineFriendly))
                {
                    var rw = UiKit.CreateText("Reward", row.transform, isOnlineFriendly ? "FRIENDLY" : "PRACTICE", 26f, Palette.GoldBright, TextAlignmentOptions.Right, FontStyles.Bold, TextStroke.Small);
                    UiKit.SetAnchor(rw.rectTransform, new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-24f, 0f), new Vector2(190f, 64f));
                }
                else if (i == 0)
                {
                    var rc = UiKit.CreateImage("Coin", row.transform, LudoArtFactory.GetCoinSprite(), Color.white);
                    UiKit.SetAnchor(rc.rectTransform, new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-176f, 0f), new Vector2(52f, 52f));
                    var rw = UiKit.CreateText("Reward", row.transform, $"+{r.Reward:N0}", 38f, Palette.GoldBright, TextAlignmentOptions.Right, FontStyles.Bold, TextStroke.Small);
                    UiKit.SetAnchor(rw.rectTransform, new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-24f, 0f), new Vector2(150f, 64f));
                }
                else
                {
                    var rw = UiKit.CreateText("Reward", row.transform, "—", 36f, Palette.TextSoftBlue, TextAlignmentOptions.Right, FontStyles.Bold, TextStroke.None);
                    UiKit.SetAnchor(rw.rectTransform, new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-28f, 0f), new Vector2(140f, 64f));
                }
            }

            if (!isOnlineFriendly)
            {
                var btnRow = UiKit.CreateRect("VicBtns", box);
                UiKit.SetAnchor(btnRow, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0f, 166f), new Vector2(900f, 130f));
                var bh = btnRow.gameObject.AddComponent<UnityEngine.UI.HorizontalLayoutGroup>();
                bh.spacing = 28f; bh.childControlWidth = true; bh.childControlHeight = true; bh.childForceExpandWidth = true; bh.childForceExpandHeight = true;

                UiKit.CreateGlossyButton("PlayAgainBtn", btnRow, "PLAY AGAIN", "blue", 38f, () =>
                {
                    Close(true);
                    _app.RestartActiveMatch();
                });

                if (humanPrize > 0)
                {
                    UnityEngine.UI.Button dblBtn = null;
                    dblBtn = UiKit.CreateGlossyButton("DoubleRewardBtn", btnRow, "2X REWARD", "gold", 38f, () =>
                    {
                        if (_victoryDoubled) return;
                        if (_app.Ads == null || !_app.Ads.IsRewardedReady("victory_double"))
                        {
                            SfxManager.Instance?.Play(SfxId.Invalid);
                            _app.ShowToast("Rewarded ads are currently unavailable.");
                            return;
                        }
                        bool handled = false;
                        _app.Ads.ShowRewardedVerified("victory_double", res =>
                        {
                            if (handled) return;
                            handled = true;
                            if (!res.Completed || string.IsNullOrEmpty(res.VerificationToken))
                            {
                                SfxManager.Instance?.Play(SfxId.Invalid);
                                _app.ShowToast(string.IsNullOrEmpty(res.FailureReason) ? "Watch full ad for 2X bonus!" : res.FailureReason);
                                return;
                            }
                            if (_victoryDoubled) return;
                            if (!string.IsNullOrEmpty(_lastVictoryMatchId))
                            {
                                if (!_app.Transactions.TryClaimDoubleReward(_lastVictoryMatchId, out int bonus))
                                {
                                    _app.ShowToast("2X Bonus already claimed!");
                                    if (dblBtn != null) dblBtn.gameObject.SetActive(false);
                                    return;
                                }
                                _victoryDoubled = true;
                                SfxManager.Instance?.Play(SfxId.Coin);
                                _app.ShowToast($"2X Bonus! +{bonus:N0} Extra Coins!");
                                _app.RefreshAllViews();
                            }
                            else
                            {
                                _victoryDoubled = true;
                                _app.GrantCoins(_lastVictoryPrize, $"2X Bonus! +{_lastVictoryPrize:N0} Extra Coins!", $"dbl_{res.VerificationToken}");
                            }
                            if (dblBtn != null) dblBtn.gameObject.SetActive(false);
                        });
                    });
                    var pIc = UiKit.CreateImage("Play", dblBtn.transform, LudoArtFactory.GetPlayTriangleSprite(), Palette.WarmBrownText);
                    UiKit.SetAnchor(pIc.rectTransform, new Vector2(0.12f, 0.54f), new Vector2(0.12f, 0.54f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(28f, 28f));
                }
            }

            var lobbyBtn = UiKit.CreateGlossyButton("BackLobbyBtn", box, "BACK TO LOBBY", "green", 38f, () =>
            {
                Close(true);
                _app.LeaveActiveMatchToLobby();
            });
            UiKit.SetAnchor(lobbyBtn.GetComponent<RectTransform>(), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0f, 16f), new Vector2(660f, 118f));
        }
    }
}
