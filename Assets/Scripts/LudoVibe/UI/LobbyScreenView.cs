using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace LudoVibe
{
    /// <summary>
    /// Main Lobby Screen matching ludo.html: Top HUD, Left/Right meta buttons with countdown timers,
    /// floating Ludo Vibe logo, 2x2 glossy mode cards, and 5-tab Bottom Nav Bar.
    /// </summary>
    public sealed class LobbyScreenView : MonoBehaviour
    {
        private LudoVibeApp _app;
        private TextMeshProUGUI _coinText;
        private TextMeshProUGUI _nameText;
        private UnityEngine.UI.Image _avatarImg;
        private TextMeshProUGUI _spinTimerText;
        private TextMeshProUGUI _noAdsTimerText;
        private GameObject _spinNotifDot;
        private GameObject _adBanner;
        private RectTransform _logoRect;
        private Vector2 _logoBasePos;

        public void Build(LudoVibeApp app, RectTransform parent)
        {
            _app = app;

            // Background radial gradient + tilted tile pattern
            var (c, m, e) = Palette.LobbyGradient;
            var bg = UiKit.CreateImage("LobbyBg", parent, LudoArtFactory.GetRadialBgSprite("bg_lobby", c, m, e), Color.white);
            UiKit.StretchFill(bg.rectTransform);
            UiKit.CreatePatternBackground(parent);

            // Top HUD bar
            UiKit.CreateTopBar(
                parent,
                showBack: false,
                onBack: null,
                onProfileClick: () => _app.OpenModal(ModalId.Profile),
                onCoinClick: () => _app.GoScreen(ScreenId.Shop),
                onSettingsClick: () => _app.OpenModal(ModalId.Settings),
                out _coinText,
                out _nameText,
                out _avatarImg);

            // Hero Row (Left meta buttons + Center Logo + Right meta buttons)
            var heroRow = UiKit.CreateRect("HeroRow", parent);
            UiKit.SetAnchor(heroRow, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0f, -126f), new Vector2(-36f, 430f));

            // Left Meta Column: Daily Spin + FB Group
            BuildMetaButton(heroRow, "MetaSpin", new Vector2(0, 1), new Vector2(96, -86),
                LudoArtFactory.GetSpinWheelSprite(), "DAILY SPIN", "!", Palette.HighlightRed, true,
                out _spinTimerText, out _spinNotifDot, () => _app.OpenModal(ModalId.DailySpin));

            BuildMetaButton(heroRow, "MetaFB", new Vector2(0, 1), new Vector2(96, -304),
                LudoArtFactory.GetCoinSprite(), "FB GROUP", "+500", Palette.PrimaryBlue, false,
                out _, out _, () => _app.OpenModal(ModalId.FacebookGroup));

            // Right Meta Column: Get Coin (Reward Rush) + No Ads Offer
            BuildMetaButton(heroRow, "MetaGetCoin", new Vector2(1, 1), new Vector2(-96, -86),
                LudoArtFactory.GetCoinStackSprite(), "GET COIN", "FREE", Palette.HighlightRed, false,
                out _, out _, () => _app.OpenModal(ModalId.RewardRush));

            BuildMetaButton(heroRow, "MetaNoAds", new Vector2(1, 1), new Vector2(-96, -304),
                LudoArtFactory.GetNoAdsSprite(), "NO ADS OFFER", "50%", Palette.HighlightRed, true,
                out _noAdsTimerText, out _, () => _app.OpenModal(ModalId.RenewNoAds));

            // Center Hero Logo with crisp L-U-D-O letters + VIBE badge
            var logo = UiKit.CreateImage("HeroLogo", heroRow, LudoArtFactory.GetHeroLogoSprite(), Color.white);
            _logoRect = logo.rectTransform;
            _logoBasePos = new Vector2(0f, -14f);
            UiKit.SetAnchor(_logoRect, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), _logoBasePos, new Vector2(540f, 372f));

            string[] letters = { "L", "U", "D", "O" };
            Color[] lColors = { Palette.YellowMain, Palette.RedMain, Palette.BlueMain, Palette.GreenMain };
            float[] lXs = { -164f, -56f, 56f, 164f };
            for (int i = 0; i < 4; i++)
            {
                var lt = UiKit.CreateText($"Logo_{letters[i]}", _logoRect, letters[i], 64f, lColors[i]);
                UiKit.SetAnchor(lt.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(lXs[i], 36f), new Vector2(96f, 96f));
            }
            var vibeTxt = UiKit.CreateText("LogoVibe", _logoRect, "VIBE", 76f, Palette.TextLight);
            var vibeOut = vibeTxt.GetComponent<UnityEngine.UI.Outline>();
            if (vibeOut != null) { vibeOut.effectColor = Palette.WarmBrownText; vibeOut.effectDistance = new Vector2(3.5f, -3.5f); }
            UiKit.SetAnchor(vibeTxt.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -56f), new Vector2(360f, 92f));

            // 2x2 Glossy Mode Cards Grid
            var gridRt = UiKit.CreateRect("ModesGrid", parent);
            UiKit.SetAnchor(gridRt, new Vector2(0, 0), new Vector2(1, 1), new Vector2(0.5f, 0.5f), new Vector2(0f, -144f), new Vector2(-88f, -844f));

            var grid = gridRt.gameObject.AddComponent<UnityEngine.UI.GridLayoutGroup>();
            grid.constraint = UnityEngine.UI.GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = 2;
            grid.spacing = new Vector2(30f, 30f);
            grid.cellSize = new Vector2(476f, 446f);
            grid.childAlignment = TextAnchor.MiddleCenter;

            BuildModeCard(gridRt, "ModeVsAI", "vs Computer", "gold", "ai", null, () => _app.OpenSetup(GameMode.VsComputer));
            BuildModeCard(gridRt, "ModeLocal", "Local Multiplayer", "green", "local", null, () => _app.OpenSetup(GameMode.LocalMultiplayer));
            BuildModeCard(gridRt, "ModeSnake", "Snake Ladder", "purple", "snake", null, () => _app.OpenSetup(GameMode.SnakeLadder));
            BuildModeCard(gridRt, "ModeOnline", "Online", "silver", "online", "Coming Soon", () => _app.ShowToast("Online Multiplayer Coming Soon! Play vs Computer or Local now."));

            // Bottom Nav Bar
            UiKit.CreateBottomNavBar(parent, ScreenId.Lobby, id => _app.GoScreen(id), mId => _app.OpenModal(mId), out _adBanner);
        }

        private void BuildMetaButton(
            RectTransform parent,
            string name,
            Vector2 anchorCorner,
            Vector2 pos,
            Sprite icon,
            string label,
            string badgeText,
            Color badgeColor,
            bool hasTimer,
            out TextMeshProUGUI timerOut,
            out GameObject badgeOut,
            System.Action onClick)
        {
            var root = UiKit.CreateRect(name, parent);
            UiKit.SetAnchor(root, anchorCorner, anchorCorner, new Vector2(0.5f, 0.5f), pos, new Vector2(168f, 184f));

            var btn = UiKit.CreateGlossyButton("TileBtn", root, string.Empty, "blue", 22f, onClick);
            UiKit.SetAnchor(btn.GetComponent<RectTransform>(), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(138f, 138f));

            var ic = UiKit.CreateImage("Icon", btn.transform, icon, Color.white);
            UiKit.SetAnchor(ic.rectTransform, new Vector2(0.5f, 0.56f), new Vector2(0.5f, 0.56f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(88f, 88f));

            timerOut = null;
            if (hasTimer)
            {
                var tBg = UiKit.CreateImage("TimerBg", btn.transform, LudoArtFactory.GetButtonSprite("pill"), Color.white, false, UnityEngine.UI.Image.Type.Sliced);
                UiKit.SetAnchor(tBg.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 10f), new Vector2(124f, 34f));
                timerOut = UiKit.CreateText("TimerTxt", tBg.transform, "02:55:40", 19f, Palette.TextGold, TextAlignmentOptions.Center, FontStyles.Bold, false);
                UiKit.StretchFill(timerOut.rectTransform);
            }

            badgeOut = null;
            if (!string.IsNullOrEmpty(badgeText))
            {
                string bStyle = badgeColor == Palette.PrimaryBlue ? "blue" : "red";
                var bImg = UiKit.CreatePanel("Badge", btn.transform, bStyle, false);
                float bw = badgeText.Length <= 2 ? 52f : 90f;
                UiKit.SetAnchor(bImg.rectTransform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 0.5f), new Vector2(-18f, -4f), new Vector2(bw, 44f));
                var bTxt = UiKit.CreateText("BadgeTxt", bImg.transform, badgeText, 21f, Palette.TextLight);
                UiKit.StretchFill(bTxt.rectTransform, 2, 2, 2, 4);
                badgeOut = bImg.gameObject;
            }

            var lbl = UiKit.CreateText("MetaLabel", root, label, 21f, Palette.TextLight);
            UiKit.SetAnchor(lbl.rectTransform, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 0), Vector2.zero, new Vector2(20f, 40f));
        }

        private void BuildModeCard(RectTransform parent, string name, string title, string style, string artKey, string pillText, System.Action onClick)
        {
            var btn = UiKit.CreateGlossyButton(name, parent, string.Empty, style, 36f, onClick);
            var art = UiKit.CreateImage("Art", btn.transform, LudoArtFactory.GetModeArtSprite(artKey), Color.white);
            UiKit.SetAnchor(art.rectTransform, new Vector2(0.5f, 0.58f), new Vector2(0.5f, 0.58f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(310f, 260f));

            var titleTxt = UiKit.CreateText("Title", btn.transform, title, 40f, Palette.TextLight);
            UiKit.SetAnchor(titleTxt.rectTransform, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 0), new Vector2(0f, 24f), new Vector2(-24f, 82f));

            if (!string.IsNullOrEmpty(pillText))
            {
                var pill = UiKit.CreatePanel("ComingSoonPill", btn.transform, "blue", false);
                UiKit.SetAnchor(pill.rectTransform, new Vector2(1, 1), new Vector2(1, 1), new Vector2(1, 1), new Vector2(-18f, -18f), new Vector2(208f, 48f));
                var pTxt = UiKit.CreateText("PillTxt", pill.transform, pillText, 22f, Palette.TextLight);
                UiKit.StretchFill(pTxt.rectTransform, 6, 6, 2, 4);
            }
        }

        public void Refresh(GameStateManager state, string shortTimerText, bool spinClaimed)
        {
            if (state == null || state.Data == null) return;
            if (_coinText != null) _coinText.text = state.Data.Coins.ToString("N0");
            if (_nameText != null) _nameText.text = state.Data.PlayerName;
            if (_avatarImg != null) _avatarImg.sprite = LudoArtFactory.GetAvatarSprite(state.Data.AvatarIndex, false);
            if (_spinTimerText != null) _spinTimerText.text = shortTimerText;
            if (_noAdsTimerText != null) _noAdsTimerText.text = shortTimerText;
            if (_spinNotifDot != null) _spinNotifDot.SetActive(!spinClaimed);
            if (_adBanner != null) _adBanner.SetActive(state.Data.NoAdsDays <= 0);
        }

        private void Update()
        {
            if (_logoRect != null)
            {
                float bob = Mathf.Sin(Time.unscaledTime * 1.8f) * 9f;
                _logoRect.anchoredPosition = _logoBasePos + new Vector2(0f, bob);
            }
        }
    }
}
