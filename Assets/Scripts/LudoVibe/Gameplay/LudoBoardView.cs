using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace LudoVibe
{
    /// <summary>
    /// Interactive 15x15 Ludo gameplay screen with 4 home yards, live completion %, animated hopping tokens,
    /// tumbling 3D dice, spinning turn rings, comic reaction bubbles, particle bursts, and 3 arena themes.
    /// </summary>
    public sealed class LudoBoardView : MonoBehaviour
    {
        private sealed class SeatWidgets
        {
            public CanvasGroup Group;
            public UnityEngine.UI.Image Avatar;
            public RectTransform TurnRing;
            public RectTransform BubbleAnchor;
            public TextMeshProUGUI PctText;
            public TextMeshProUGUI NameText;
        }

        private sealed class TokenWidget
        {
            public RectTransform Root;
            public UnityEngine.UI.Image Halo;
            public UnityEngine.UI.Image SpriteImg;
            public UnityEngine.UI.Button Button;
            public PlayerColor Color;
            public int TokenIndex;
            public bool Selectable;
            public Vector2 BasePos;
        }

        private LudoVibeApp _app;
        private readonly LudoEngine _engine = new LudoEngine();
        private UnityEngine.UI.Image _arenaBg;
        private TextMeshProUGUI _coinText;
        private TextMeshProUGUI _statusPill;
        private UnityEngine.UI.Button _diceBtn;
        private UnityEngine.UI.Image _diceFaceImg;
        private RectTransform _diceRect;
        private RectTransform _tokensLayer;
        private UiParticleBurst _particles;

        private readonly Dictionary<PlayerColor, SeatWidgets> _seats = new Dictionary<PlayerColor, SeatWidgets>();
        private readonly List<TokenWidget> _tokenWidgets = new List<TokenWidget>(16);

        private Coroutine _turnRoutine;
        private bool _dicePulsing;
        private bool _diceTumbling;

        public LudoEngine Engine => _engine;
        public UiParticleBurst Particles => _particles;

        public void Build(LudoVibeApp app, RectTransform parent)
        {
            _app = app;

            // Themeable Radial Arena Background + Tile Pattern
            _arenaBg = UiKit.CreateImage("ArenaBg", parent, null, Color.white);
            UiKit.StretchFill(_arenaBg.rectTransform);
            ApplyTheme(app.State.CurrentArenaTheme);
            UiKit.CreatePatternBackground(parent);

            // Top HUD Bar
            UiKit.CreateTopBar(
                parent,
                showBack: true,
                onBack: () => _app.OpenPauseSettings(),
                onProfileClick: null,
                onCoinClick: () => _app.ShowToast($"Match Pot Prize: {_engine.PotPrize:N0} Coins!"),
                onSettingsClick: () => _app.OpenPauseSettings(),
                out _coinText,
                out _,
                out _);

            // Top Avatars Row (Green TL, Status Pill Center, Yellow TR)
            var topRow = UiKit.CreateRect("TopAvatarsRow", parent);
            UiKit.SetAnchor(topRow, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0f, -138f), new Vector2(-56f, 168f));

            var greenSeat = BuildSeat(topRow, PlayerColor.Green, new Vector2(0, 0.5f), new Vector2(82f, 0f));
            var yellowSeat = BuildSeat(topRow, PlayerColor.Yellow, new Vector2(1, 0.5f), new Vector2(-82f, 0f));

            var pillBg = UiKit.CreatePanel("StatusPill", topRow, "pill", false);
            UiKit.SetAnchor(pillBg.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(540f, 76f));
            _statusPill = UiKit.CreateText("StatusTxt", pillBg.transform, "Your Turn — Tap Dice!", 28f, Palette.TextGold);
            UiKit.StretchFill(_statusPill.rectTransform, 14f, 14f, 4f, 6f);

            // 15x15 Square Ludo Board Stage (centered cleanly)
            var boardOuter = UiKit.CreateImage("BoardOuterFrame", parent, null, Palette.BoardBorder);
            UiKit.SetAnchor(boardOuter.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 34f), new Vector2(1012f, 1012f));

            var boardStage = UiKit.CreateRect("BoardStage", boardOuter.transform);
            UiKit.StretchFill(boardStage, 10f, 10f, 10f, 10f);

            Build15x15Grid(boardStage);
            BuildHomeYards(boardStage, greenSeat, yellowSeat, out var redSeatYard, out var blueSeatYard);

            // Center 4-color Finish Triangles
            var centerFinish = UiKit.CreateImage("CenterFinish", boardStage, LudoArtFactory.GetCenterFinishSprite(), Color.white);
            centerFinish.rectTransform.anchorMin = new Vector2(0.4f, 0.4f);
            centerFinish.rectTransform.anchorMax = new Vector2(0.6f, 0.6f);
            centerFinish.rectTransform.offsetMin = Vector2.zero;
            centerFinish.rectTransform.offsetMax = Vector2.zero;

            // Tokens Layer
            _tokensLayer = UiKit.CreateRect("TokensLayer", boardStage);
            UiKit.StretchFill(_tokensLayer);

            // Pooled Particle Burst Layer
            var pfxRect = UiKit.CreateRect("ParticleFxLayer", boardStage);
            UiKit.StretchFill(pfxRect);
            _particles = pfxRect.gameObject.AddComponent<UiParticleBurst>();
            _particles.Initialize(pfxRect, 56);

            // Bottom Avatars Row (Red BL + Tactile Dice, Blue BR)
            var botRow = UiKit.CreateRect("BottomAvatarsRow", parent);
            UiKit.SetAnchor(botRow, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 0), new Vector2(0f, 224f), new Vector2(-56f, 180f));

            var redSeat = BuildSeat(botRow, PlayerColor.Red, new Vector2(0, 0.5f), new Vector2(82f, 0f));
            var blueSeat = BuildSeat(botRow, PlayerColor.Blue, new Vector2(1, 0.5f), new Vector2(-82f, 0f));

            redSeat.PctText = redSeatYard.pct;
            redSeat.NameText = redSeatYard.name;
            blueSeat.PctText = blueSeatYard.pct;
            blueSeat.NameText = blueSeatYard.name;

            _seats[PlayerColor.Green] = greenSeat;
            _seats[PlayerColor.Yellow] = yellowSeat;
            _seats[PlayerColor.Red] = redSeat;
            _seats[PlayerColor.Blue] = blueSeat;

            // Tactile 3D Dice Button next to Bottom-Left seat (centered-left, big & easy to tap)
            var diceWrap = UiKit.CreatePanel("DiceButton", botRow, "navy", true);
            _diceRect = diceWrap.rectTransform;
            UiKit.SetAnchor(_diceRect, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 0f), new Vector2(158f, 158f));
            _diceBtn = diceWrap.gameObject.AddComponent<UnityEngine.UI.Button>();
            _diceBtn.targetGraphic = diceWrap;
            diceWrap.gameObject.AddComponent<UiButtonJuice>();
            _diceBtn.onClick.AddListener(OnDiceClicked);

            _diceFaceImg = UiKit.CreateImage("DiceFace", diceWrap.transform, LudoArtFactory.GetDiceSprite(app.State.Data.EquippedDice, 6), Color.white);
            UiKit.StretchFill(_diceFaceImg.rectTransform, 16f, 16f, 16f, 16f);

            // Quick Reaction Pill Bar at Bottom
            var reactBar = UiKit.CreatePanel("QuickReactionsBar", parent, "pill", false);
            UiKit.SetAnchor(reactBar.rectTransform, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0f, 84f), new Vector2(860f, 96f));
            var hlg = reactBar.gameObject.AddComponent<UnityEngine.UI.HorizontalLayoutGroup>();
            hlg.spacing = 14f;
            hlg.padding = new RectOffset(18, 18, 12, 12);
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = true;
            hlg.childForceExpandHeight = true;

            string[] quickReactions = { "NICE!", "HAHA!", "COOL!", "GG!", "OOPS!" };
            foreach (string r in quickReactions)
            {
                string captured = r;
                UiKit.CreateGlossyButton($"React_{r}", reactBar.transform, r, "blue", 25f, () => SendHumanReaction(captured));
            }
        }

        private SeatWidgets BuildSeat(RectTransform parent, PlayerColor col, Vector2 anchor, Vector2 pos)
        {
            var seatRt = UiKit.CreateRect($"Seat_{col}", parent);
            UiKit.SetAnchor(seatRt, anchor, anchor, new Vector2(0.5f, 0.5f), pos, new Vector2(160f, 160f));
            var cg = seatRt.gameObject.AddComponent<CanvasGroup>();

            var ring = UiKit.CreateImage("TurnRing", seatRt, LudoArtFactory.GetTurnRingSprite(), Palette.GoldBright);
            UiKit.StretchFill(ring.rectTransform, -14f, -14f, -14f, -14f);
            ring.gameObject.SetActive(false);

            var av = UiKit.CreateImage("Avatar", seatRt, LudoArtFactory.GetAvatarSprite(LudoEngine.SeatAvatars[col], true), Color.white);
            UiKit.StretchFill(av.rectTransform, 6f, 6f, 6f, 6f);

            return new SeatWidgets { Group = cg, Avatar = av, TurnRing = ring.rectTransform, BubbleAnchor = seatRt };
        }

        private void Build15x15Grid(RectTransform boardStage)
        {
            var gridRt = UiKit.CreateRect("Grid15x15", boardStage);
            UiKit.StretchFill(gridRt);
            var glg = gridRt.gameObject.AddComponent<UnityEngine.UI.GridLayoutGroup>();
            glg.constraint = UnityEngine.UI.GridLayoutGroup.Constraint.FixedColumnCount;
            glg.constraintCount = 15;
            glg.cellSize = new Vector2(66.1333f, 66.1333f);
            glg.spacing = Vector2.zero;

            var cellMeta = new Dictionary<(int r, int c), (Color bg, Color? star)>
            {
                [(6, 1)]  = (Palette.GreenMain, Color.white),
                [(1, 8)]  = (Palette.YellowMain, Color.white),
                [(8, 13)] = (Palette.BlueMain, Color.white),
                [(13, 6)] = (Palette.RedMain, Color.white),
                [(2, 6)]  = (Palette.BoardWhite, Palette.NeutralStar),
                [(6, 12)] = (Palette.BoardWhite, Palette.NeutralStar),
                [(12, 8)] = (Palette.BoardWhite, Palette.NeutralStar),
                [(8, 2)]  = (Palette.BoardWhite, Palette.NeutralStar)
            };

            foreach (var kv in LudoEngine.HomeLanes)
            {
                Color laneColor = Palette.PlayerMain(kv.Key);
                foreach (var cell in kv.Value)
                    cellMeta[(cell.x, cell.y)] = (laneColor, null);
            }

            Sprite starSpr = LudoArtFactory.GetStarSprite();
            for (int r = 0; r < 15; r++)
            {
                for (int c = 0; c < 15; c++)
                {
                    var borderBg = UiKit.CreateImage($"C_{r}_{c}", gridRt, null, Palette.BoardCellLine);
                    var fillCol = cellMeta.TryGetValue((r, c), out var info) ? info.bg : Palette.BoardWhite;
                    var inner = UiKit.CreateImage("Fill", borderBg.transform, null, fillCol);
                    UiKit.StretchFill(inner.rectTransform, 1.2f, 1.2f, 1.2f, 1.2f);

                    if (info.star.HasValue)
                    {
                        var st = UiKit.CreateImage("Star", inner.transform, starSpr, info.star.Value);
                        UiKit.StretchFill(st.rectTransform, 8f, 8f, 8f, 8f);
                    }
                }
            }
        }

        private void BuildHomeYards(
            RectTransform boardStage,
            SeatWidgets greenSeat,
            SeatWidgets yellowSeat,
            out (TextMeshProUGUI pct, TextMeshProUGUI name) redRefs,
            out (TextMeshProUGUI pct, TextMeshProUGUI name) blueRefs)
        {
            (TextMeshProUGUI pct, TextMeshProUGUI name) MakeYard(PlayerColor col, Vector2 minA, Vector2 maxA)
            {
                var yard = UiKit.CreateImage($"Yard_{col}", boardStage, null, Palette.BoardBorder);
                yard.rectTransform.anchorMin = minA;
                yard.rectTransform.anchorMax = maxA;
                yard.rectTransform.offsetMin = Vector2.zero;
                yard.rectTransform.offsetMax = Vector2.zero;

                var fill = UiKit.CreateImage("ColorFill", yard.transform, null, Palette.PlayerMain(col));
                UiKit.StretchFill(fill.rectTransform, 3f, 3f, 3f, 3f);

                var pctTxt = UiKit.CreateText("Pct", fill.transform, "0.00%", 26f, Palette.TextLight);
                UiKit.SetAnchor(pctTxt.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0, -6f), new Vector2(-16f, 42f));

                var whiteBox = UiKit.CreatePanel("WhiteBox", fill.transform, "cream", false);
                whiteBox.color = Color.white;
                whiteBox.sprite = LudoArtFactory.GetRoundedPanelSprite("yard_white", Color.white, Palette.Hex("#F2F6FC"), Palette.BoardBorder, 24f, 2f, 0f, default, false);
                UiKit.SetAnchor(whiteBox.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(270f, 270f));

                var dotGrid = whiteBox.gameObject.AddComponent<UnityEngine.UI.GridLayoutGroup>();
                dotGrid.constraint = UnityEngine.UI.GridLayoutGroup.Constraint.FixedColumnCount;
                dotGrid.constraintCount = 2;
                dotGrid.cellSize = new Vector2(88f, 88f);
                dotGrid.spacing = new Vector2(36f, 36f);
                dotGrid.childAlignment = TextAnchor.MiddleCenter;

                Sprite circle = LudoArtFactory.GetCircleSprite();
                for (int i = 0; i < 4; i++)
                {
                    UiKit.CreateImage($"Dot_{i}", whiteBox.transform, circle, Palette.PlayerMain(col));
                }

                var nameTxt = UiKit.CreateText("PlayerName", fill.transform, "—", 24f, Palette.TextLight);
                UiKit.SetAnchor(nameTxt.rectTransform, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 0), new Vector2(0, 6f), new Vector2(-16f, 40f));
                return (pctTxt, nameTxt);
            }

            var g = MakeYard(PlayerColor.Green,  new Vector2(0.0f, 0.6f), new Vector2(0.4f, 1.0f));
            var y = MakeYard(PlayerColor.Yellow, new Vector2(0.6f, 0.6f), new Vector2(1.0f, 1.0f));
            redRefs  = MakeYard(PlayerColor.Red,    new Vector2(0.0f, 0.0f), new Vector2(0.4f, 0.4f));
            blueRefs = MakeYard(PlayerColor.Blue,   new Vector2(0.6f, 0.0f), new Vector2(1.0f, 0.4f));

            greenSeat.PctText = g.pct;
            greenSeat.NameText = g.name;
            yellowSeat.PctText = y.pct;
            yellowSeat.NameText = y.name;
        }

        public void ApplyTheme(ArenaTheme theme)
        {
            if (_arenaBg == null) return;
            var (c, m, e) = Palette.GetArenaGradient(theme);
            _arenaBg.sprite = LudoArtFactory.GetRadialBgSprite($"bg_arena_{theme}", c, m, e);
        }

        public void StartMatch(MatchSetupConfig cfg)
        {
            StopAllCoroutines();
            _turnRoutine = null;
            _diceTumbling = false;

            _engine.StartMatch(cfg, _app.State.Data.PlayerName, _app.State.Data.AvatarIndex);

            foreach (PlayerColor col in System.Enum.GetValues(typeof(PlayerColor)))
            {
                var p = _engine.FindPlayer(col);
                var seat = _seats[col];
                seat.Group.alpha = p != null ? 1f : 0.28f;
                seat.Avatar.sprite = LudoArtFactory.GetAvatarSprite(p != null ? p.AvatarIndex : LudoEngine.SeatAvatars[col], true);
                seat.NameText.text = p != null ? p.Name : "—";
                seat.PctText.text = "0.00%";
            }

            RebuildTokenWidgets();
            RefreshVisuals();
            ScheduleBotIfNeeded();
        }

        public void RestartMatch()
        {
            if (_engine.LastConfig != null) StartMatch(_engine.LastConfig);
        }

        public void StopMatch()
        {
            StopAllCoroutines();
            _turnRoutine = null;
            _diceTumbling = false;
            _dicePulsing = false;
            _engine.Stop();
        }

        private void RebuildTokenWidgets()
        {
            for (int i = _tokensLayer.childCount - 1; i >= 0; i--)
                Destroy(_tokensLayer.GetChild(i).gameObject);
            _tokenWidgets.Clear();

            string skinId = _app.State.Data.EquippedToken;
            Sprite circle = LudoArtFactory.GetCircleSprite();

            foreach (var p in _engine.Players)
            {
                for (int ti = 0; ti < 4; ti++)
                {
                    int capturedTi = ti;
                    PlayerColor capturedCol = p.Color;

                    var root = UiKit.CreateRect($"Tok_{p.Color}_{ti}", _tokensLayer);
                    root.anchorMin = new Vector2(0.5f, 0.5f);
                    root.anchorMax = new Vector2(0.5f, 0.5f);
                    root.sizeDelta = new Vector2(72f, 72f);

                    var halo = UiKit.CreateImage("Halo", root, circle, new Color(Palette.GoldBright.r, Palette.GoldBright.g, Palette.GoldBright.b, 0.45f));
                    UiKit.StretchFill(halo.rectTransform, -10f, -10f, -10f, -10f);
                    halo.gameObject.SetActive(false);

                    var img = UiKit.CreateImage("Sprite", root, LudoArtFactory.GetTokenSprite(skinId, p.Color), Color.white, true);
                    UiKit.StretchFill(img.rectTransform);
                    img.preserveAspect = true;

                    var btn = root.gameObject.AddComponent<UnityEngine.UI.Button>();
                    btn.targetGraphic = img;
                    btn.transition = UnityEngine.UI.Selectable.Transition.None;
                    btn.onClick.AddListener(() => OnTokenClicked(capturedCol, capturedTi));

                    _tokenWidgets.Add(new TokenWidget
                    {
                        Root = root,
                        Halo = halo,
                        SpriteImg = img,
                        Button = btn,
                        Color = p.Color,
                        TokenIndex = ti
                    });
                }
            }
        }

        public void RefreshVisuals()
        {
            if (_coinText != null && _app != null)
                _coinText.text = _app.State.Data.Coins.ToString("N0");

            if (!_engine.IsActive) return;

            string tokenSkin = _app.State.Data.EquippedToken;
            string diceSkin = _app.State.Data.EquippedDice;
            var cur = _engine.CurrentPlayer;

            foreach (var kv in _seats)
            {
                bool activeTurn = cur != null && kv.Key == cur.Color;
                kv.Value.TurnRing.gameObject.SetActive(activeTurn);
                kv.Value.Avatar.rectTransform.localScale = activeTurn ? Vector3.one * 1.1f : Vector3.one;
            }

            if (!_diceTumbling)
                _diceFaceImg.sprite = LudoArtFactory.GetDiceSprite(diceSkin, _engine.DiceValue);

            _dicePulsing = _engine.Phase == LudoPhase.Roll && cur != null && !cur.IsBot;
            _diceBtn.interactable = _dicePulsing;

            if (cur != null)
            {
                _statusPill.text = _engine.Phase switch
                {
                    LudoPhase.Roll      => cur.IsBot ? $"{cur.Name} rolling..." : $"{cur.Name}: Tap Dice!",
                    LudoPhase.PickToken => cur.IsBot ? $"{cur.Name} rolled {_engine.DiceValue}" : $"Rolled {_engine.DiceValue} — Tap a Token!",
                    _                   => $"{cur.Name} moving {_engine.DiceValue}..."
                };
            }

            // Compute token stacking groups
            var eligible = (_engine.Phase == LudoPhase.PickToken && cur != null && !cur.IsBot)
                ? _engine.GetEligibleTokens(cur, _engine.DiceValue)
                : new List<int>();

            var groups = new Dictionary<string, List<(TokenWidget w, Vector2 rc, int prog)>>();
            foreach (var tw in _tokenWidgets)
            {
                var p = _engine.FindPlayer(tw.Color);
                if (p == null) continue;
                int prog = p.Tokens[tw.TokenIndex];
                Vector2 rc = LudoEngine.GetTokenGridCoord(tw.Color, prog, tw.TokenIndex);
                string key = prog == -1 ? $"y_{tw.Color}_{tw.TokenIndex}" : $"{Mathf.RoundToInt(rc.x * 10)}_{Mathf.RoundToInt(rc.y * 10)}";
                if (!groups.TryGetValue(key, out var list)) groups[key] = list = new List<(TokenWidget, Vector2, int)>();
                list.Add((tw, rc, prog));
            }

            float boardSize = _tokensLayer.rect.width > 10f ? _tokensLayer.rect.width : 992f;
            float halfBoard = boardSize * 0.5f;

            foreach (var list in groups.Values)
            {
                int n = list.Count;
                for (int idx = 0; idx < n; idx++)
                {
                    var (tw, rc, prog) = list[idx];
                    float ox = 0f, oy = 0f, scale = 1f;
                    if (n > 1)
                    {
                        scale = n == 2 ? 0.84f : 0.74f;
                        float ang = (idx / (float)n) * Mathf.PI * 2f;
                        ox = Mathf.Cos(ang) * 0.18f;
                        oy = Mathf.Sin(ang) * 0.16f;
                    }

                    float normX = (rc.y + ox) / 15f;
                    float normY = 1f - (rc.x + oy) / 15f;
                    Vector2 pos = new Vector2(normX * boardSize - halfBoard, normY * boardSize - halfBoard);

                    tw.BasePos = pos;
                    tw.Root.anchoredPosition = pos;
                    tw.Root.sizeDelta = prog == -1 ? new Vector2(86f, 86f) : new Vector2(74f, 74f);
                    tw.Root.localScale = Vector3.one * scale;
                    tw.SpriteImg.sprite = LudoArtFactory.GetTokenSprite(tokenSkin, tw.Color);
                    tw.SpriteImg.color = Color.white;

                    bool canPick = cur != null && tw.Color == cur.Color && eligible.Contains(tw.TokenIndex);
                    tw.Selectable = canPick;
                    tw.Halo.gameObject.SetActive(canPick);
                    tw.Button.interactable = canPick;
                    if (canPick) tw.Root.SetAsLastSibling();
                }
            }

            // Update live completion % on all 4 home yards
            foreach (var kv in _seats)
            {
                var p = _engine.FindPlayer(kv.Key);
                if (p == null) { kv.Value.PctText.text = "0.00%"; continue; }
                float pct = p.CompletionPercent;
                kv.Value.PctText.text = pct <= 0.001f ? "0.00%" : (pct >= 99.95f ? "100%" : $"{pct:0.0}%");
            }
        }

        private void OnDiceClicked()
        {
            var cur = _engine.CurrentPlayer;
            if (!_engine.IsActive || _engine.Phase != LudoPhase.Roll || cur == null || cur.IsBot) return;
            TriggerRoll(null);
        }

        public void TriggerHumanRoll(int? forcedValue = null)
        {
            if (!_engine.IsActive || _engine.Phase != LudoPhase.Roll) return;
            TriggerRoll(forcedValue);
        }

        private void TriggerRoll(int? forcedValue)
        {
            if (_turnRoutine != null) StopCoroutine(_turnRoutine);
            _turnRoutine = StartCoroutine(RollDiceRoutine(forcedValue));
        }

        private IEnumerator RollDiceRoutine(int? forcedValue)
        {
            _engine.Phase = LudoPhase.Animating;
            _dicePulsing = false;
            _diceTumbling = true;
            _diceBtn.interactable = false;
            SfxManager.Instance?.Play(SfxId.Dice);

            string diceSkin = _app.State.Data.EquippedDice;
            for (int i = 0; i < 6; i++)
            {
                _diceFaceImg.sprite = LudoArtFactory.GetDiceSprite(diceSkin, Random.Range(1, 7));
                _diceFaceImg.rectTransform.localRotation = Quaternion.Euler(0f, 0f, i * 60f);
                _diceFaceImg.rectTransform.localScale = Vector3.one * (i % 2 == 0 ? 1.12f : 0.92f);
                yield return new WaitForSeconds(0.06f);
            }

            _diceFaceImg.rectTransform.localRotation = Quaternion.identity;
            _diceFaceImg.rectTransform.localScale = Vector3.one;
            _diceTumbling = false;

            int rolled = _engine.RollDice(forcedValue);
            _diceFaceImg.sprite = LudoArtFactory.GetDiceSprite(diceSkin, rolled);
            StartCoroutine(Ease.ScalePop(_diceRect, Vector3.one, 1.18f, 0.16f, false));

            var cur = _engine.CurrentPlayer;
            if (_engine.CheckThreeSixesAndReset())
            {
                _app.ShowToast($"{cur.Name} rolled three 6s — Turn skipped!");
                RefreshVisuals();
                yield return new WaitForSeconds(0.8f);
                AdvanceToNextTurn();
                yield break;
            }

            var eligible = _engine.GetEligibleTokens(cur, rolled);
            if (eligible.Count == 0)
            {
                RefreshVisuals();
                yield return new WaitForSeconds(0.65f);
                AdvanceToNextTurn();
                yield break;
            }

            _engine.Phase = LudoPhase.PickToken;
            RefreshVisuals();

            if (cur.IsBot)
            {
                yield return new WaitForSeconds(0.42f);
                int pick = _engine.ChooseBotToken(cur, eligible, rolled);
                yield return MoveTokenRoutine(cur, pick);
            }
            else if (eligible.Count == 1)
            {
                yield return new WaitForSeconds(0.32f);
                if (_engine.Phase == LudoPhase.PickToken && _engine.CurrentPlayer == cur)
                    yield return MoveTokenRoutine(cur, eligible[0]);
            }
        }

        private void OnTokenClicked(PlayerColor col, int tokenIndex)
        {
            if (!_engine.IsActive || _engine.Phase != LudoPhase.PickToken) return;
            var cur = _engine.CurrentPlayer;
            if (cur == null || cur.IsBot || cur.Color != col) return;
            if (!_engine.GetEligibleTokens(cur, _engine.DiceValue).Contains(tokenIndex)) return;

            if (_turnRoutine != null) StopCoroutine(_turnRoutine);
            _turnRoutine = StartCoroutine(MoveTokenRoutine(cur, tokenIndex));
        }

        private IEnumerator MoveTokenRoutine(LudoPlayerState player, int tokenIndex)
        {
            _engine.Phase = LudoPhase.Animating;
            int startProg = player.Tokens[tokenIndex];
            int steps = startProg == -1 ? 1 : _engine.DiceValue;

            TokenWidget tw = _tokenWidgets.Find(w => w.Color == player.Color && w.TokenIndex == tokenIndex);

            for (int s = 0; s < steps; s++)
            {
                if (!_engine.IsActive) yield break;
                _engine.StepTokenOnce(player, tokenIndex);
                SfxManager.Instance?.Play(SfxId.Step);
                RefreshVisuals();

                if (tw != null)
                {
                    Vector2 target = tw.BasePos;
                    yield return Ease.Tween(0.13f, u =>
                    {
                        if (tw.Root != null)
                        {
                            float arc = Mathf.Sin(u * Mathf.PI) * 26f;
                            tw.Root.anchoredPosition = target + new Vector2(0f, arc);
                        }
                    }, Ease.Linear, false);
                }
                else
                {
                    yield return new WaitForSeconds(0.13f);
                }
            }

            var res = _engine.ResolveLanding(player, tokenIndex);
            RefreshVisuals();

            if (res.FinishedToken)
            {
                SfxManager.Instance?.Play(SfxId.Safe);
                _particles.EmitNormalized(res.BoardNormalizedPos, Palette.GoldBright, 36);
                _app.FlashAccent(Palette.GoldBright);
            }
            else if (res.LandedSafe)
            {
                SfxManager.Instance?.Play(SfxId.Safe);
            }

            if (res.CapturedOpponent)
            {
                SfxManager.Instance?.Play(SfxId.Capture);
                _particles.EmitNormalized(res.BoardNormalizedPos, Palette.PlayerMain(player.Color), 36);
                ShowReactionBubble(player.Color, "BOOM!");
                _app.ShowToast($"{player.Name} captured an opponent! Bonus Roll!");
                RefreshVisuals();
            }

            if (res.WonMatch)
            {
                yield return new WaitForSeconds(0.45f);
                var ranks = _engine.BuildFinalRankings(player);
                int humanPrize = ranks[0].IsHuman ? _engine.PotPrize : 0;
                _app.OnMatchFinished(GameMode.VsComputer, ranks, humanPrize);
                yield break;
            }

            if (res.BonusTurn)
            {
                _engine.Phase = LudoPhase.Roll;
                RefreshVisuals();
                ScheduleBotIfNeeded();
            }
            else
            {
                yield return new WaitForSeconds(0.32f);
                AdvanceToNextTurn();
            }
        }

        private void AdvanceToNextTurn()
        {
            if (!_engine.IsActive) return;
            _engine.AdvanceTurn();
            RefreshVisuals();
            ScheduleBotIfNeeded();
        }

        private void ScheduleBotIfNeeded()
        {
            var cur = _engine.CurrentPlayer;
            if (_engine.IsActive && cur != null && cur.IsBot && _engine.Phase == LudoPhase.Roll)
            {
                if (Random.value < 0.16f)
                {
                    string[] botTags = { "GG!", "NICE!", "BOT!" };
                    ShowReactionBubble(cur.Color, botTags[Random.Range(0, botTags.Length)]);
                }
                if (_turnRoutine != null) StopCoroutine(_turnRoutine);
                _turnRoutine = StartCoroutine(BotDelayRoll(cur));
            }
        }

        private IEnumerator BotDelayRoll(LudoPlayerState bot)
        {
            yield return new WaitForSeconds(0.62f);
            if (_engine.IsActive && _engine.CurrentPlayer == bot && _engine.Phase == LudoPhase.Roll)
                TriggerRoll(null);
        }

        public void SendHumanReaction(string text)
        {
            var human = _engine.Players.Find(p => p.IsHuman) ?? _engine.CurrentPlayer;
            if (human != null) ShowReactionBubble(human.Color, text);
        }

        public void ShowReactionBubble(PlayerColor color, string text)
        {
            if (!_seats.TryGetValue(color, out var seat) || seat.BubbleAnchor == null) return;
            StartCoroutine(ReactionBubbleRoutine(seat.BubbleAnchor, color == PlayerColor.Yellow || color == PlayerColor.Blue, text));
        }

        private IEnumerator ReactionBubbleRoutine(RectTransform anchor, bool rightSide, string text)
        {
            var bubble = UiKit.CreatePanel("ReactionBubble", anchor, "cream", false);
            var rt = bubble.rectTransform;
            Vector2 startPos = new Vector2(rightSide ? -136f : 136f, 24f);
            UiKit.SetAnchor(rt, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), startPos, new Vector2(156f, 62f));
            var txt = UiKit.CreateText("Txt", rt, text, 26f, Palette.WarmBrownText, TextAlignmentOptions.Center, FontStyles.Bold, false);
            UiKit.StretchFill(txt.rectTransform, 6, 6, 4, 6);
            var cg = bubble.gameObject.AddComponent<CanvasGroup>();

            yield return Ease.Tween(0.22f, u =>
            {
                if (rt != null) rt.localScale = Vector3.one * u;
            }, Ease.OutBack, true);

            yield return new WaitForSecondsRealtime(1.35f);

            yield return Ease.Tween(0.28f, u =>
            {
                if (cg != null) cg.alpha = 1f - u;
                if (rt != null) rt.anchoredPosition = startPos + new Vector2(0f, u * 26f);
            }, Ease.OutCubic, true);

            if (bubble != null) Destroy(bubble.gameObject);
        }

        private void Update()
        {
            float t = Time.unscaledTime;
            foreach (var kv in _seats)
            {
                if (kv.Value.TurnRing.gameObject.activeSelf)
                    kv.Value.TurnRing.Rotate(0f, 0f, -85f * Time.unscaledDeltaTime);
            }

            if (_dicePulsing && _diceRect != null)
            {
                float s = 1f + Mathf.Sin(t * 5.2f) * 0.065f;
                _diceRect.localScale = Vector3.one * s;
            }
            else if (!_diceTumbling && _diceRect != null)
            {
                _diceRect.localScale = Vector3.Lerp(_diceRect.localScale, Vector3.one, Time.unscaledDeltaTime * 10f);
            }

            for (int i = 0; i < _tokenWidgets.Count; i++)
            {
                var tw = _tokenWidgets[i];
                if (!tw.Selectable || tw.Root == null) continue;
                float bounce = Mathf.Abs(Mathf.Sin(t * 6.5f)) * 14f;
                tw.Root.anchoredPosition = tw.BasePos + new Vector2(0f, bounce);
                tw.Halo.rectTransform.localScale = Vector3.one * (1f + Mathf.Sin(t * 7f) * 0.14f);
            }
        }
    }
}
