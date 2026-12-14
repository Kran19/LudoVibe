using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace LudoVibe
{
    /// <summary>
    /// Main Lobby Screen matching ludo.html 1:1: Top HUD with edit pencil & gold-bordered coin pill,
    /// Left/Right glossy blue meta buttons (Daily Spin, FB Group, Get Coin, No Ads Offer),
    /// floating white-sticker LUDO VIBE hero logo, 2x2 glossy dome mode cards, and protruding 5-tab nav bar.
    /// Serializes all child UI references so the screen can be baked into Main.unity and edited in Edit Mode.
    /// </summary>
    public sealed class LobbyScreenView : MonoBehaviour
    {
        private LudoVibeApp _app;

        [SerializeField] private TopBarRefs _topBar;
        [SerializeField] private BottomNavRefs _bottomNav;
        [SerializeField] private UnityEngine.UI.Button _spinBtn;
        [SerializeField] private UnityEngine.UI.Button _fbBtn;
        [SerializeField] private UnityEngine.UI.Button _getCoinBtn;
        [SerializeField] private UnityEngine.UI.Button _noAdsBtn;
        [SerializeField] private UnityEngine.UI.Button _modeAiBtn;
        [SerializeField] private UnityEngine.UI.Button _modeLocalBtn;
        [SerializeField] private UnityEngine.UI.Button _modeSnakeBtn;
        [SerializeField] private UnityEngine.UI.Button _modeOnlineBtn;
        [SerializeField] private TextMeshProUGUI _spinTimerText;
        [SerializeField] private TextMeshProUGUI _noAdsTimerText;
        [SerializeField] private GameObject _spinNotifDot;
        [SerializeField] private RectTransform _logoRect;
        [SerializeField] private Vector2 _logoBasePos;

        public void Build(RectTransform parent)
        {
            var (c, m, e) = Palette.LobbyGradient;
            var bg = UiKit.CreateImage("LobbyBg", parent, LudoArtFactory.GetRadialBgSprite("bg_lobby", c, m, e), Color.white);
            UiKit.StretchFill(bg.rectTransform);
            UiKit.CreatePatternBackground(parent);

            _topBar = UiKit.CreateTopBar(parent, showBack: false, showSettings: true);

            // Hero Row (Left meta buttons + Center Sticker Logo + Right meta buttons)
            var heroRow = UiKit.CreateRect("HeroRow", parent);
            UiKit.SetAnchor(heroRow, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0f, -134f), new Vector2(-36f, 444f));

            // Left Meta Column: Daily Spin (! + timer) & FB Group (blue 'f' icon, no badge)
            _spinBtn = BuildMetaButton(heroRow, "MetaSpin", new Vector2(0, 1), new Vector2(98, -94),
                LudoArtFactory.GetSpinMiniSprite(), "DAILY SPIN", "!", MetaBadgeKind.CircleWhite, true,
                out _spinTimerText, out _spinNotifDot);

            _fbBtn = BuildMetaButton(heroRow, "MetaFB", new Vector2(0, 1), new Vector2(98, -314),
                LudoArtFactory.GetFbTileSprite(), "FB GROUP", null, MetaBadgeKind.None, false,
                out _, out _);

            // Right Meta Column: Get Coin (red FREE pill) & No Ads Offer (circular gold-rimmed 50% + timer)
            _getCoinBtn = BuildMetaButton(heroRow, "MetaGetCoin", new Vector2(1, 1), new Vector2(-98, -94),
                LudoArtFactory.GetCoinStackSprite(), "GET COIN", "FREE", MetaBadgeKind.PillRed, false,
                out _, out _);

            _noAdsBtn = BuildMetaButton(heroRow, "MetaNoAds", new Vector2(1, 1), new Vector2(-98, -314),
                LudoArtFactory.GetNoAdsSprite(), "NO ADS OFFER", "50%", MetaBadgeKind.CircleGold, true,
                out _noAdsTimerText, out _);

            // Center Floating White-Sticker Hero Logo (exact SVG.heroLogo proportions 480x370 -> 552x426)
            var logo = UiKit.CreateImage("HeroLogo", heroRow, LudoArtFactory.GetHeroLogoSprite(), Color.white);
            _logoRect = logo.rectTransform;
            _logoBasePos = new Vector2(0f, -8f);
            UiKit.SetAnchor(_logoRect, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), _logoBasePos, new Vector2(552f, 426f));

            // Crisp L U D O letters inside the 4 white circles (SVG cx: 46,95,145,194 of 240; cy: 74 of 185)
            string[] letters = { "L", "U", "D", "O" };
            Color[] lColors = { Palette.Hex("#FFD11A"), Palette.Hex("#FF2B3D"), Palette.Hex("#2CA3FF"), Palette.Hex("#1FD636") };
            float[] svgXs = { 46f, 95f, 145f, 194f };
            for (int i = 0; i < 4; i++)
            {
                float lx = (svgXs[i] / 240f - 0.5f) * 552f;
                float ly = (0.5f - 74f / 185f) * 426f;
                var lt = UiKit.CreateText($"Logo_{letters[i]}", _logoRect, letters[i], 70f, lColors[i], TextAlignmentOptions.Center, FontStyles.Bold, TextStroke.Medium);
                UiKit.SetAnchor(lt.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(lx, ly), new Vector2(104f, 104f));
            }

            // Chunky standalone 3D golden VIBE lettering with thick warm-brown stroke (exact ludo.html!)
            float vibeY = (0.5f - 116f / 185f) * 426f;
            var vibeShadow = UiKit.CreateText("LogoVibeDepth", _logoRect, "VIBE", 122f, Palette.Hex("#632600"), TextAlignmentOptions.Center, FontStyles.Bold, TextStroke.Warm);
            vibeShadow.overflowMode = TextOverflowModes.Overflow;
            UiKit.SetAnchor(vibeShadow.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, vibeY - 9f), new Vector2(480f, 196f));

            var vibeTxt = UiKit.CreateText("LogoVibe", _logoRect, "VIBE", 122f, Palette.Hex("#FFE43B"), TextAlignmentOptions.Center, FontStyles.Bold, TextStroke.Warm);
            vibeTxt.overflowMode = TextOverflowModes.Overflow;
            UiKit.SetAnchor(vibeTxt.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, vibeY), new Vector2(480f, 196f));

            // 2x2 Glossy Dome Mode Cards Grid (exact 05.png spacing & proportions)
            var gridRt = UiKit.CreateRect("ModesGrid", parent);
            UiKit.SetAnchor(gridRt, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -158f), new Vector2(990f, 964f));

            var grid = gridRt.gameObject.AddComponent<UnityEngine.UI.GridLayoutGroup>();
            grid.constraint = UnityEngine.UI.GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = 2;
            grid.spacing = new Vector2(34f, 34f);
            grid.cellSize = new Vector2(476f, 464f);
            grid.childAlignment = TextAnchor.MiddleCenter;

            _modeAiBtn     = BuildModeCard(gridRt, "ModeVsAI",   "vs Computer",       "mode_ai",     "ai",     null);
            _modeLocalBtn  = BuildModeCard(gridRt, "ModeLocal",  "Local Multiplayer", "mode_local",  "local",  null);
            _modeSnakeBtn  = BuildModeCard(gridRt, "ModeSnake",  "Snake Ladder",      "mode_snake",  "snake",  null);
            _modeOnlineBtn = BuildModeCard(gridRt, "ModeOnline", "Online",            "mode_online", "online", "Coming Soon");

            // Exact 5-tab Bottom Nav Bar
            _bottomNav = UiKit.CreateBottomNavBar(parent, ScreenId.Lobby);
        }

        public void BindRuntime(LudoVibeApp app)
        {
            _app = app;
            UiKit.BindTopBar(
                _topBar,
                onBack: null,
                onProfileClick: () => _app.OpenModal(ModalId.Profile),
                onCoinClick: () => _app.GoScreen(ScreenId.Shop),
                onSettingsClick: () => _app.OpenModal(ModalId.Settings));

            UiKit.BindButton(_spinBtn,    () => _app.OpenModal(ModalId.DailySpin));
            UiKit.BindButton(_fbBtn,      () => _app.OpenModal(ModalId.FacebookGroup));
            UiKit.BindButton(_getCoinBtn, () => _app.OpenModal(ModalId.RewardRush));
            UiKit.BindButton(_noAdsBtn,   () => _app.OpenModal(ModalId.RenewNoAds));

            UiKit.BindButton(_modeAiBtn,     () => _app.OpenSetup(GameMode.VsComputer));
            UiKit.BindButton(_modeLocalBtn,  () => _app.OpenSetup(GameMode.LocalMultiplayer));
            UiKit.BindButton(_modeSnakeBtn,  () => _app.OpenSetup(GameMode.SnakeLadder));
            if (_modeOnlineBtn != null)
            {
                var pill = _modeOnlineBtn.transform.Find("ComingSoonPill");
                if (pill != null) pill.gameObject.SetActive(false);
            }
            UiKit.BindButton(_modeOnlineBtn, () => _app.OpenOnlineLobby());

            UiKit.BindBottomNavBar(_bottomNav, id => _app.GoScreen(id), mId => _app.OpenModal(mId));

            // Capture any Inspector reposition of HeroLogo as the new bobbing base!
            if (_logoRect != null) _logoBasePos = _logoRect.anchoredPosition;
        }

        private enum MetaBadgeKind { None, CircleWhite, CircleGold, PillRed }

        private UnityEngine.UI.Button BuildMetaButton(
            RectTransform parent,
            string name,
            Vector2 anchorCorner,
            Vector2 pos,
            Sprite icon,
            string label,
            string badgeText,
            MetaBadgeKind badgeKind,
            bool hasTimer,
            out TextMeshProUGUI timerOut,
            out GameObject badgeOut)
        {
            var root = UiKit.CreateRect(name, parent);
            UiKit.SetAnchor(root, anchorCorner, anchorCorner, new Vector2(0.5f, 0.5f), pos, new Vector2(180f, 194f));

            var btn = UiKit.CreateGlossyButton("TileBtn", root, string.Empty, "blue", 22f, null);
            UiKit.SetAnchor(btn.GetComponent<RectTransform>(), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(146f, 146f));

            var ic = UiKit.CreateImage("Icon", btn.transform, icon, Color.white);
            UiKit.SetAnchor(ic.rectTransform, new Vector2(0.5f, hasTimer ? 0.61f : 0.53f), new Vector2(0.5f, hasTimer ? 0.61f : 0.53f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(hasTimer ? 98f : 108f, hasTimer ? 98f : 108f));
            ic.preserveAspect = true;

            timerOut = null;
            if (hasTimer)
            {
                var tBg = UiKit.CreatePanel("TimerBg", btn.transform, "pill", false);
                UiKit.SetAnchor(tBg.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 12f), new Vector2(126f, 34f));
                timerOut = UiKit.CreateText("TimerTxt", tBg.transform, "02:55:40", 19f, Palette.Hex("#FFE96B"), TextAlignmentOptions.Center, FontStyles.Bold, TextStroke.None);
                UiKit.StretchFill(timerOut.rectTransform);
            }

            badgeOut = null;
            if (badgeKind == MetaBadgeKind.CircleWhite)
            {
                var dot = UiKit.CreateCircularBadge("BadgeDot", btn.transform, badgeText, 48f, false, 26f);
                UiKit.SetAnchor(dot.rectTransform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 0.5f), new Vector2(-10f, -6f), new Vector2(48f, 48f));
                badgeOut = dot.gameObject;
            }
            else if (badgeKind == MetaBadgeKind.CircleGold)
            {
                var dot = UiKit.CreateCircularBadge("Badge50", btn.transform, badgeText, 64f, true, 20f);
                UiKit.SetAnchor(dot.rectTransform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 0.5f), new Vector2(-6f, -4f), new Vector2(64f, 64f));
                badgeOut = dot.gameObject;
            }
            else if (badgeKind == MetaBadgeKind.PillRed)
            {
                var pill = UiKit.CreatePanel("BadgeFree", btn.transform, "tag_red", false);
                UiKit.SetAnchor(pill.rectTransform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 0.5f), new Vector2(-18f, -4f), new Vector2(96f, 40f));
                var bt = UiKit.CreateText("BadgeTxt", pill.transform, badgeText, 20f, Color.white, TextAlignmentOptions.Center, FontStyles.Bold, TextStroke.Small);
                UiKit.StretchFill(bt.rectTransform, 4, 4, 2, 4);
                badgeOut = pill.gameObject;
            }

            var lbl = UiKit.CreateText("MetaLabel", root, label, 22f, Palette.TextLight, TextAlignmentOptions.Center, FontStyles.Bold, TextStroke.Small);
            UiKit.SetAnchor(lbl.rectTransform, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 0), Vector2.zero, new Vector2(24f, 42f));
            return btn;
        }

        private UnityEngine.UI.Button BuildModeCard(RectTransform parent, string name, string title, string style, string artKey, string pillText)
        {
            var btn = UiKit.CreateGlossyButton(name, parent, string.Empty, style, 36f, null);
            var art = UiKit.CreateImage("Art", btn.transform, LudoArtFactory.GetModeArtSprite(artKey), Color.white);
            UiKit.SetAnchor(art.rectTransform, new Vector2(0.5f, 0.585f), new Vector2(0.5f, 0.585f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(372f, 330f));
            art.preserveAspect = true;

            var titleTxt = UiKit.CreateText("Title", btn.transform, title, 42f, Palette.TextLight, TextAlignmentOptions.Center, FontStyles.Bold, TextStroke.Medium);
            UiKit.SetAnchor(titleTxt.rectTransform, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 0), new Vector2(0f, 30f), new Vector2(-24f, 78f));

            if (!string.IsNullOrEmpty(pillText))
            {
                var pill = UiKit.CreatePanel("ComingSoonPill", btn.transform, "blue", false);
                UiKit.SetAnchor(pill.rectTransform, new Vector2(1, 1), new Vector2(1, 1), new Vector2(1, 1), new Vector2(-18f, -18f), new Vector2(212f, 52f));
                var pTxt = UiKit.CreateText("PillTxt", pill.transform, pillText, 23f, Palette.TextLight, TextAlignmentOptions.Center, FontStyles.Bold, TextStroke.Small);
                UiKit.StretchFill(pTxt.rectTransform, 6, 6, 2, 6);
            }

            return btn;
        }

        public void Refresh(GameStateManager state, string shortTimerText, bool spinClaimed)
        {
            if (state == null || state.Data == null) return;
            if (_topBar != null)
            {
                if (_topBar.CoinText != null) _topBar.CoinText.text = state.Data.Coins.ToString("N0");
                if (_topBar.NameText != null) _topBar.NameText.text = state.Data.PlayerName;
                if (_topBar.AvatarImage != null) _topBar.AvatarImage.sprite = LudoArtFactory.GetAvatarSprite(state.Data.AvatarIndex, false);
            }
            if (_spinTimerText != null) _spinTimerText.text = shortTimerText;
            if (_noAdsTimerText != null) _noAdsTimerText.text = shortTimerText;
            if (_spinNotifDot != null) _spinNotifDot.SetActive(!spinClaimed && state.LiveOpsEnabled);
            if (_spinBtn != null && _spinBtn.transform.parent != null)
                _spinBtn.transform.parent.gameObject.SetActive(state.LiveOpsEnabled);
            if (_getCoinBtn != null && _getCoinBtn.transform.parent != null)
                _getCoinBtn.transform.parent.gameObject.SetActive(state.LiveOpsEnabled);
            if (_bottomNav != null && _bottomNav.AdBanner != null) _bottomNav.AdBanner.SetActive(!state.IsNoAdsActive);
        }

        private void Update()
        {
            if (_logoRect != null)
            {
                float bob = Mathf.Sin(Time.unscaledTime * 1.8f) * 10f;
                _logoRect.anchoredPosition = _logoBasePos + new Vector2(0f, bob);
            }
        }
    }
}
