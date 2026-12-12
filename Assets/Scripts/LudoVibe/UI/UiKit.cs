using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace LudoVibe
{
    /// <summary>
    /// Reusable uGUI + TextMeshPro creation utilities following Ludo Vibe's Art Bible palette and contrast rules.
    /// Always uses fully qualified UnityEngine.UI types and disables raycastTarget on decorative elements.
    /// </summary>
    public static class UiKit
    {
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

        public static UnityEngine.UI.Image CreateImage(string name, Transform parent, Sprite sprite, Color color, bool raycast = false, UnityEngine.UI.Image.Type imgType = UnityEngine.UI.Image.Type.Simple)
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
            var rt = CreateRect(name, parent);
            var tmp = rt.gameObject.AddComponent<TextMeshProUGUI>();
            tmp.text = text;
            tmp.fontSize = fontSize;
            tmp.color = color;
            tmp.alignment = align;
            tmp.fontStyle = style;
            tmp.raycastTarget = false;
            tmp.textWrappingMode = TextWrappingModes.Normal;
            tmp.overflowMode = TextOverflowModes.Truncate;

            if (addOutline)
            {
                var outline = rt.gameObject.AddComponent<UnityEngine.UI.Outline>();
                outline.effectColor = new Color(Palette.TextOutline.r, Palette.TextOutline.g, Palette.TextOutline.b, 0.78f);
                outline.effectDistance = new Vector2(1.8f, -1.8f);
            }
            return tmp;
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
            colors.disabledColor = new Color(0.65f, 0.65f, 0.65f, 0.75f);
            colors.fadeDuration = 0.08f;
            btn.colors = colors;
            img.gameObject.AddComponent<UiButtonJuice>();

            if (!string.IsNullOrEmpty(label))
            {
                Color tc = textColor ?? (style == "gold" ? Palette.WarmBrownText : Palette.TextLight);
                var tmp = CreateText("Label", img.transform, label, fontSize, tc, TextAlignmentOptions.Center, FontStyles.Bold, style != "gold");
                StretchFill(tmp.rectTransform, 10f, 10f, 4f, 8f);
            }

            btn.onClick.AddListener(() =>
            {
                SfxManager.Instance?.Play(SfxId.Click);
                onClick?.Invoke();
            });
            return btn;
        }

        public static UnityEngine.UI.RawImage CreatePatternBackground(Transform parent)
        {
            var rt = CreateRect("TilePattern", parent);
            StretchFill(rt, -220f, -220f, -220f, -220f);
            rt.localRotation = Quaternion.Euler(0f, 0f, -28f);
            var raw = rt.gameObject.AddComponent<UnityEngine.UI.RawImage>();
            raw.texture = LudoArtFactory.GetTilePatternTexture();
            raw.uvRect = new Rect(0f, 0f, 7f, 11f);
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

        public static RectTransform CreateRedRibbon(string name, Transform parent, string title, float width = 760f, float height = 96f, float fontSize = 42f)
        {
            var img = CreatePanel(name, parent, "ribbon", false);
            img.rectTransform.sizeDelta = new Vector2(width, height);
            var tmp = CreateText("Title", img.transform, title, fontSize, Palette.TextLight);
            StretchFill(tmp.rectTransform, 18f, 18f, 6f, 12f);
            return img.rectTransform;
        }

        public static RectTransform CreateTopBar(
            Transform parent,
            bool showBack,
            Action onBack,
            Action onProfileClick,
            Action onCoinClick,
            Action onSettingsClick,
            out TextMeshProUGUI coinText,
            out TextMeshProUGUI nameText,
            out UnityEngine.UI.Image avatarImage)
        {
            var bar = CreateRect("TopBar", parent);
            SetAnchor(bar, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0, -14f), new Vector2(-36f, 96f));

            nameText = null;
            avatarImage = null;

            if (showBack)
            {
                var backBtn = CreateGlossyButton("BackButton", bar, string.Empty, "dark", 32f, onBack);
                SetAnchor(backBtn.GetComponent<RectTransform>(), new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0.5f), Vector2.zero, new Vector2(88f, 88f));
                var arrow = CreateImage("Arrow", backBtn.transform, LudoArtFactory.GetBackArrowSprite(), Color.white);
                SetAnchor(arrow.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(46f, 46f));
            }
            else
            {
                var pill = CreatePanel("ProfilePill", bar, "pill", true);
                SetAnchor(pill.rectTransform, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0.5f), Vector2.zero, new Vector2(420f, 84f));
                var pillBtn = pill.gameObject.AddComponent<UnityEngine.UI.Button>();
                pillBtn.targetGraphic = pill;
                pill.gameObject.AddComponent<UiButtonJuice>();
                pillBtn.onClick.AddListener(() =>
                {
                    SfxManager.Instance?.Play(SfxId.Click);
                    onProfileClick?.Invoke();
                });

                var avFrame = CreatePanel("AvatarBox", pill.transform, "blue", false);
                SetAnchor(avFrame.rectTransform, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(8f, 0f), new Vector2(70f, 70f));
                avatarImage = CreateImage("AvatarImg", avFrame.transform, LudoArtFactory.GetAvatarSprite(0, false), Color.white);
                StretchFill(avatarImage.rectTransform, 6f, 6f, 6f, 6f);

                nameText = CreateText("PlayerName", pill.transform, "SUPER PLAYER", 26f, Palette.TextLight, TextAlignmentOptions.Left);
                SetAnchor(nameText.rectTransform, new Vector2(0, 0.5f), new Vector2(1, 0.5f), new Vector2(0, 0.5f), new Vector2(92f, 0f), new Vector2(-110f, 60f));
            }

            // Right coin pill
            float coinOffsetX = onSettingsClick != null ? -104f : 0f;
            var coinPill = CreatePanel("CoinPill", bar, "pill", true);
            SetAnchor(coinPill.rectTransform, new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(coinOffsetX, 0f), new Vector2(280f, 78f));
            var coinBtn = coinPill.gameObject.AddComponent<UnityEngine.UI.Button>();
            coinBtn.targetGraphic = coinPill;
            coinPill.gameObject.AddComponent<UiButtonJuice>();
            coinBtn.onClick.AddListener(() =>
            {
                SfxManager.Instance?.Play(SfxId.Click);
                onCoinClick?.Invoke();
            });

            var coinIc = CreateImage("CoinIcon", coinPill.transform, LudoArtFactory.GetCoinSprite(), Color.white);
            SetAnchor(coinIc.rectTransform, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(10f, 0f), new Vector2(56f, 56f));

            coinText = CreateText("CoinValue", coinPill.transform, "5,000", 30f, Palette.TextLight, TextAlignmentOptions.Center);
            SetAnchor(coinText.rectTransform, new Vector2(0, 0.5f), new Vector2(1, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-6f, 0f), new Vector2(-132f, 58f));

            var plusBox = CreatePanel("PlusBox", coinPill.transform, "gold", false);
            SetAnchor(plusBox.rectTransform, new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-8f, 0f), new Vector2(58f, 58f));
            var plusTxt = CreateText("Plus", plusBox.transform, "+", 38f, Palette.WarmBrownText, TextAlignmentOptions.Center, FontStyles.Bold, false);
            StretchFill(plusTxt.rectTransform, 0, 0, 0, 4);

            if (onSettingsClick != null)
            {
                var gearBtn = CreateGlossyButton("SettingsButton", bar, string.Empty, "blue", 28f, onSettingsClick);
                SetAnchor(gearBtn.GetComponent<RectTransform>(), new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(1, 0.5f), Vector2.zero, new Vector2(88f, 88f));
                var gearIc = CreateImage("GearIcon", gearBtn.transform, LudoArtFactory.GetGearSprite(), Color.white);
                SetAnchor(gearIc.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 2f), new Vector2(48f, 48f));
            }

            return bar;
        }

        public static RectTransform CreateBottomNavBar(Transform parent, ScreenId activeScreen, Action<ScreenId> onScreen, Action<ModalId> onModal, out GameObject adBanner)
        {
            var wrap = CreateRect("BottomNavWrap", parent);
            SetAnchor(wrap, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 0), Vector2.zero, new Vector2(0f, 232f));

            var adBg = CreateImage("AdBanner", wrap, null, Palette.NavyPanel);
            SetAnchor(adBg.rectTransform, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 0), Vector2.zero, new Vector2(0f, 68f));
            var adTxt = CreateText("AdText", adBg.transform, "BANNER AD SPACE  •  REMOVE IN SHOP", 22f, Palette.TextSoftBlue, TextAlignmentOptions.Center, FontStyles.Bold, false);
            StretchFill(adTxt.rectTransform);
            adBanner = adBg.gameObject;

            var topLine = CreateImage("NavBorder", wrap, null, Palette.NeonBlue);
            SetAnchor(topLine.rectTransform, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 1), new Vector2(0f, 236f), new Vector2(0f, 5f));

            var navBar = CreateImage("NavBar", wrap, null, Palette.PrimaryBlue);
            SetAnchor(navBar.rectTransform, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 0), new Vector2(0f, 68f), new Vector2(0f, 164f));

            var hlg = navBar.gameObject.AddComponent<UnityEngine.UI.HorizontalLayoutGroup>();
            hlg.spacing = 6f;
            hlg.padding = new RectOffset(8, 8, 8, 6);
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = true;
            hlg.childForceExpandHeight = true;

            void AddTab(string id, string label, bool isActive, string badge, Color badgeCol, Action click)
            {
                string style = isActive ? "orange" : "blue";
                var btn = CreateGlossyButton($"Tab_{id}", navBar.transform, string.Empty, style, 22f, click);
                var txt = CreateText("Label", btn.transform, label, isActive ? 25f : 21f, Palette.TextLight);
                SetAnchor(txt.rectTransform, new Vector2(0, 0), new Vector2(1, 0.45f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);

                // Distinct visual icon per nav tab
                Sprite iconSpr = id switch
                {
                    "Inventory" => LudoArtFactory.GetDiceSprite("white", 5),
                    "Home"      => LudoArtFactory.GetTokenSprite("crown", PlayerColor.Yellow),
                    "Shop"      => LudoArtFactory.GetCoinStackSprite(),
                    "Daily"     => LudoArtFactory.GetCoinSprite(),
                    _           => LudoArtFactory.GetTokenSprite("diya", PlayerColor.Red)
                };
                var ic = CreateImage("Icon", btn.transform, iconSpr, Color.white);
                SetAnchor(ic.rectTransform, new Vector2(0.5f, 0.68f), new Vector2(0.5f, 0.68f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(isActive ? 74f : 62f, isActive ? 74f : 62f));

                if (!string.IsNullOrEmpty(badge))
                {
                    var bImg = CreatePanel("Badge", btn.transform, badgeCol == Palette.HighlightGreen ? "green" : "red", false);
                    SetAnchor(bImg.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), new Vector2(0f, 8f), new Vector2(118f, 40f));
                    var bTxt = CreateText("BadgeTxt", bImg.transform, badge, 19f, Palette.TextLight);
                    StretchFill(bTxt.rectTransform, 4, 4, 2, 4);
                }
            }

            AddTab("Daily",     "DAILY",     false,                               null,   Palette.HighlightRed,   () => onModal(ModalId.DailyRewards));
            AddTab("Inventory", "INVENTORY", activeScreen == ScreenId.Inventory,  "NEW!", Palette.HighlightRed,   () => onScreen(ScreenId.Inventory));
            AddTab("Home",      "HOME",      activeScreen == ScreenId.Lobby,      null,   Palette.HighlightRed,   () => onScreen(ScreenId.Lobby));
            AddTab("Shop",      "SHOP",      activeScreen == ScreenId.Shop,       "FREE", Palette.HighlightGreen, () => onScreen(ScreenId.Shop));
            AddTab("Events",    "DIWALI",    false,                               "HOT",  Palette.HighlightRed,   () => onModal(ModalId.DiwaliSpecial));

            return wrap;
        }
    }
}
