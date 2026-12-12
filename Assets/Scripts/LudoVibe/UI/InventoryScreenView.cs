using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace LudoVibe
{
    /// <summary>
    /// Inventory Screen matching ludo.html 1:1: compact icon folder tabs (Red+Yellow pawns / Star dice)
    /// flush on the royal-blue panel, 3-column cream cards with downward triangle header notches,
    /// green equipped halo, and golden horizontal ad-unlock progress bars (0/5 ADS).
    /// Serializes child UI references and pre-populates preview cards for Unity Edit Mode inspection.
    /// </summary>
    public sealed class InventoryScreenView : MonoBehaviour
    {
        private LudoVibeApp _app;

        [SerializeField] private TopBarRefs _topBar;
        [SerializeField] private BottomNavRefs _bottomNav;
        [SerializeField] private UnityEngine.UI.Button _tokensTabBtn;
        [SerializeField] private UnityEngine.UI.Button _diceTabBtn;
        [SerializeField] private UnityEngine.UI.Image _tokensTabImg;
        [SerializeField] private UnityEngine.UI.Image _diceTabImg;
        [SerializeField] private RectTransform _tokensTabRt;
        [SerializeField] private RectTransform _diceTabRt;
        [SerializeField] private RectTransform _gridContent;
        [SerializeField] private UnityEngine.UI.ScrollRect _scrollRect;

        private bool _showingDice;

        public bool ShowingDice => _showingDice;

        public void Build(RectTransform parent)
        {
            var (c, m, e) = Palette.LobbyGradient;
            var bg = UiKit.CreateImage("InvBg", parent, LudoArtFactory.GetRadialBgSprite("bg_lobby", c, m, e), Color.white);
            UiKit.StretchFill(bg.rectTransform);
            UiKit.CreatePatternBackground(parent);

            _topBar = UiKit.CreateTopBar(parent, showBack: true, showSettings: false);

            // Compact Folder-Style Icon Tabs Row (exact ludo.html .inv-tabs-row)
            var tabsRow = UiKit.CreateRect("TabsRow", parent);
            UiKit.SetAnchor(tabsRow, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0f, -124f), new Vector2(-64f, 114f));

            // Tokens Tab: Red + Yellow pawns side-by-side
            _tokensTabImg = UiKit.CreatePanel("TabTokens", tabsRow, "inv_tab_active", true);
            _tokensTabRt = _tokensTabImg.rectTransform;
            UiKit.SetAnchor(_tokensTabRt, new Vector2(0, 0), new Vector2(0, 0), new Vector2(0, 0), Vector2.zero, new Vector2(182f, 110f));
            _tokensTabBtn = _tokensTabImg.gameObject.AddComponent<UnityEngine.UI.Button>();
            _tokensTabBtn.targetGraphic = _tokensTabImg;

            var redPawn = UiKit.CreateImage("RedPawn", _tokensTabRt, LudoArtFactory.GetTokenSprite("pawn", PlayerColor.Red), Color.white);
            UiKit.SetAnchor(redPawn.rectTransform, new Vector2(0.36f, 0.50f), new Vector2(0.36f, 0.50f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(68f, 68f));
            redPawn.preserveAspect = true;
            var yelPawn = UiKit.CreateImage("YelPawn", _tokensTabRt, LudoArtFactory.GetTokenSprite("pawn", PlayerColor.Yellow), Color.white);
            UiKit.SetAnchor(yelPawn.rectTransform, new Vector2(0.66f, 0.46f), new Vector2(0.66f, 0.46f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(56f, 56f));
            yelPawn.preserveAspect = true;

            // Dice Tab: Golden Star 5-pip die
            _diceTabImg = UiKit.CreatePanel("TabDice", tabsRow, "inv_tab_idle", true);
            _diceTabRt = _diceTabImg.rectTransform;
            UiKit.SetAnchor(_diceTabRt, new Vector2(0, 0), new Vector2(0, 0), new Vector2(0, 0), new Vector2(196f, 0f), new Vector2(182f, 96f));
            _diceTabBtn = _diceTabImg.gameObject.AddComponent<UnityEngine.UI.Button>();
            _diceTabBtn.targetGraphic = _diceTabImg;

            var starDice = UiKit.CreateImage("StarDice", _diceTabRt, LudoArtFactory.GetDiceSprite("star", 5), Color.white);
            UiKit.SetAnchor(starDice.rectTransform, new Vector2(0.5f, 0.50f), new Vector2(0.5f, 0.50f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(66f, 66f));
            starDice.preserveAspect = true;

            // Main Royal-Blue Inventory Panel flush below tabs
            var panel = UiKit.CreateImage("InvPanel", parent, LudoArtFactory.GetRadialBgSprite("inv_panel_bg", Palette.Hex("#1463D4"), Palette.Hex("#104EB5"), Palette.Hex("#0D3D94")), Color.white);
            UiKit.StretchFill(panel.rectTransform, 0f, 0f, 236f, 248f);

            var borderTop = UiKit.CreateImage("TopLine", panel.transform, null, Palette.Hex("#59CAFF"));
            UiKit.SetAnchor(borderTop.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), Vector2.zero, new Vector2(0f, 5f));

            var (scroll, content) = UiKit.CreateVerticalScroll("InvScroll", panel.transform);
            UiKit.StretchFill(scroll.GetComponent<RectTransform>(), 16f, 16f, 12f, 10f);

            var glg = content.gameObject.AddComponent<UnityEngine.UI.GridLayoutGroup>();
            glg.constraint = UnityEngine.UI.GridLayoutGroup.Constraint.FixedColumnCount;
            glg.constraintCount = 3;
            glg.spacing = new Vector2(26f, 26f);
            glg.padding = new RectOffset(14, 14, 20, 32);
            glg.cellSize = new Vector2(314f, 386f);
            glg.childAlignment = TextAnchor.UpperCenter;
            _gridContent = content;
            _scrollRect = scroll;

            _bottomNav = UiKit.CreateBottomNavBar(parent, ScreenId.Inventory);

            // Populate default 18-token preview grid so Inventory looks 100% rich in Edit Mode too
            RebuildCards(new PlayerSaveData(), resetScroll: true);
        }

        public void BindRuntime(LudoVibeApp app)
        {
            _app = app;
            UiKit.BindTopBar(
                _topBar,
                onBack: () => _app.GoScreen(ScreenId.Lobby),
                onProfileClick: null,
                onCoinClick: () => _app.GoScreen(ScreenId.Shop),
                onSettingsClick: null);

            UiKit.BindButton(_tokensTabBtn, () => SetTab(false));
            UiKit.BindButton(_diceTabBtn,   () => SetTab(true));
            UiKit.BindBottomNavBar(_bottomNav, id => _app.GoScreen(id), mId => _app.OpenModal(mId));
        }

        public void SetTab(bool showDice)
        {
            _showingDice = showDice;
            if (_tokensTabImg != null) _tokensTabImg.sprite = LudoArtFactory.GetButtonSprite(showDice ? "inv_tab_idle" : "inv_tab_active");
            if (_diceTabImg != null) _diceTabImg.sprite = LudoArtFactory.GetButtonSprite(showDice ? "inv_tab_active" : "inv_tab_idle");
            if (_tokensTabRt != null) _tokensTabRt.sizeDelta = new Vector2(182f, showDice ? 96f : 112f);
            if (_diceTabRt != null) _diceTabRt.sizeDelta = new Vector2(182f, showDice ? 112f : 96f);
            RebuildCards(resetScroll: true);
        }

        public void Refresh(GameStateManager state)
        {
            if (state == null || state.Data == null) return;
            if (_topBar != null && _topBar.CoinText != null) _topBar.CoinText.text = state.Data.Coins.ToString("N0");
            if (_bottomNav != null && _bottomNav.AdBanner != null) _bottomNav.AdBanner.SetActive(state.Data.NoAdsDays <= 0);
            RebuildCards(resetScroll: false);
        }

        private void RebuildCards(PlayerSaveData previewOverride = null, bool resetScroll = false)
        {
            if (_gridContent == null) return;
            if (previewOverride == null && (_app == null || _app.State == null)) return;

            for (int i = _gridContent.childCount - 1; i >= 0; i--)
            {
                var child = _gridContent.GetChild(i);
                child.gameObject.SetActive(false);
                child.SetParent(null, false);
                UiKit.SafeDestroy(child.gameObject);
            }

            var data = previewOverride ?? _app.State.Data;
            var state = previewOverride == null ? _app.State : null;

            if (!_showingDice)
            {
                foreach (var sk in GameCatalog.TokenSkins)
                {
                    bool owned = state != null ? state.OwnsToken(sk.Id) : data.OwnedTokens.Contains(sk.Id);
                    bool equipped = data.EquippedToken == sk.Id;
                    int prog = state != null ? state.GetAdProgress("t_" + sk.Id) : 0;
                    string capturedId = sk.Id;
                    CreateInventoryCard(sk.DisplayName, sk.Header, owned, equipped, prog, sk.AdsRequired,
                        body =>
                        {
                            var g = body.gameObject.AddComponent<UnityEngine.UI.GridLayoutGroup>();
                            g.constraint = UnityEngine.UI.GridLayoutGroup.Constraint.FixedColumnCount;
                            g.constraintCount = 2;
                            g.cellSize = new Vector2(96f, 96f);
                            g.spacing = new Vector2(12f, 8f);
                            g.childAlignment = TextAnchor.MiddleCenter;
                            PlayerColor[] cols = { PlayerColor.Red, PlayerColor.Green, PlayerColor.Blue, PlayerColor.Yellow };
                            foreach (var pc in cols)
                            {
                                var ti = UiKit.CreateImage($"P_{pc}", body, LudoArtFactory.GetTokenSprite(capturedId, pc), Color.white);
                                ti.preserveAspect = true;
                            }
                        },
                        state != null ? () => _app.OpenItemPreview(false, capturedId) : (System.Action)null);
                }
            }
            else
            {
                foreach (var dk in GameCatalog.DiceSkins)
                {
                    bool owned = state != null ? state.OwnsDice(dk.Id) : data.OwnedDice.Contains(dk.Id);
                    bool equipped = data.EquippedDice == dk.Id;
                    int prog = state != null ? state.GetAdProgress("d_" + dk.Id) : 0;
                    string capturedId = dk.Id;
                    CreateInventoryCard(dk.DisplayName, dk.Header, owned, equipped, prog, dk.AdsRequired,
                        body =>
                        {
                            var di = UiKit.CreateImage("DiceIcon", body, LudoArtFactory.GetDiceSprite(capturedId, 6), Color.white);
                            UiKit.SetAnchor(di.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(174f, 174f));
                            di.preserveAspect = true;
                        },
                        state != null ? () => _app.OpenItemPreview(true, capturedId) : (System.Action)null);
                }
            }

            LayoutRebuilder.ForceRebuildLayoutImmediate(_gridContent);
            if (_scrollRect == null) _scrollRect = _gridContent.GetComponentInParent<UnityEngine.UI.ScrollRect>();
            if (resetScroll)
            {
                _gridContent.anchoredPosition = Vector2.zero;
                if (_scrollRect != null)
                {
                    _scrollRect.StopMovement();
                    _scrollRect.verticalNormalizedPosition = 1f;
                }
            }
            else if (_scrollRect != null && _scrollRect.viewport != null)
            {
                float maxScroll = Mathf.Max(0f, _gridContent.rect.height - _scrollRect.viewport.rect.height);
                float clampedY = Mathf.Clamp(_gridContent.anchoredPosition.y, 0f, maxScroll);
                _gridContent.anchoredPosition = new Vector2(0f, clampedY);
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
            Color hdrTop, hdrBot;
            string footStyle;
            if (headerStyle == CardHeaderStyle.Green)
            {
                hdrTop = Palette.Hex("#5CE026"); hdrBot = Palette.Hex("#2FB50E"); footStyle = "green";
            }
            else if (headerStyle == CardHeaderStyle.Purple)
            {
                hdrTop = Palette.Hex("#D95EFF"); hdrBot = Palette.Hex("#9E26EB"); footStyle = "purple";
            }
            else
            {
                hdrTop = Palette.Hex("#FFA229"); hdrBot = Palette.Hex("#F2720C"); footStyle = "orange";
            }

            // Outer holder (shows bright green equipped halo cleanly without jagged UI.Outline!)
            var holder = UiKit.CreateRect($"Card_{title}", _gridContent);
            if (equipped)
            {
                var halo = UiKit.CreateImage("EquippedGlow", holder, LudoArtFactory.GetRoundedPanelSprite("inv_eq_glow", Palette.HighlightGreen, Palette.HighlightGreen, Palette.HighlightGreen, 22f, 0f, 0f, default, false), Color.white);
                UiKit.StretchFill(halo.rectTransform, -7f, -7f, -7f, -7f);
            }

            var cardImg = UiKit.CreatePanel("CardBg", holder, "cream", true);
            UiKit.StretchFill(cardImg.rectTransform);
            var btn = cardImg.gameObject.AddComponent<UnityEngine.UI.Button>();
            btn.targetGraphic = cardImg;
            holder.gameObject.AddComponent<UiButtonJuice>();
            if (onClick != null)
                UiKit.BindButton(btn, onClick);

            // Header bar with downward triangle notch (exact ludo.html .inv-card-hdr::after!)
            var hdrSpr = LudoArtFactory.GetTopRoundedPanelSprite($"inv_hdr_{headerStyle}", hdrTop, hdrBot, hdrTop, 14f, 0f);
            var hdr = UiKit.CreateImage("Header", cardImg.transform, hdrSpr, Color.white, false, UnityEngine.UI.Image.Type.Sliced);
            UiKit.SetAnchor(hdr.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0, -6f), new Vector2(-12f, 58f));
            var hTxt = UiKit.CreateText("Name", hdr.transform, title, 25f, Color.white, TextAlignmentOptions.Center, FontStyles.Bold, TextStroke.Small);
            UiKit.StretchFill(hTxt.rectTransform, 6, 6, 2, 4);

            var notch = UiKit.CreateImage("Notch", hdr.transform, LudoArtFactory.GetNotchDownSprite(hdrBot), Color.white);
            UiKit.SetAnchor(notch.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 1f), new Vector2(0f, 2f), new Vector2(30f, 15f));

            // Cream body preview
            var body = UiKit.CreateRect("Body", cardImg.transform);
            UiKit.StretchFill(body, 12f, 12f, 72f, 76f);
            buildBody?.Invoke(body);

            // Bottom Footer Strip
            string actualFootStyle = equipped ? "green" : (owned ? "blue" : footStyle);
            var foot = UiKit.CreatePanel("Footer", cardImg.transform, actualFootStyle, false);
            UiKit.SetAnchor(foot.rectTransform, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 0), new Vector2(0, 8f), new Vector2(-14f, 64f));

            if (equipped)
            {
                var chk = UiKit.CreateImage("Check", foot.transform, LudoArtFactory.GetCheckmarkSprite(), Color.white);
                UiKit.SetAnchor(chk.rectTransform, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(34f, 2f), new Vector2(30f, 30f));
                var fTxt = UiKit.CreateText("FootTxt", foot.transform, "EQUIPPED", 23f, Color.white, TextAlignmentOptions.Left, FontStyles.Bold, TextStroke.Small);
                UiKit.SetAnchor(fTxt.rectTransform, new Vector2(0, 0), new Vector2(1, 1), new Vector2(0.5f, 0.5f), new Vector2(36f, 2f), new Vector2(-78f, -6f));
            }
            else if (owned)
            {
                var fTxt = UiKit.CreateText("FootTxt", foot.transform, "EQUIP", 25f, Color.white, TextAlignmentOptions.Center, FontStyles.Bold, TextStroke.Small);
                UiKit.StretchFill(fTxt.rectTransform, 6, 6, 2, 6);
            }
            else
            {
                // Exact ludo.html locked footer: play icon + golden horizontal progress bar (0/5 ADS)!
                var playIc = UiKit.CreateImage("PlayIc", foot.transform, LudoArtFactory.GetPlayTriangleSprite(), Color.white);
                UiKit.SetAnchor(playIc.rectTransform, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(18f, 2f), new Vector2(26f, 26f));

                var track = UiKit.CreateImage("ProgTrack", foot.transform,
                    LudoArtFactory.GetRoundedPanelSprite("inv_prog_track", Palette.Hex("#381500", 0.55f), Palette.Hex("#2B1000", 0.65f), Color.clear, 12f, 0f, 0f, default, false),
                    Color.white, false, UnityEngine.UI.Image.Type.Sliced);
                UiKit.SetAnchor(track.rectTransform, new Vector2(0, 0.5f), new Vector2(1, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(18f, 2f), new Vector2(-70f, 32f));

                float pct = required > 0 ? Mathf.Clamp01(progress / (float)required) : 0f;
                if (pct > 0.01f)
                {
                    var fill = UiKit.CreateImage("ProgFill", track.transform,
                        LudoArtFactory.GetRoundedPanelSprite("inv_prog_fill", Palette.Hex("#FFE44D"), Palette.Hex("#FFAE00"), Color.clear, 10f, 0f, 0f, default, false),
                        Color.white, false, UnityEngine.UI.Image.Type.Sliced);
                    fill.rectTransform.anchorMin = Vector2.zero;
                    fill.rectTransform.anchorMax = new Vector2(pct, 1f);
                    fill.rectTransform.offsetMin = Vector2.zero;
                    fill.rectTransform.offsetMax = Vector2.zero;
                }

                var pTxt = UiKit.CreateText("ProgTxt", track.transform, $"{progress}/{required} ADS", 19f, Color.white, TextAlignmentOptions.Center, FontStyles.Bold, TextStroke.Small);
                UiKit.StretchFill(pTxt.rectTransform, 4, 4, 0, 2);
            }
        }
    }
}
