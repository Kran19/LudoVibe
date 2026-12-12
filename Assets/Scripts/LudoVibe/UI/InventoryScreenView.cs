using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace LudoVibe
{
    /// <summary>
    /// Inventory Screen with Tokens (18 skins) and Dice (5 skins) tabs, scrollable 3-column cream cards,
    /// equipped highlights, and ad unlock progress bars.
    /// </summary>
    public sealed class InventoryScreenView : MonoBehaviour
    {
        private LudoVibeApp _app;
        private TextMeshProUGUI _coinText;
        private GameObject _adBanner;
        private UnityEngine.UI.Image _tokensTabImg;
        private UnityEngine.UI.Image _diceTabImg;
        private RectTransform _gridContent;
        private bool _showingDice;

        public bool ShowingDice => _showingDice;

        public void Build(LudoVibeApp app, RectTransform parent)
        {
            _app = app;
            var (c, m, e) = Palette.LobbyGradient;
            var bg = UiKit.CreateImage("InvBg", parent, LudoArtFactory.GetRadialBgSprite("bg_lobby", c, m, e), Color.white);
            UiKit.StretchFill(bg.rectTransform);
            UiKit.CreatePatternBackground(parent);

            UiKit.CreateTopBar(
                parent,
                showBack: true,
                onBack: () => _app.GoScreen(ScreenId.Lobby),
                onProfileClick: null,
                onCoinClick: () => _app.GoScreen(ScreenId.Shop),
                onSettingsClick: null,
                out _coinText,
                out _,
                out _);

            // Category Tabs Row
            var tabsRow = UiKit.CreateRect("TabsRow", parent);
            UiKit.SetAnchor(tabsRow, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0f, -124f), new Vector2(-48f, 96f));

            var tokBtn = UiKit.CreateGlossyButton("TabTokens", tabsRow, "TOKENS", "blue", 30f, () => SetTab(false));
            UiKit.SetAnchor(tokBtn.GetComponent<RectTransform>(), new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0.5f), Vector2.zero, new Vector2(240f, 86f));
            _tokensTabImg = tokBtn.GetComponent<UnityEngine.UI.Image>();

            var diceBtn = UiKit.CreateGlossyButton("TabDice", tabsRow, "DICE", "dark", 30f, () => SetTab(true));
            UiKit.SetAnchor(diceBtn.GetComponent<RectTransform>(), new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(258f, 0f), new Vector2(240f, 86f));
            _diceTabImg = diceBtn.GetComponent<UnityEngine.UI.Image>();

            // Panel Container
            var panel = UiKit.CreateImage("InvPanel", parent, null, Palette.Hex("#0F4BB5", 0.94f));
            UiKit.StretchFill(panel.rectTransform, 0f, 0f, 224f, 232f);
            var borderTop = UiKit.CreateImage("TopLine", panel.transform, null, Palette.NeonBlue);
            UiKit.SetAnchor(borderTop.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), Vector2.zero, new Vector2(0f, 5f));

            var (scroll, content) = UiKit.CreateVerticalScroll("InvScroll", panel.transform);
            UiKit.StretchFill(scroll.GetComponent<RectTransform>(), 16f, 16f, 14f, 12f);

            var glg = content.gameObject.AddComponent<UnityEngine.UI.GridLayoutGroup>();
            glg.constraint = UnityEngine.UI.GridLayoutGroup.Constraint.FixedColumnCount;
            glg.constraintCount = 3;
            glg.spacing = new Vector2(24f, 24f);
            glg.padding = new RectOffset(14, 14, 16, 28);
            glg.cellSize = new Vector2(316f, 368f);
            glg.childAlignment = TextAnchor.UpperCenter;
            _gridContent = content;

            UiKit.CreateBottomNavBar(parent, ScreenId.Inventory, id => _app.GoScreen(id), mId => _app.OpenModal(mId), out _adBanner);
        }

        public void SetTab(bool showDice)
        {
            _showingDice = showDice;
            _tokensTabImg.sprite = LudoArtFactory.GetButtonSprite(showDice ? "dark" : "blue");
            _diceTabImg.sprite = LudoArtFactory.GetButtonSprite(showDice ? "blue" : "dark");
            RebuildCards();
        }

        public void Refresh(GameStateManager state)
        {
            if (_coinText != null) _coinText.text = state.Data.Coins.ToString("N0");
            if (_adBanner != null) _adBanner.SetActive(state.Data.NoAdsDays <= 0);
            RebuildCards();
        }

        private void RebuildCards()
        {
            if (_gridContent == null || _app == null) return;
            for (int i = _gridContent.childCount - 1; i >= 0; i--)
                Destroy(_gridContent.GetChild(i).gameObject);

            var state = _app.State;
            if (!_showingDice)
            {
                foreach (var sk in GameCatalog.TokenSkins)
                {
                    bool owned = state.OwnsToken(sk.Id);
                    bool equipped = state.Data.EquippedToken == sk.Id;
                    int prog = state.GetAdProgress("t_" + sk.Id);
                    CreateInventoryCard(sk.DisplayName, sk.Header, owned, equipped, prog, sk.AdsRequired,
                        body =>
                        {
                            var g = body.gameObject.AddComponent<UnityEngine.UI.GridLayoutGroup>();
                            g.constraint = UnityEngine.UI.GridLayoutGroup.Constraint.FixedColumnCount;
                            g.constraintCount = 2;
                            g.cellSize = new Vector2(96f, 96f);
                            g.spacing = new Vector2(10f, 8f);
                            g.childAlignment = TextAnchor.MiddleCenter;
                            PlayerColor[] cols = { PlayerColor.Red, PlayerColor.Green, PlayerColor.Blue, PlayerColor.Yellow };
                            foreach (var pc in cols)
                            {
                                var ti = UiKit.CreateImage($"P_{pc}", body, LudoArtFactory.GetTokenSprite(sk.Id, pc), Color.white);
                                ti.preserveAspect = true;
                            }
                        },
                        () => _app.OpenItemPreview(false, sk.Id));
                }
            }
            else
            {
                foreach (var dk in GameCatalog.DiceSkins)
                {
                    bool owned = state.OwnsDice(dk.Id);
                    bool equipped = state.Data.EquippedDice == dk.Id;
                    int prog = state.GetAdProgress("d_" + dk.Id);
                    CreateInventoryCard(dk.DisplayName, dk.Header, owned, equipped, prog, dk.AdsRequired,
                        body =>
                        {
                            var di = UiKit.CreateImage("DiceIcon", body, LudoArtFactory.GetDiceSprite(dk.Id, 6), Color.white);
                            UiKit.SetAnchor(di.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(168f, 168f));
                        },
                        () => _app.OpenItemPreview(true, dk.Id));
                }
            }
        }

        private void CreateInventoryCard(
            string title,
            CardHeaderStyle headerStyle,
            bool owned,
            bool equipped,
            int progress,
            int required,
            System.Action<RectTransform> buildBody,
            System.Action onClick)
        {
            string hdrStyle = headerStyle == CardHeaderStyle.Green ? "green" : headerStyle == CardHeaderStyle.Purple ? "purple" : "orange";

            var cardImg = UiKit.CreatePanel($"Card_{title}", _gridContent, "cream", true);
            if (equipped)
            {
                var glow = cardImg.gameObject.AddComponent<UnityEngine.UI.Outline>();
                glow.effectColor = Palette.HighlightGreen;
                glow.effectDistance = new Vector2(5f, -5f);
            }
            var btn = cardImg.gameObject.AddComponent<UnityEngine.UI.Button>();
            btn.targetGraphic = cardImg;
            cardImg.gameObject.AddComponent<UiButtonJuice>();
            btn.onClick.AddListener(() =>
            {
                SfxManager.Instance?.Play(SfxId.Click);
                onClick?.Invoke();
            });

            // Header bar
            var hdr = UiKit.CreatePanel("Header", cardImg.transform, hdrStyle, false);
            UiKit.SetAnchor(hdr.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0, -4f), new Vector2(-8f, 64f));
            var hTxt = UiKit.CreateText("Name", hdr.transform, title, 24f, Palette.TextLight);
            UiKit.StretchFill(hTxt.rectTransform, 6, 6, 4, 8);

            // Body area
            var body = UiKit.CreateRect("Body", cardImg.transform);
            UiKit.StretchFill(body, 10f, 10f, 70f, 76f);
            buildBody?.Invoke(body);

            // Footer strip
            string footStyle = equipped ? "green" : (owned ? "blue" : hdrStyle);
            var foot = UiKit.CreatePanel("Footer", cardImg.transform, footStyle, false);
            UiKit.SetAnchor(foot.rectTransform, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 0), new Vector2(0, 6f), new Vector2(-10f, 62f));

            string footText = equipped ? "EQUIPPED" : owned ? "EQUIP" : $"WATCH {progress}/{required}";
            var fTxt = UiKit.CreateText("FootTxt", foot.transform, footText, 23f, Palette.TextLight);
            UiKit.StretchFill(fTxt.rectTransform, 6, 6, 4, 6);
        }
    }
}
