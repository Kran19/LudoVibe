using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace LudoVibe
{
    /// <summary>
    /// Shop Screen matching ludo.html: scalloped awning, Starter Pack, Remove Ads sunburst cards,
    /// Free Coins, Coin Packs with Best Value badge, and Diwali / 50K Chest special offers.
    /// </summary>
    public sealed class ShopScreenView : MonoBehaviour
    {
        private LudoVibeApp _app;
        private TextMeshProUGUI _coinText;
        private TextMeshProUGUI _watchNoAdsBtnText;
        private GameObject _adBanner;

        public void Build(LudoVibeApp app, RectTransform parent)
        {
            _app = app;
            var (c, m, e) = Palette.LobbyGradient;
            var bg = UiKit.CreateImage("ShopBg", parent, LudoArtFactory.GetRadialBgSprite("bg_lobby", c, m, e), Color.white);
            UiKit.StretchFill(bg.rectTransform);
            UiKit.CreatePatternBackground(parent);

            // Scalloped red/white awning at top
            var awning = UiKit.CreateImage("ShopAwning", parent, LudoArtFactory.GetAwningSprite(), Color.white);
            UiKit.SetAnchor(awning.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), Vector2.zero, new Vector2(0f, 70f));

            // Top bar just below awning
            var topBar = UiKit.CreateTopBar(
                parent,
                showBack: true,
                onBack: () => _app.GoScreen(ScreenId.Lobby),
                onProfileClick: null,
                onCoinClick: null,
                onSettingsClick: null,
                out _coinText,
                out _,
                out _);
            topBar.anchoredPosition = new Vector2(0f, -78f);

            // Scroll Area
            var (scroll, content) = UiKit.CreateVerticalScroll("ShopScroll", parent);
            UiKit.StretchFill(scroll.GetComponent<RectTransform>(), 24f, 24f, 186f, 238f);

            var vlg = content.gameObject.AddComponent<UnityEngine.UI.VerticalLayoutGroup>();
            vlg.spacing = 28f;
            vlg.padding = new RectOffset(8, 8, 12, 36);
            vlg.childControlWidth = true;
            vlg.childControlHeight = false;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            BuildStarterPack(content);
            AddSectionHeader(content, "REMOVE ADS", "Remove Annoying Forced Ads");
            BuildRemoveAdsRow(content);
            AddSectionHeader(content, "FREE COINS", "Claim Quick Rewards for Bonus Coins");
            BuildFreeCoinsRow(content);
            AddSectionHeader(content, "COIN PACKS", "Instant Value Bundles");
            BuildCoinPacksRow(content);
            AddSectionHeader(content, "SPECIAL OFFERS", "Limited LiveOps Bundles");
            BuildSpecialOffersRow(content);

            UiKit.CreateBottomNavBar(parent, ScreenId.Shop, id => _app.GoScreen(id), mId => _app.OpenModal(mId), out _adBanner);
        }

        private void AddSectionHeader(RectTransform parent, string title, string subtitle)
        {
            var box = UiKit.CreateRect($"Hdr_{title}", parent);
            box.sizeDelta = new Vector2(0f, 74f);
            var t = UiKit.CreateText("Title", box, $"───  {title}  ───", 32f, Palette.TextLight);
            UiKit.SetAnchor(t.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), Vector2.zero, new Vector2(0, 42f));
            var s = UiKit.CreateText("Sub", box, subtitle, 22f, Palette.TextSoftBlue, TextAlignmentOptions.Center, FontStyles.Normal, false);
            UiKit.SetAnchor(s.rectTransform, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 0), Vector2.zero, new Vector2(0, 32f));
        }

        private void BuildStarterPack(RectTransform parent)
        {
            var banner = UiKit.CreatePanel("StarterPackBanner", parent, "purple", false);
            banner.rectTransform.sizeDelta = new Vector2(0f, 226f);

            var box1 = UiKit.CreatePanel("ItemNoAds", banner.transform, "cream", false);
            UiKit.SetAnchor(box1.rectTransform, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(24f, 0f), new Vector2(180f, 168f));
            var i1 = UiKit.CreateImage("Ic", box1.transform, LudoArtFactory.GetNoAdsSprite(), Color.white);
            UiKit.SetAnchor(i1.rectTransform, new Vector2(0.5f, 0.64f), new Vector2(0.5f, 0.64f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(92f, 92f));
            var l1 = UiKit.CreateText("Txt", box1.transform, "3 DAYS", 24f, Palette.WarmBrownText, TextAlignmentOptions.Center, FontStyles.Bold, false);
            UiKit.SetAnchor(l1.rectTransform, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 0), new Vector2(0, 12f), new Vector2(0, 42f));

            var plus = UiKit.CreateText("Plus", banner.transform, "+", 48f, Palette.GoldBright);
            UiKit.SetAnchor(plus.rectTransform, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(236f, 0f), new Vector2(54f, 54f));

            var box2 = UiKit.CreatePanel("ItemCoins", banner.transform, "cream", false);
            UiKit.SetAnchor(box2.rectTransform, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(268f, 0f), new Vector2(190f, 168f));
            var i2 = UiKit.CreateImage("Ic", box2.transform, LudoArtFactory.GetCoinStackSprite(), Color.white);
            UiKit.SetAnchor(i2.rectTransform, new Vector2(0.5f, 0.64f), new Vector2(0.5f, 0.64f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(96f, 96f));
            var l2 = UiKit.CreateText("Txt", box2.transform, "20,000", 25f, Palette.WarmBrownText, TextAlignmentOptions.Center, FontStyles.Bold, false);
            UiKit.SetAnchor(l2.rectTransform, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 0), new Vector2(0, 12f), new Vector2(0, 42f));

            var tag = UiKit.CreatePanel("Tag", banner.transform, "navy", false);
            UiKit.SetAnchor(tag.rectTransform, new Vector2(1, 1), new Vector2(1, 1), new Vector2(1, 1), new Vector2(-26f, -22f), new Vector2(280f, 52f));
            var tTxt = UiKit.CreateText("Txt", tag.transform, "STARTER PACK", 23f, Palette.TextLight);
            UiKit.StretchFill(tTxt.rectTransform);

            var buyBtn = UiKit.CreateGlossyButton("BuyStarter", banner.transform, "CLAIM $0.21", "green", 30f,
                () => _app.BuyPack("Starter Pack", 20000, 3, "20K + 3D NO ADS"));
            UiKit.SetAnchor(buyBtn.GetComponent<RectTransform>(), new Vector2(1, 0), new Vector2(1, 0), new Vector2(1, 0), new Vector2(-26f, 24f), new Vector2(280f, 96f));
        }

        private RectTransform CreateRow3(RectTransform parent, string name, float height)
        {
            var row = UiKit.CreateRect(name, parent);
            row.sizeDelta = new Vector2(0f, height);
            var hlg = row.gameObject.AddComponent<UnityEngine.UI.HorizontalLayoutGroup>();
            hlg.spacing = 20f;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = true;
            hlg.childForceExpandHeight = true;
            return row;
        }

        private void BuildRemoveAdsRow(RectTransform parent)
        {
            var row = CreateRow3(parent, "RemoveAdsRow", 310f);

            void AddSunCard(string title, string btnLabel, bool bestValue, System.Action onClick, out TextMeshProUGUI labelRef)
            {
                var card = UiKit.CreateImage($"Sun_{title}", row, LudoArtFactory.GetSunburstSprite("sun_gold", Palette.Hex("#FFE42B"), Palette.Hex("#FFB80A")), Color.white, true);
                var outline = card.gameObject.AddComponent<UnityEngine.UI.Outline>();
                outline.effectColor = Palette.GoldSoft;
                outline.effectDistance = new Vector2(4f, -4f);

                var t = UiKit.CreateText("Title", card.transform, title, 28f, Palette.WarmBrownText, TextAlignmentOptions.Center, FontStyles.Bold, false);
                UiKit.SetAnchor(t.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0, -14f), new Vector2(0, 44f));

                var ic = UiKit.CreateImage("NoAdsIc", card.transform, LudoArtFactory.GetNoAdsSprite(), Color.white);
                UiKit.SetAnchor(ic.rectTransform, new Vector2(0.5f, 0.54f), new Vector2(0.5f, 0.54f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(124f, 124f));

                var btn = UiKit.CreateGlossyButton("ActionBtn", card.transform, btnLabel, "red", 24f, onClick);
                UiKit.SetAnchor(btn.GetComponent<RectTransform>(), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 14f), new Vector2(276f, 68f));
                labelRef = btn.GetComponentInChildren<TextMeshProUGUI>();

                if (bestValue)
                {
                    var badge = UiKit.CreatePanel("BestBadge", card.transform, "red", false);
                    UiKit.SetAnchor(badge.rectTransform, new Vector2(1, 1), new Vector2(1, 1), new Vector2(0.5f, 0.5f), new Vector2(-18f, -12f), new Vector2(96f, 52f));
                    var bt = UiKit.CreateText("BestTxt", badge.transform, "BEST", 20f, Palette.GoldBright);
                    UiKit.StretchFill(bt.rectTransform);
                }
            }

            AddSunCard("16 HOURS", "WATCH 0/5", false, () => _app.WatchNoAdsProgress(), out _watchNoAdsBtnText);
            AddSunCard("5 DAYS", "$0.21", false, () => _app.BuyPack("No Ads 5 Days", 0, 5, "5 DAYS NO ADS"), out _);
            AddSunCard("15 DAYS", "$0.21", true, () => _app.BuyPack("No Ads 15 Days", 0, 15, "15 DAYS NO ADS"), out _);
        }

        private void BuildFreeCoinsRow(RectTransform parent)
        {
            var row = CreateRow3(parent, "FreeCoinsRow", 290f);
            int[] amounts = { 200, 500, 600 };
            foreach (int amt in amounts)
            {
                int captured = amt;
                BuildCoinShopCard(row, amt.ToString(), "FREE!", "CLAIM", false, () => _app.ClaimFreeShopCoins(captured));
            }
        }

        private void BuildCoinPacksRow(RectTransform parent)
        {
            var row = CreateRow3(parent, "CoinPacksRow", 300f);
            BuildCoinShopCard(row, "6K", "+3K Extra", "$0.21", false, () => _app.BuyPack("6K Coin Pack", 9000, 0, "6K (+3K)"));
            BuildCoinShopCard(row, "15K", "+7.5K Extra", "$0.21", false, () => _app.BuyPack("15K Coin Pack", 22500, 0, "15K (+7.5K)"));
            BuildCoinShopCard(row, "50K", "+25K Extra", "$0.21", true, () => _app.BuyPack("50K Coin Pack", 75000, 0, "50K (+25K)"));
        }

        private void BuildCoinShopCard(RectTransform parent, string topLabel, string midLabel, string ctaLabel, bool bestValue, System.Action onClick)
        {
            var card = UiKit.CreatePanel($"CoinCard_{topLabel}", parent, "cream", false);

            var ic = UiKit.CreateImage("CoinIc", card.transform, LudoArtFactory.GetCoinSprite(), Color.white);
            UiKit.SetAnchor(ic.rectTransform, new Vector2(0.24f, 0.84f), new Vector2(0.24f, 0.84f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(54f, 54f));
            var amtTxt = UiKit.CreateText("Amt", card.transform, topLabel, 38f, Palette.WarmBrownText, TextAlignmentOptions.Left, FontStyles.Bold, false);
            UiKit.SetAnchor(amtTxt.rectTransform, new Vector2(0.42f, 0.84f), new Vector2(0.95f, 0.84f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(0, 56f));

            var band = UiKit.CreateImage("PurpleBand", card.transform, null, Palette.PurpleMid);
            UiKit.SetAnchor(band.rectTransform, new Vector2(0, 0.34f), new Vector2(1, 0.68f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-12f, 0f));
            var bTxt = UiKit.CreateText("MidTxt", band.transform, midLabel, 24f, Palette.TextLight, TextAlignmentOptions.Left);
            UiKit.SetAnchor(bTxt.rectTransform, new Vector2(0, 0), new Vector2(0.62f, 1), new Vector2(0.5f, 0.5f), new Vector2(12f, 0f), Vector2.zero);
            var stIc = UiKit.CreateImage("StackIc", band.transform, LudoArtFactory.GetCoinStackSprite(), Color.white);
            UiKit.SetAnchor(stIc.rectTransform, new Vector2(0.80f, 0.5f), new Vector2(0.80f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(78f, 78f));

            var cta = UiKit.CreateGlossyButton("Cta", card.transform, ctaLabel, "green", 28f, onClick);
            UiKit.SetAnchor(cta.GetComponent<RectTransform>(), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 12f), new Vector2(276f, 72f));

            if (bestValue)
            {
                var badge = UiKit.CreatePanel("BestBadge", card.transform, "red", false);
                UiKit.SetAnchor(badge.rectTransform, new Vector2(1, 1), new Vector2(1, 1), new Vector2(0.5f, 0.5f), new Vector2(-20f, -14f), new Vector2(96f, 50f));
                var bt = UiKit.CreateText("BestTxt", badge.transform, "BEST", 20f, Palette.GoldBright);
                UiKit.StretchFill(bt.rectTransform);
            }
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

            var b1 = UiKit.CreateGlossyButton("OfferDiwali", row, "DIWALI SPECIAL\n<size=24>Dice + 2 Skins + 6K</size>", "diwali", 32f,
                () => _app.OpenModal(ModalId.DiwaliSpecial), Palette.GoldBright);
            var b2 = UiKit.CreateGlossyButton("OfferChest", row, "50,000 COINS\n<size=24>Save 54% Chest!</size>", "purple", 32f,
                () => _app.OpenModal(ModalId.CoinOffer), Palette.GoldBright);
        }

        public void Refresh(GameStateManager state)
        {
            if (_coinText != null) _coinText.text = state.Data.Coins.ToString("N0");
            if (_watchNoAdsBtnText != null) _watchNoAdsBtnText.text = $"WATCH {state.Data.NoAdsAdProgress}/5";
            if (_adBanner != null) _adBanner.SetActive(state.Data.NoAdsDays <= 0);
        }
    }
}
