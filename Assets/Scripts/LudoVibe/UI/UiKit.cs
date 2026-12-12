using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace LudoVibe
{
    public enum TextStroke
    {
        None,
        Small,
        Medium,
        Warm
    }

    [Serializable]
    public sealed class TopBarRefs
    {
        public RectTransform Root;
        public UnityEngine.UI.Button BackButton;
        public UnityEngine.UI.Button ProfileButton;
        public UnityEngine.UI.Button CoinButton;
        public UnityEngine.UI.Button SettingsButton;
        public TextMeshProUGUI CoinText;
        public TextMeshProUGUI NameText;
        public UnityEngine.UI.Image AvatarImage;
    }

    [Serializable]
    public sealed class BottomNavRefs
    {
        public RectTransform Root;
        public UnityEngine.UI.Button TabSoonLeft;
        public UnityEngine.UI.Button TabInventory;
        public UnityEngine.UI.Button TabHome;
        public UnityEngine.UI.Button TabShop;
        public UnityEngine.UI.Button TabSoonRight;
        public GameObject AdBanner;
    }

    /// <summary>
    /// Reusable uGUI + TextMeshPro creation utilities matching ludo.html 1:1:
    /// rounded Fredoka-style SDF typography with smooth SDF strokes, folded red ribbons,
    /// circular close buttons, gold-bordered coin pills, and protruding-active bottom nav bar.
    /// </summary>
    public static class UiKit
    {
        private static TMP_FontAsset _displayFont;
        private static Material _strokeSmMat;
        private static Material _strokeMdMat;
        private static Material _warmStrokeMat;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetFontCache()
        {
            _displayFont = null;
            _strokeSmMat = null;
            _strokeMdMat = null;
            _warmStrokeMat = null;
        }

        private static void EnsureFontsLoaded()
        {
            if (_displayFont == null)
                _displayFont = Resources.Load<TMP_FontAsset>("Fonts/LudoDisplay SDF");
            if (_strokeSmMat == null)
                _strokeSmMat = Resources.Load<Material>("Fonts/LudoDisplay_StrokeSM");
            if (_strokeMdMat == null)
                _strokeMdMat = Resources.Load<Material>("Fonts/LudoDisplay_StrokeMD");
            if (_warmStrokeMat == null)
                _warmStrokeMat = Resources.Load<Material>("Fonts/LudoDisplay_WarmStroke");
        }

        public static RectTransform CreateRect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return go.GetComponent<RectTransform>();
        }

        public static RectTransform StretchFill(RectTransform rt, float left = 0f, float right = 0f, float top = 0f, float bottom = 0f)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.offsetMin = new Vector2(left, bottom);
            rt.offsetMax = new Vector2(-right, -top);
            return rt;
        }

        public static RectTransform SetAnchor(RectTransform rt, Vector2 min, Vector2 max, Vector2 pivot, Vector2 pos, Vector2 size)
        {
            rt.anchorMin = min;
            rt.anchorMax = max;
            rt.pivot = pivot;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            return rt;
        }

        public static UnityEngine.UI.Image CreateImage(
            string name,
            Transform parent,
            Sprite sprite,
            Color color,
            bool raycast = false,
            UnityEngine.UI.Image.Type imgType = UnityEngine.UI.Image.Type.Simple)
        {
            var rt = CreateRect(name, parent);
            var img = rt.gameObject.AddComponent<UnityEngine.UI.Image>();
            img.sprite = sprite;
            img.color = color;
            img.type = imgType;
            img.raycastTarget = raycast;
            return img;
        }

        public static UnityEngine.UI.Image CreatePanel(string name, Transform parent, string style, bool raycast = false)
        {
            var spr = LudoArtFactory.GetButtonSprite(style);
            return CreateImage(name, parent, spr, Color.white, raycast, UnityEngine.UI.Image.Type.Sliced);
        }

        public static TextMeshProUGUI CreateText(
            string name,
            Transform parent,
            string text,
            float fontSize,
            Color color,
            TextAlignmentOptions align = TextAlignmentOptions.Center,
            FontStyles style = FontStyles.Bold,
            bool addOutline = true)
        {
            return CreateText(name, parent, text, fontSize, color, align, style, addOutline ? TextStroke.Small : TextStroke.None);
        }

        public static TextMeshProUGUI CreateText(
            string name,
            Transform parent,
            string text,
            float fontSize,
            Color color,
            TextAlignmentOptions align,
            FontStyles style,
            TextStroke stroke)
        {
            EnsureFontsLoaded();
            var rt = CreateRect(name, parent);
            var tmp = rt.gameObject.AddComponent<TextMeshProUGUI>();
            if (_displayFont != null)
            {
                tmp.font = _displayFont;
                tmp.fontSharedMaterial = stroke switch
                {
                    TextStroke.Small  => _strokeSmMat ?? _displayFont.material,
                    TextStroke.Medium => _strokeMdMat ?? _displayFont.material,
                    TextStroke.Warm   => _warmStrokeMat ?? _displayFont.material,
                    _                 => _displayFont.material
                };
            }
            tmp.text = text;
            tmp.fontSize = fontSize;
            tmp.color = color;
            tmp.alignment = align;
            tmp.fontStyle = style;
            tmp.raycastTarget = false;
            tmp.textWrappingMode = TextWrappingModes.Normal;
            tmp.overflowMode = TextOverflowModes.Truncate;
            return tmp;
        }

        public static void SafeDestroy(UnityEngine.Object obj)
        {
            if (obj == null) return;
            if (Application.isPlaying) UnityEngine.Object.Destroy(obj);
            else UnityEngine.Object.DestroyImmediate(obj);
        }

        public static void BindButton(UnityEngine.UI.Button btn, Action onClick)
        {
            if (btn == null) return;
            btn.onClick.RemoveAllListeners();
            if (onClick == null) return;
            btn.onClick.AddListener(() =>
            {
                SfxManager.Instance?.Play(SfxId.Click);
                onClick.Invoke();
            });
        }

        public static UnityEngine.UI.Button CreateGlossyButton(
            string name,
            Transform parent,
            string label,
            string style,
            float fontSize,
            Action onClick,
            Color? textColor = null)
        {
            var img = CreatePanel(name, parent, style, true);
            var btn = img.gameObject.AddComponent<UnityEngine.UI.Button>();
            btn.targetGraphic = img;
            var colors = btn.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1.06f, 1.06f, 1.06f, 1f);
            colors.pressedColor = new Color(0.90f, 0.90f, 0.90f, 1f);
            colors.disabledColor = new Color(0.68f, 0.68f, 0.68f, 0.78f);
            colors.fadeDuration = 0.08f;
            btn.colors = colors;
            img.gameObject.AddComponent<UiButtonJuice>();

            if (!string.IsNullOrEmpty(label))
            {
                bool isWarmGold = style == "gold";
                bool isGoldWhite = style == "gold_white";
                Color tc = textColor ?? (isWarmGold ? Palette.WarmBrownText : Palette.TextLight);
                TextStroke st = isGoldWhite ? TextStroke.Warm : (isWarmGold ? TextStroke.None : TextStroke.Small);
                var tmp = CreateText("Label", img.transform, label, fontSize, tc, TextAlignmentOptions.Center, FontStyles.Bold, st);
                StretchFill(tmp.rectTransform, 12f, 12f, 4f, 10f);
            }

            if (onClick != null)
                BindButton(btn, onClick);
            return btn;
        }

        public static UnityEngine.UI.Button CreateCloseButton(Transform parent, Action onClick, Vector2 offsetFromTopRight)
        {
            var img = CreateImage("CloseX", parent, LudoArtFactory.GetCloseCircleSprite(), Color.white, true);
            SetAnchor(img.rectTransform, new Vector2(1, 1), new Vector2(1, 1), new Vector2(0.5f, 0.5f), offsetFromTopRight, new Vector2(82f, 82f));
            var btn = img.gameObject.AddComponent<UnityEngine.UI.Button>();
            btn.targetGraphic = img;
            img.gameObject.AddComponent<UiButtonJuice>();
            btn.onClick.AddListener(() =>
            {
                SfxManager.Instance?.Play(SfxId.Click);
                onClick?.Invoke();
            });
            return btn;
        }

        public static UnityEngine.UI.Image CreateCircularBadge(
            string name,
            Transform parent,
            string text,
            float size,
            bool goldRim,
            float fontSize)
        {
            var img = CreateImage(name, parent, LudoArtFactory.GetBadgeCircleSprite(goldRim), Color.white);
            img.rectTransform.sizeDelta = new Vector2(size, size);
            var txt = CreateText("Txt", img.transform, text, fontSize, Color.white, TextAlignmentOptions.Center, FontStyles.Bold, TextStroke.Small);
            txt.lineSpacing = -12f;
            StretchFill(txt.rectTransform, 4f, 4f, 4f, 6f);
            return img;
        }

        public static UnityEngine.UI.RawImage CreatePatternBackground(Transform parent)
        {
            var rt = CreateRect("TilePattern", parent);
            StretchFill(rt, -460f, -460f, -460f, -460f);
            rt.localRotation = Quaternion.Euler(0f, 0f, -28f);
            var raw = rt.gameObject.AddComponent<UnityEngine.UI.RawImage>();
            raw.texture = LudoArtFactory.GetTilePatternTexture();
            raw.uvRect = new Rect(0f, 0f, 9.5f, 13.5f);
            raw.color = Color.white;
            raw.raycastTarget = false;
            return raw;
        }

        public static (UnityEngine.UI.ScrollRect scroll, RectTransform content) CreateVerticalScroll(string name, Transform parent)
        {
            var rt = CreateRect(name, parent);
            var scroll = rt.gameObject.AddComponent<UnityEngine.UI.ScrollRect>();
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = UnityEngine.UI.ScrollRect.MovementType.Elastic;
            scroll.scrollSensitivity = 36f;

            var viewport = CreateRect("Viewport", rt);
            StretchFill(viewport);
            var vpImg = viewport.gameObject.AddComponent<UnityEngine.UI.Image>();
            vpImg.color = new Color(0f, 0f, 0f, 0.01f);
            vpImg.raycastTarget = true;
            viewport.gameObject.AddComponent<UnityEngine.UI.RectMask2D>();

            var content = CreateRect("Content", viewport);
            content.anchorMin = new Vector2(0f, 1f);
            content.anchorMax = new Vector2(1f, 1f);
            content.pivot = new Vector2(0.5f, 1f);
            content.anchoredPosition = Vector2.zero;
            content.sizeDelta = Vector2.zero;

            var csf = content.gameObject.AddComponent<UnityEngine.UI.ContentSizeFitter>();
            csf.verticalFit = UnityEngine.UI.ContentSizeFitter.FitMode.PreferredSize;

            scroll.viewport = viewport;
            scroll.content = content;
            return (scroll, content);
        }

        public static RectTransform CreateRedRibbon(string name, Transform parent, string title, float width = 840f, float height = 132f, float fontSize = 44f)
        {
            var img = CreateImage(name, parent, LudoArtFactory.GetFoldedRibbonSprite(), Color.white);
            img.rectTransform.sizeDelta = new Vector2(width, height);
            var tmp = CreateText("Title", img.transform, title, fontSize, Palette.TextLight, TextAlignmentOptions.Center, FontStyles.Bold, TextStroke.Medium);
            StretchFill(tmp.rectTransform, 88f, 88f, 12f, 22f);
            return img.rectTransform;
        }

        public static TopBarRefs CreateTopBar(
            Transform parent,
            bool showBack,
            bool showSettings)
        {
            var refs = new TopBarRefs();
            var bar = CreateRect("TopBar", parent);
            SetAnchor(bar, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0, -18f), new Vector2(-48f, 96f));
            refs.Root = bar;

            if (showBack)
            {
                var backBtn = CreateGlossyButton("BackButton", bar, string.Empty, "dark", 32f, null);
                SetAnchor(backBtn.GetComponent<RectTransform>(), new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0.5f), Vector2.zero, new Vector2(88f, 88f));
                var arrow = CreateImage("Arrow", backBtn.transform, LudoArtFactory.GetBackArrowSprite(), Color.white);
                SetAnchor(arrow.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(46f, 46f));
                refs.BackButton = backBtn;
            }
            else
            {
                var pill = CreatePanel("ProfilePill", bar, "pill", true);
                SetAnchor(pill.rectTransform, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0.5f), Vector2.zero, new Vector2(448f, 84f));
                var pillBtn = pill.gameObject.AddComponent<UnityEngine.UI.Button>();
                pillBtn.targetGraphic = pill;
                pill.gameObject.AddComponent<UiButtonJuice>();
                refs.ProfileButton = pillBtn;

                var avFrame = CreatePanel("AvatarBox", pill.transform, "blue", false);
                SetAnchor(avFrame.rectTransform, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(8f, 0f), new Vector2(72f, 72f));
                refs.AvatarImage = CreateImage("AvatarImg", avFrame.transform, LudoArtFactory.GetAvatarSprite(0, false), Color.white);
                StretchFill(refs.AvatarImage.rectTransform, 6f, 6f, 6f, 8f);

                refs.NameText = CreateText("PlayerName", pill.transform, "SUPER PLAYER", 26f, Palette.TextLight, TextAlignmentOptions.Left, FontStyles.Bold, TextStroke.Small);
                SetAnchor(refs.NameText.rectTransform, new Vector2(0, 0.5f), new Vector2(1, 0.5f), new Vector2(0, 0.5f), new Vector2(92f, 0f), new Vector2(-148f, 58f));

                var editIc = CreateImage("EditPencil", pill.transform, LudoArtFactory.GetEditPencilSprite(), Color.white);
                SetAnchor(editIc.rectTransform, new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-18f, 0f), new Vector2(34f, 34f));
            }

            // Coin Pill: centered on gameplay bars (showBack && showSettings), right-aligned otherwise
            bool centerCoins = showBack && showSettings;
            var coinPill = CreatePanel("CoinPill", bar, "coin_pill", true);
            if (centerCoins)
                SetAnchor(coinPill.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(304f, 80f));
            else
                SetAnchor(coinPill.rectTransform, new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(showSettings ? -108f : 0f, 0f), new Vector2(304f, 80f));

            var coinBtn = coinPill.gameObject.AddComponent<UnityEngine.UI.Button>();
            coinBtn.targetGraphic = coinPill;
            coinPill.gameObject.AddComponent<UiButtonJuice>();
            refs.CoinButton = coinBtn;

            var coinIc = CreateImage("CoinIcon", coinPill.transform, LudoArtFactory.GetCoinSprite(), Color.white);
            SetAnchor(coinIc.rectTransform, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(12f, 0f), new Vector2(58f, 58f));

            refs.CoinText = CreateText("CoinValue", coinPill.transform, "5,000", 33f, Palette.TextLight, TextAlignmentOptions.Center, FontStyles.Bold, TextStroke.Small);
            SetAnchor(refs.CoinText.rectTransform, new Vector2(0, 0.5f), new Vector2(1, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-2f, 0f), new Vector2(-148f, 58f));

            var plusBox = CreatePanel("PlusBox", coinPill.transform, "gold_white", false);
            SetAnchor(plusBox.rectTransform, new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-9f, 0f), new Vector2(62f, 62f));
            var plusTxt = CreateText("Plus", plusBox.transform, "+", 40f, Palette.TextLight, TextAlignmentOptions.Center, FontStyles.Bold, TextStroke.Warm);
            StretchFill(plusTxt.rectTransform, 0, 0, 0, 6);

            if (showSettings)
            {
                if (showBack)
                {
                    // Clean floating white gear button on gameplay screens (exact ludo.html)
                    var gearImg = CreateImage("SettingsButton", bar, LudoArtFactory.GetGearSprite(), Color.white, true);
                    SetAnchor(gearImg.rectTransform, new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-8f, 0f), new Vector2(66f, 66f));
                    var gb = gearImg.gameObject.AddComponent<UnityEngine.UI.Button>();
                    gb.targetGraphic = gearImg;
                    gearImg.gameObject.AddComponent<UiButtonJuice>();
                    refs.SettingsButton = gb;
                }
                else
                {
                    var gearBtn = CreateGlossyButton("SettingsButton", bar, string.Empty, "blue", 28f, null);
                    SetAnchor(gearBtn.GetComponent<RectTransform>(), new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(1, 0.5f), Vector2.zero, new Vector2(90f, 90f));
                    var gearIc = CreateImage("GearIcon", gearBtn.transform, LudoArtFactory.GetGearSprite(), Color.white);
                    SetAnchor(gearIc.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 3f), new Vector2(52f, 52f));
                    refs.SettingsButton = gearBtn;
                }
            }

            return refs;
        }

        public static void BindTopBar(TopBarRefs refs, Action onBack, Action onProfileClick, Action onCoinClick, Action onSettingsClick)
        {
            if (refs == null) return;
            BindButton(refs.BackButton, onBack);
            BindButton(refs.ProfileButton, onProfileClick);
            BindButton(refs.CoinButton, onCoinClick);
            BindButton(refs.SettingsButton, onSettingsClick);
        }

        public static BottomNavRefs CreateBottomNavBar(Transform parent, ScreenId activeScreen)
        {
            var refs = new BottomNavRefs();
            var wrap = CreateRect("BottomNavWrap", parent);
            SetAnchor(wrap, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 0), Vector2.zero, new Vector2(0f, 248f));
            refs.Root = wrap;

            // Ad Banner Strip at very bottom
            var adBg = CreateImage("AdBanner", wrap, null, Palette.Hex("#061A46"));
            SetAnchor(adBg.rectTransform, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 0), Vector2.zero, new Vector2(0f, 74f));
            var adBorder = CreateImage("AdTopLine", adBg.transform, null, Palette.Hex("#48C2FF", 0.25f));
            SetAnchor(adBorder.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), Vector2.zero, new Vector2(0f, 2f));
            var adTxt = CreateText("AdText", adBg.transform, "BANNER AD SPACE", 22f, Palette.Hex("#B4D4FF", 0.58f), TextAlignmentOptions.Center, FontStyles.Bold, TextStroke.None);
            StretchFill(adTxt.rectTransform);
            refs.AdBanner = adBg.gameObject;

            // Unified Continuous Royal-Blue Bottom Nav Bar with 5 flush tabs (active tab protrudes taller in orange-gold!)
            var navBg = CreateImage("NavBarBg", wrap, null, Palette.Hex("#0F5CD1"));
            SetAnchor(navBg.rectTransform, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 0), new Vector2(0f, 74f), new Vector2(0f, 174f));

            var topLine = CreateImage("NavTopLine", wrap, null, Palette.Hex("#5CC9FF"));
            SetAnchor(topLine.rectTransform, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 0), new Vector2(0f, 244f), new Vector2(0f, 5f));

            var tabsHost = CreateRect("NavTabs", wrap);
            SetAnchor(tabsHost, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 0), new Vector2(0f, 74f), new Vector2(0f, 174f));

            RectTransform activeTabRt = null;

            UnityEngine.UI.Button AddTab(int index, string id, string label, bool isActive, Sprite iconSpr, string topBadgeKind)
            {
                float xMin = index * 0.2f;
                float xMax = (index + 1) * 0.2f;

                var tabImg = CreatePanel($"Tab_{id}", tabsHost, isActive ? "nav_active" : "nav_idle", true);
                var rt = tabImg.rectTransform;
                rt.anchorMin = new Vector2(xMin, 0f);
                rt.anchorMax = new Vector2(xMax, 0f);
                rt.pivot = new Vector2(0.5f, 0f);
                rt.anchoredPosition = Vector2.zero;
                // Active tab pops taller (+32px above the blue bar) exactly matching ludo.html .nav-tab.active!
                rt.sizeDelta = new Vector2(isActive ? 4f : 0f, isActive ? 204f : 170f);

                var btn = tabImg.gameObject.AddComponent<UnityEngine.UI.Button>();
                btn.targetGraphic = tabImg;
                tabImg.gameObject.AddComponent<UiButtonJuice>();

                float iconSz = isActive ? 116f : 92f;
                var ic = CreateImage("Icon", rt, iconSpr, Color.white);
                SetAnchor(ic.rectTransform, new Vector2(0.5f, isActive ? 0.61f : 0.62f), new Vector2(0.5f, isActive ? 0.61f : 0.62f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(iconSz, iconSz));
                ic.preserveAspect = true;

                var txt = CreateText("Label", rt, label, isActive ? 24f : 19f, isActive ? Color.white : Palette.Hex("#DDF0FF"), TextAlignmentOptions.Center, FontStyles.Bold, TextStroke.Small);
                SetAnchor(txt.rectTransform, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 0), new Vector2(0f, 10f), new Vector2(-8f, 38f));

                if (topBadgeKind == "NEW")
                {
                    var badge = CreatePanel("BadgeNew", rt, "tag_red", false);
                    SetAnchor(badge.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), new Vector2(0f, 12f), new Vector2(114f, 44f));
                    var bt = CreateText("Txt", badge.transform, "NEW!", 21f, Color.white, TextAlignmentOptions.Center, FontStyles.Bold, TextStroke.Small);
                    StretchFill(bt.rectTransform, 4, 4, 2, 4);
                }
                else if (topBadgeKind == "FREE")
                {
                    // Green Free pill with yellow coin dot + red '!' dot top-right (exact ludo.html)
                    var pill = CreatePanel("BadgeFree", rt, "tag_free", false);
                    SetAnchor(pill.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), new Vector2(-6f, 12f), new Vector2(118f, 44f));
                    var dot = CreateImage("CoinDot", pill.transform, LudoArtFactory.GetCircleSprite(), Palette.GoldBright);
                    SetAnchor(dot.rectTransform, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(12f, 0f), new Vector2(22f, 22f));
                    var bt = CreateText("Txt", pill.transform, "Free", 21f, Color.white, TextAlignmentOptions.Left, FontStyles.Bold, TextStroke.Small);
                    SetAnchor(bt.rectTransform, new Vector2(0, 0), new Vector2(1, 1), new Vector2(0.5f, 0.5f), new Vector2(20f, 0f), new Vector2(-38f, -4f));

                    var notif = CreateCircularBadge("ShopNotif", rt, "!", 42f, false, 23f);
                    SetAnchor(notif.rectTransform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 0.5f), new Vector2(-24f, -24f), new Vector2(42f, 42f));
                }

                if (isActive) activeTabRt = rt;
                return btn;
            }

            refs.TabSoonLeft  = AddTab(0, "SoonLeft",  "COMING SOON", false,                              LudoArtFactory.GetNavLockSprite(), null);
            refs.TabInventory = AddTab(1, "Inventory", "INVENTORY",   activeScreen == ScreenId.Inventory, LudoArtFactory.GetNavDiceSprite(), "NEW");
            refs.TabHome      = AddTab(2, "Home",      "HOME",        activeScreen == ScreenId.Lobby,     LudoArtFactory.GetNavHomeSprite(), null);
            refs.TabShop      = AddTab(3, "Shop",      "SHOP",        activeScreen == ScreenId.Shop,      LudoArtFactory.GetNavShopSprite(), "FREE");
            refs.TabSoonRight = AddTab(4, "SoonRight", "COMING SOON", false,                              LudoArtFactory.GetNavLockSprite(), null);

            // Bring protruding active orange tab to front so its bright gold border overlaps neighbors cleanly
            if (activeTabRt != null) activeTabRt.SetAsLastSibling();

            return refs;
        }

        public static void BindBottomNavBar(BottomNavRefs refs, Action<ScreenId> onScreen, Action<ModalId> onModal)
        {
            if (refs == null) return;
            BindButton(refs.TabSoonLeft,  () => onModal?.Invoke(ModalId.DailyRewards));
            BindButton(refs.TabInventory, () => onScreen?.Invoke(ScreenId.Inventory));
            BindButton(refs.TabHome,      () => onScreen?.Invoke(ScreenId.Lobby));
            BindButton(refs.TabShop,      () => onScreen?.Invoke(ScreenId.Shop));
            BindButton(refs.TabSoonRight, () => onModal?.Invoke(ModalId.DiwaliSpecial));
        }
    }
}
