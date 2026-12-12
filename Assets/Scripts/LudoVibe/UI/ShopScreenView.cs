using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace LudoVibe
{
    /// <summary>
    /// Shop Screen matching ludo.html 1:1: scalloped red/white awning, Starter Pack with circular SAVE 14% badge
    /// and strikethrough pricing, rounded sunburst Remove Ads cards, Free Coins with '!' badges and flush green CTA,
    /// Coin Packs with circular BEST VALUE badge, and Diwali / 50K Chest special offer banners.
    /// Serializes child UI references so the screen can be baked into Main.unity and edited in Edit Mode.
    /// </summary>
    public sealed class ShopScreenView : MonoBehaviour
    {
        private LudoVibeApp _app;

        [SerializeField] private TopBarRefs _topBar;
        [SerializeField] private BottomNavRefs _bottomNav;
        [SerializeField] private TextMeshProUGUI _watchNoAdsBtnText;
        [SerializeField] private UnityEngine.UI.Button _buyStarterBtn;
        [SerializeField] private UnityEngine.UI.Button _sun16hBtn;
        [SerializeField] private UnityEngine.UI.Button _sun5dBtn;
        [SerializeField] private UnityEngine.UI.Button _sun15dBtn;
        [SerializeField] private UnityEngine.UI.Button _free200Btn;
        [SerializeField] private UnityEngine.UI.Button _free500Btn;
        [SerializeField] private UnityEngine.UI.Button _free600Btn;
        [SerializeField] private UnityEngine.UI.Button _pack6kBtn;
        [SerializeField] private UnityEngine.UI.Button _pack15kBtn;
        [SerializeField] private UnityEngine.UI.Button _pack50kBtn;
        [SerializeField] private UnityEngine.UI.Button _offerDiwaliBtn;
        [SerializeField] private UnityEngine.UI.Button _offerChestBtn;

        public void Build(RectTransform parent)
        {
            var (c, m, e) = Palette.LobbyGradient;
            var bg = UiKit.CreateImage("ShopBg", parent, LudoArtFactory.GetRadialBgSprite("bg_lobby", c, m, e), Color.white);
            UiKit.StretchFill(bg.rectTransform);
            UiKit.CreatePatternBackground(parent);

            // Scalloped red/white awning at top
            var awning = UiKit.CreateImage("ShopAwning", parent, LudoArtFactory.GetAwningSprite(), Color.white);
            UiKit.SetAnchor(awning.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), Vector2.zero, new Vector2(0f, 76f));

            // Top bar just below awning
            _topBar = UiKit.CreateTopBar(parent, showBack: true, showSettings: false);
            _topBar.Root.anchoredPosition = new Vector2(0f, -82f);

            // Scroll Area
            var (scroll, content) = UiKit.CreateVerticalScroll("ShopScroll", parent);
            UiKit.StretchFill(scroll.GetComponent<RectTransform>(), 24f, 24f, 188f, 250f);

            var vlg = content.gameObject.AddComponent<UnityEngine.UI.VerticalLayoutGroup>();
            vlg.spacing = 30f;
            vlg.padding = new RectOffset(14, 24, 16, 44);
            vlg.childControlWidth = true;
            vlg.childControlHeight = false;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            BuildStarterPack(content);
            AddSectionHeader(content, "REMOVE ADS", "Remove Annoying Forced Ads");
            BuildRemoveAdsRow(content);
            AddSectionHeader(content, "FREE COINS", "Watch Quick Rewards for Bonus Coins");
            BuildFreeCoinsRow(content);
            AddSectionHeader(content, "COIN PACKS", null);
            BuildCoinPacksRow(content);
            AddSectionHeader(content, "SPECIAL OFFERS", null);
            BuildSpecialOffersRow(content);

            _bottomNav = UiKit.CreateBottomNavBar(parent, ScreenId.Shop);
        }

        public void BindRuntime(LudoVibeApp app)
        {
            _app = app;
            UiKit.BindTopBar(_topBar, onBack: () => _app.GoScreen(ScreenId.Lobby), onProfileClick: null, onCoinClick: null, onSettingsClick: null);

            UiKit.BindButton(_buyStarterBtn,  () => _app.BuyPack("Starter Pack", 20000, 3, "20K + 3D NO ADS"));
            UiKit.BindButton(_sun16hBtn,      () => _app.WatchNoAdsProgress());
            UiKit.BindButton(_sun5dBtn,       () => _app.BuyPack("No Ads 5 Days", 0, 5, "5 DAYS"));
            UiKit.BindButton(_sun15dBtn,      () => _app.BuyPack("No Ads 15 Days", 0, 15, "15 DAYS"));

            UiKit.BindButton(_free200Btn,     () => _app.ClaimFreeShopCoins(200));
            UiKit.BindButton(_free500Btn,     () => _app.ClaimFreeShopCoins(500));
            UiKit.BindButton(_free600Btn,     () => _app.ClaimFreeShopCoins(600));

            UiKit.BindButton(_pack6kBtn,      () => _app.BuyPack("6K Coin Pack", 9000, 0, "6K (+3K)"));
            UiKit.BindButton(_pack15kBtn,     () => _app.BuyPack("15K Coin Pack", 22500, 0, "15K (+7.5K)"));
            UiKit.BindButton(_pack50kBtn,     () => _app.BuyPack("50K Coin Pack", 75000, 0, "50K (+25K)"));

            UiKit.BindButton(_offerDiwaliBtn, () => _app.OpenModal(ModalId.DiwaliSpecial));
            UiKit.BindButton(_offerChestBtn,  () => _app.OpenModal(ModalId.CoinOffer));

            UiKit.BindBottomNavBar(_bottomNav, id => _app.GoScreen(id), mId => _app.OpenModal(mId));
        }

        private void AddSectionHeader(RectTransform parent, string title, string subtitle)
        {
            bool hasSub = !string.IsNullOrEmpty(subtitle);
            var box = UiKit.CreateRect($"Hdr_{title}", parent);
            box.sizeDelta = new Vector2(0f, hasSub ? 76f : 44f);

            // Flanking subtle gradient lines + centered title (exact .shop-div-row)
            var leftLine = UiKit.CreateImage("LeftLine", box, null, Palette.Hex("#82C8FF", 0.55f));
            UiKit.SetAnchor(leftLine.rectTransform, new Vector2(0, 1), new Vector2(0.30f, 1), new Vector2(0, 0.5f), new Vector2(10f, -21f), new Vector2(-20f, 3f));
            var rightLine = UiKit.CreateImage("RightLine", box, null, Palette.Hex("#82C8FF", 0.55f));
            UiKit.SetAnchor(rightLine.rectTransform, new Vector2(0.70f, 1), new Vector2(1, 1), new Vector2(1, 0.5f), new Vector2(-10f, -21f), new Vector2(-20f, 3f));

            var t = UiKit.CreateText("Title", box, title, 34f, Palette.TextLight, TextAlignmentOptions.Center, FontStyles.Bold, TextStroke.Small);
            UiKit.SetAnchor(t.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), Vector2.zero, new Vector2(0, 44f));

            if (hasSub)
            {
                var s = UiKit.CreateText("Sub", box, subtitle, 23f, Palette.Hex("#D2E8FF", 0.85f), TextAlignmentOptions.Center, FontStyles.Bold, TextStroke.None);
                UiKit.SetAnchor(s.rectTransform, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 0), Vector2.zero, new Vector2(0, 32f));
            }
        }

        private void BuildStarterPack(RectTransform parent)
        {
            var banner = UiKit.CreatePanel("StarterPackBanner", parent, "starter", false);
            banner.rectTransform.sizeDelta = new Vector2(0f, 236f);

            var box1 = UiKit.CreatePanel("ItemNoAds", banner.transform, "cream", false);
            UiKit.SetAnchor(box1.rectTransform, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(24f, 0f), new Vector2(182f, 174f));
            var i1 = UiKit.CreateImage("Ic", box1.transform, LudoArtFactory.GetNoAdsSprite(), Color.white);
            UiKit.SetAnchor(i1.rectTransform, new Vector2(0.5f, 0.64f), new Vector2(0.5f, 0.64f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(94f, 94f));
            var l1 = UiKit.CreateText("Txt", box1.transform, "3 DAYS", 25f, Palette.WarmBrownText, TextAlignmentOptions.Center, FontStyles.Bold, TextStroke.None);
            UiKit.SetAnchor(l1.rectTransform, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 0), new Vector2(0, 14f), new Vector2(0, 42f));

            var plus = UiKit.CreateText("Plus", banner.transform, "+", 52f, Palette.GoldBright, TextAlignmentOptions.Center, FontStyles.Bold, TextStroke.Small);
            UiKit.SetAnchor(plus.rectTransform, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(238f, 0f), new Vector2(56f, 56f));

            var box2 = UiKit.CreatePanel("ItemCoins", banner.transform, "cream", false);
            UiKit.SetAnchor(box2.rectTransform, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(272f, 0f), new Vector2(196f, 174f));
            var i2 = UiKit.CreateImage("Ic", box2.transform, LudoArtFactory.GetCoinStackSprite(), Color.white);
            UiKit.SetAnchor(i2.rectTransform, new Vector2(0.5f, 0.64f), new Vector2(0.5f, 0.64f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(98f, 98f));
            var l2 = UiKit.CreateText("Txt", box2.transform, "20,000", 26f, Palette.WarmBrownText, TextAlignmentOptions.Center, FontStyles.Bold, TextStroke.None);
            UiKit.SetAnchor(l2.rectTransform, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 0), new Vector2(0, 14f), new Vector2(0, 42f));

            var tag = UiKit.CreatePanel("Tag", banner.transform, "pill", false);
            UiKit.SetAnchor(tag.rectTransform, new Vector2(1, 1), new Vector2(1, 1), new Vector2(1, 1), new Vector2(-26f, -24f), new Vector2(260f, 50f));
            var tTxt = UiKit.CreateText("Txt", tag.transform, "STARTER PACK", 23f, Palette.TextLight, TextAlignmentOptions.Center, FontStyles.Bold, TextStroke.Small);
            UiKit.StretchFill(tTxt.rectTransform);

            _buyStarterBtn = UiKit.CreateGlossyButton("BuyStarter", banner.transform, string.Empty, "green", 30f, null);
            UiKit.SetAnchor(_buyStarterBtn.GetComponent<RectTransform>(), new Vector2(1, 0), new Vector2(1, 0), new Vector2(1, 0), new Vector2(-26f, 24f), new Vector2(246f, 108f));
            var priceTop = UiKit.CreateText("Price", _buyStarterBtn.transform, "$0.21", 38f, Color.white, TextAlignmentOptions.Center, FontStyles.Bold, TextStroke.Small);
            UiKit.SetAnchor(priceTop.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(12f, -10f), new Vector2(-20f, 52f));
            var priceOld = UiKit.CreateText("OldPrice", _buyStarterBtn.transform, "<s>$1.21</s>", 23f, new Color(1f, 1f, 1f, 0.85f), TextAlignmentOptions.Center, FontStyles.Bold, TextStroke.None);
            UiKit.SetAnchor(priceOld.rectTransform, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 0), new Vector2(12f, 12f), new Vector2(-20f, 34f));

            var saveBadge = UiKit.CreateCircularBadge("Save14Badge", _buyStarterBtn.transform, "SAVE\n14%", 76f, true, 17f);
            UiKit.SetAnchor(saveBadge.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(0.5f, 0.5f), new Vector2(-4f, -10f), new Vector2(76f, 76f));
        }

        private RectTransform CreateRow3(RectTransform parent, string name, float height)
        {
            var row = UiKit.CreateRect(name, parent);
            row.sizeDelta = new Vector2(0f, height);
            var hlg = row.gameObject.AddComponent<UnityEngine.UI.HorizontalLayoutGroup>();
            hlg.spacing = 22f;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = true;
            hlg.childForceExpandHeight = true;
            return row;
        }

        private void BuildRemoveAdsRow(RectTransform parent)
        {
            var row = CreateRow3(parent, "RemoveAdsRow", 330f);
            Sprite sunSpr = LudoArtFactory.GetRoundedSunburstSprite("sun_remove_ads", Palette.Hex("#FFE42B"), Palette.Hex("#FFB80A"), Palette.Hex("#FFE873"), Palette.Hex("#B86500"));

            UnityEngine.UI.Button AddSunCard(string title, string btnLabel, bool hasPlayIcon, bool bestValue, out TextMeshProUGUI labelRef)
            {
                var card = UiKit.CreateImage($"Sun_{title}", row, sunSpr, Color.white, true);
                var cardBtn = card.gameObject.AddComponent<UnityEngine.UI.Button>();
                cardBtn.targetGraphic = card;
                card.gameObject.AddComponent<UiButtonJuice>();

                var t = UiKit.CreateText("Title", card.transform, title, 28f, Palette.Hex("#5C2200"), TextAlignmentOptions.Center, FontStyles.Bold, TextStroke.None);
                UiKit.SetAnchor(t.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0, -18f), new Vector2(-12f, 44f));

                var ic = UiKit.CreateImage("NoAdsIc", card.transform, LudoArtFactory.GetNoAdsSprite(), Color.white);
                UiKit.SetAnchor(ic.rectTransform, new Vector2(0.5f, 0.54f), new Vector2(0.5f, 0.54f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(130f, 130f));

                var ctaPanel = UiKit.CreatePanel("ActionBar", card.transform, "red", false);
                UiKit.SetAnchor(ctaPanel.rectTransform, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 22f), new Vector2(268f, 66f));

                if (hasPlayIcon)
                {
                    var playIc = UiKit.CreateImage("Play", ctaPanel.transform, LudoArtFactory.GetPlayTriangleSprite(), Color.white);
                    UiKit.SetAnchor(playIc.rectTransform, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(16f, 2f), new Vector2(24f, 24f));
                    labelRef = UiKit.CreateText("Lbl", ctaPanel.transform, btnLabel, 23f, Color.white, TextAlignmentOptions.Center, FontStyles.Bold, TextStroke.Small);
                    UiKit.SetAnchor(labelRef.rectTransform, new Vector2(0, 0), new Vector2(1, 1), new Vector2(0.5f, 0.5f), new Vector2(14f, 2f), new Vector2(-40f, -6f));
                }
                else
                {
                    labelRef = UiKit.CreateText("Lbl", ctaPanel.transform, btnLabel, 30f, Color.white, TextAlignmentOptions.Center, FontStyles.Bold, TextStroke.Small);
                    UiKit.StretchFill(labelRef.rectTransform, 6, 6, 2, 6);
                }

                if (bestValue)
                {
                    var badge = UiKit.CreateCircularBadge("BestBadge", card.transform, "BEST\nVALUE", 84f, true, 15f);
                    UiKit.SetAnchor(badge.rectTransform, new Vector2(1, 1), new Vector2(1, 1), new Vector2(0.5f, 0.5f), new Vector2(-24f, -22f), new Vector2(84f, 84f));
                }

                return cardBtn;
            }

            _sun16hBtn = AddSunCard("16 HOURS", "Watch (0/5)", true,  false, out _watchNoAdsBtnText);
            _sun5dBtn  = AddSunCard("5 DAYS",   "$0.21",       false, false, out _);
            _sun15dBtn = AddSunCard("15 DAYS",  "$0.21",       false, true,  out _);
        }

        private void BuildFreeCoinsRow(RectTransform parent)
        {
            var row = CreateRow3(parent, "FreeCoinsRow", 292f);
            _free200Btn = BuildCoinShopCard(row, "200", "FREE!", "CLAIM", true, true, false);
            _free500Btn = BuildCoinShopCard(row, "500", "FREE!", "CLAIM", true, true, false);
            _free600Btn = BuildCoinShopCard(row, "600", "FREE!", "CLAIM", true, true, false);
        }

        private void BuildCoinPacksRow(RectTransform parent)
        {
            var row = CreateRow3(parent, "CoinPacksRow", 304f);
            _pack6kBtn  = BuildCoinShopCard(row, "6K",  "+3K\n<size=18>Extra</size>",   "$0.21", false, false, false);
            _pack15kBtn = BuildCoinShopCard(row, "15K", "+7.5K\n<size=18>Extra</size>", "$0.21", false, false, false);
            _pack50kBtn = BuildCoinShopCard(row, "50K", "+25K\n<size=18>Extra</size>",  "$0.21", false, false, true);
        }

        private UnityEngine.UI.Button BuildCoinShopCard(
            RectTransform parent,
            string topLabel,
            string midLabel,
            string ctaLabel,
            bool showPlayIcon,
            bool showNotifDot,
            bool bestValue)
        {
            var card = UiKit.CreatePanel($"CoinCard_{topLabel}", parent, "cream", true);
            var cardBtn = card.gameObject.AddComponent<UnityEngine.UI.Button>();
            cardBtn.targetGraphic = card;
            card.gameObject.AddComponent<UiButtonJuice>();

            // Top coin + amount row
            var ic = UiKit.CreateImage("CoinIc", card.transform, LudoArtFactory.GetCoinSprite(), Color.white);
            UiKit.SetAnchor(ic.rectTransform, new Vector2(0.24f, 0.83f), new Vector2(0.24f, 0.83f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(54f, 54f));
            var amtTxt = UiKit.CreateText("Amt", card.transform, topLabel, 42f, Palette.Hex("#6B2A00"), TextAlignmentOptions.Left, FontStyles.Bold, TextStroke.None);
            UiKit.SetAnchor(amtTxt.rectTransform, new Vector2(0.42f, 0.83f), new Vector2(0.95f, 0.83f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(0, 58f));

            // Middle purple bonus band
            var band = UiKit.CreateImage("PurpleBand", card.transform,
                LudoArtFactory.GetRadialBgSprite("shop_purple_band", Palette.Hex("#C74BFF"), Palette.Hex("#9B26F2"), Palette.Hex("#8214E0")), Color.white);
            UiKit.SetAnchor(band.rectTransform, new Vector2(0, 0.31f), new Vector2(1, 0.66f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-12f, 0f));
            var bTxt = UiKit.CreateText("MidTxt", band.transform, midLabel, 24f, Palette.TextLight, TextAlignmentOptions.Left, FontStyles.Bold, TextStroke.Small);
            bTxt.lineSpacing = -8f;
            UiKit.SetAnchor(bTxt.rectTransform, new Vector2(0, 0), new Vector2(0.62f, 1), new Vector2(0.5f, 0.5f), new Vector2(14f, 0f), Vector2.zero);
            var stIc = UiKit.CreateImage("StackIc", band.transform, LudoArtFactory.GetCoinStackSprite(), Color.white);
            UiKit.SetAnchor(stIc.rectTransform, new Vector2(0.79f, 0.5f), new Vector2(0.79f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(82f, 82f));

            // Bottom green CTA strip
            var cta = UiKit.CreatePanel("CtaStrip", card.transform, "green", false);
            UiKit.SetAnchor(cta.rectTransform, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 0), new Vector2(0, 10f), new Vector2(-14f, 74f));

            if (showPlayIcon)
            {
                var pIc = UiKit.CreateImage("Play", cta.transform, LudoArtFactory.GetPlayTriangleSprite(), Color.white);
                UiKit.SetAnchor(pIc.rectTransform, new Vector2(0.24f, 0.52f), new Vector2(0.24f, 0.52f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(24f, 24f));
                var cTxt = UiKit.CreateText("Txt", cta.transform, ctaLabel, 28f, Color.white, TextAlignmentOptions.Left, FontStyles.Bold, TextStroke.Small);
                UiKit.SetAnchor(cTxt.rectTransform, new Vector2(0.36f, 0), new Vector2(1, 1), new Vector2(0.5f, 0.5f), new Vector2(0, 2f), new Vector2(0, -6f));
            }
            else
            {
                var cTxt = UiKit.CreateText("Txt", cta.transform, ctaLabel, 32f, Color.white, TextAlignmentOptions.Center, FontStyles.Bold, TextStroke.Small);
                UiKit.StretchFill(cTxt.rectTransform, 4, 4, 2, 6);
            }

            if (showNotifDot)
            {
                var dot = UiKit.CreateCircularBadge("NotifDot", card.transform, "!", 42f, false, 23f);
                UiKit.SetAnchor(dot.rectTransform, new Vector2(1, 1), new Vector2(1, 1), new Vector2(0.5f, 0.5f), new Vector2(-14f, -14f), new Vector2(42f, 42f));
            }
            if (bestValue)
            {
                var badge = UiKit.CreateCircularBadge("BestBadge", card.transform, "BEST\nVALUE", 84f, true, 15f);
                UiKit.SetAnchor(badge.rectTransform, new Vector2(1, 1), new Vector2(1, 1), new Vector2(0.5f, 0.5f), new Vector2(-24f, -22f), new Vector2(84f, 84f));
            }

            return cardBtn;
        }

        private void BuildSpecialOffersRow(RectTransform parent)
        {
            var row = UiKit.CreateRect("SpecialOffersRow", parent);
            row.sizeDelta = new Vector2(0f, 168f);
            var hlg = row.gameObject.AddComponent<UnityEngine.UI.HorizontalLayoutGroup>();
            hlg.spacing = 24f;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = true;
            hlg.childForceExpandHeight = true;

            _offerDiwaliBtn = UiKit.CreateGlossyButton("OfferDiwali", row, "Diwali Special\n<size=24><color=#E5CCFF>Dice + 2 Skins + 6K</color></size>", "diwali", 38f, null, Palette.TextGold);
            _offerChestBtn  = UiKit.CreateGlossyButton("OfferChest",  row, "50,000 Coins\n<size=24><color=#E5CCFF>Save 54% Chest!</color></size>",  "chest_card", 38f, null, Palette.TextGold);
        }

        public void Refresh(GameStateManager state)
        {
            if (state == null || state.Data == null) return;
            if (_topBar != null && _topBar.CoinText != null) _topBar.CoinText.text = state.Data.Coins.ToString("N0");
            if (_watchNoAdsBtnText != null) _watchNoAdsBtnText.text = $"Watch ({state.Data.NoAdsAdProgress}/5)";
            if (_offerDiwaliBtn != null) _offerDiwaliBtn.gameObject.SetActive(state.LiveOpsEnabled);
            if (_bottomNav != null && _bottomNav.AdBanner != null) _bottomNav.AdBanner.SetActive(!state.IsNoAdsActive);
        }
    }
}
