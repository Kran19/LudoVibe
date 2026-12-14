using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace LudoVibe
{
    /// <summary>
    /// Interactive 15x15 Ludo gameplay screen matching ludo.html 1:1: rounded board frame, pure 4-triangle center finish,
    /// 4 home yards with live completion %, tactile 3D dice button right beside bottom-left Red avatar,
    /// animated hopping tokens, spinning turn rings, cartoon emoji reaction bar & comic speech bubbles, and 3 arena themes.
    /// </summary>
    public sealed class LudoBoardView : MonoBehaviour
    {
        [System.Serializable]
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
            public bool IsAnimating;
            public Vector2 BasePos;
            public float TargetScale = 1f;
            public Vector2 TargetSize = new Vector2(74f, 74f);
        }

        private LudoVibeApp _app;
        private readonly LudoEngine _engine = new LudoEngine();

        [SerializeField] private UnityEngine.UI.Image _arenaBg;
        [SerializeField] private TopBarRefs _topBar;
        [SerializeField] private TextMeshProUGUI _statusPill;
        [SerializeField] private UnityEngine.UI.Image _diceWrapImg;
        [SerializeField] private UnityEngine.UI.Button _diceBtn;
        [SerializeField] private UnityEngine.UI.Image _diceFaceImg;
        [SerializeField] private RectTransform _diceRect;
        [SerializeField] private RectTransform _tokensLayer;
        [SerializeField] private RectTransform _pfxHost;
        [SerializeField] private UiParticleBurst _particles;
        [SerializeField] private SeatWidgets _seatGreen;
        [SerializeField] private SeatWidgets _seatYellow;
        [SerializeField] private SeatWidgets _seatRed;
        [SerializeField] private SeatWidgets _seatBlue;
        [SerializeField] private UnityEngine.UI.Button[] _emojiButtons = new UnityEngine.UI.Button[5];

        private readonly Dictionary<PlayerColor, SeatWidgets> _seats = new Dictionary<PlayerColor, SeatWidgets>();
        private readonly List<TokenWidget> _tokenWidgets = new List<TokenWidget>(16);
        private readonly GameCommandValidator _validator = new GameCommandValidator();
        private readonly TurnTimerManager _turnTimer = new TurnTimerManager();
        private readonly MatchReplayRecorder _replay = new MatchReplayRecorder();
        private readonly List<GameObject> _activeBubbles = new List<GameObject>(8);
        private readonly List<UnityEngine.UI.Image> _destHighlights = new List<UnityEngine.UI.Image>(4);

        private Coroutine _turnRoutine;
        private bool _isAnimating;
        private PlayerColor? _animatingActorColor;
        private bool _dicePulsing;
        private bool _diceTumbling;
        private int _lastWarnSec = -1;

        private bool _isOnlineMatch;
        private NetworkMatchManager _onlineNet;
        private PlayerColor _onlineLocalColor;
        private readonly Queue<AuthoritativePacket> _onlineQueue = new Queue<AuthoritativePacket>(16);
        private bool _onlineQueueBusy;

        public LudoEngine Engine => _isOnlineMatch && _onlineNet != null ? _onlineNet.LocalMirror : _engine;
        public bool IsOnlineMatch => _isOnlineMatch;
        public UiParticleBurst Particles => _particles;
        public TurnTimerManager TurnTimer => _turnTimer;
        public MatchReplayRecorder Replay => _replay;

        public bool CanAcceptRollInput =>
            _app != null && _app.RunState == GameRunState.Playing && _app.Modals.ActiveModal == ModalId.None &&
            !_isAnimating && !_diceTumbling && !_onlineQueueBusy && Engine.IsActive && Engine.Phase == LudoPhase.Roll &&
            Engine.CurrentPlayer != null && !Engine.CurrentPlayer.IsBot &&
            (!_isOnlineMatch || (_onlineNet != null && _onlineNet.HasSyncedSnapshot && !_onlineNet.IsReconnecting && !_onlineNet.IsAborted && Engine.CurrentPlayer.Color == _onlineLocalColor));

        public bool CanAcceptTokenInput =>
            _app != null && _app.RunState == GameRunState.Playing && _app.Modals.ActiveModal == ModalId.None &&
            !_isAnimating && !_diceTumbling && !_onlineQueueBusy && Engine.IsActive && Engine.Phase == LudoPhase.PickToken &&
            Engine.CurrentPlayer != null && !Engine.CurrentPlayer.IsBot &&
            (!_isOnlineMatch || (_onlineNet != null && _onlineNet.HasSyncedSnapshot && !_onlineNet.IsReconnecting && !_onlineNet.IsAborted && Engine.CurrentPlayer.Color == _onlineLocalColor));

        public void Build(RectTransform parent)
        {
            _arenaBg = UiKit.CreateImage("ArenaBg", parent, null, Color.white);
            UiKit.StretchFill(_arenaBg.rectTransform);
            ApplyTheme(ArenaTheme.RoyalBlue);
            UiKit.CreatePatternBackground(parent);

            _topBar = UiKit.CreateTopBar(parent, showBack: true, showSettings: true);

            // Top Avatars Row (Green TL, Status Pill Center, Yellow TR)
            var topRow = UiKit.CreateRect("TopAvatarsRow", parent);
            UiKit.SetAnchor(topRow, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0f, -152f), new Vector2(-56f, 168f));

            _seatGreen = BuildSeat(topRow, PlayerColor.Green, new Vector2(0, 0.5f), new Vector2(82f, 0f));
            _seatYellow = BuildSeat(topRow, PlayerColor.Yellow, new Vector2(1, 0.5f), new Vector2(-82f, 0f));

            var pillBg = UiKit.CreatePanel("StatusPill", topRow, "coin_pill", false);
            UiKit.SetAnchor(pillBg.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(548f, 74f));
            _statusPill = UiKit.CreateText("StatusTxt", pillBg.transform, "Your Turn — Tap Dice!", 28f, Palette.Hex("#FFE878"), TextAlignmentOptions.Center, FontStyles.Bold, TextStroke.Small);
            UiKit.StretchFill(_statusPill.rectTransform, 16f, 16f, 4f, 6f);

            // Rounded 15x15 Square Ludo Board Stage (exact border-radius: 16px)
            var boardOuter = UiKit.CreateImage("BoardOuterFrame", parent,
                LudoArtFactory.GetRoundedPanelSprite("ludo_board_frame", Palette.BoardBorder, Palette.BoardBorder, new Color(1f, 1f, 1f, 0.22f), 26f, 3f, 0f, default, false),
                Color.white, false, UnityEngine.UI.Image.Type.Sliced);
            UiKit.SetAnchor(boardOuter.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 32f), new Vector2(1012f, 1012f));

            // Rounded Clip Mask for crisp rounded corners on the 4 corner yards
            var boardClip = UiKit.CreateImage("BoardStage", boardOuter.transform, LudoArtFactory.GetRoundedMaskSprite(22f), Color.white, false, UnityEngine.UI.Image.Type.Sliced);
            UiKit.StretchFill(boardClip.rectTransform, 10f, 10f, 10f, 10f);
            var mask = boardClip.gameObject.AddComponent<UnityEngine.UI.Mask>();
            mask.showMaskGraphic = true;
            RectTransform boardStage = boardClip.rectTransform;

            Build15x15Grid(boardStage);
            BuildHomeYards(boardStage, _seatGreen, _seatYellow, out var redSeatYard, out var blueSeatYard);

            // Pure 4-color Finish Triangles (no extra center circle, exact ludo.html)
            var centerFinish = UiKit.CreateImage("CenterFinish", boardStage, LudoArtFactory.GetCenterFinishSprite(), Color.white);
            centerFinish.rectTransform.anchorMin = new Vector2(0.4f, 0.4f);
            centerFinish.rectTransform.anchorMax = new Vector2(0.6f, 0.6f);
            centerFinish.rectTransform.offsetMin = Vector2.zero;
            centerFinish.rectTransform.offsetMax = Vector2.zero;

            // Tokens Layer (sits OUTSIDE clip mask so bouncing top-edge tokens never clip!)
            _tokensLayer = UiKit.CreateRect("TokensLayer", boardOuter.transform);
            UiKit.StretchFill(_tokensLayer, 10f, 10f, 10f, 10f);

            _pfxHost = UiKit.CreateRect("ParticleFxLayer", boardOuter.transform);
            UiKit.StretchFill(_pfxHost, 10f, 10f, 10f, 10f);
            _particles = _pfxHost.gameObject.AddComponent<UiParticleBurst>();

            // Bottom Avatars Row: Red BL + Tactile Dice IMMEDIATELY TO ITS RIGHT (exact ludo.html .player-seat!), Blue BR
            var botRow = UiKit.CreateRect("BottomAvatarsRow", parent);
            UiKit.SetAnchor(botRow, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 0), new Vector2(0f, 220f), new Vector2(-56f, 176f));

            _seatRed = BuildSeat(botRow, PlayerColor.Red, new Vector2(0, 0.5f), new Vector2(82f, 0f));
            _seatBlue = BuildSeat(botRow, PlayerColor.Blue, new Vector2(1, 0.5f), new Vector2(-82f, 0f));

            _seatRed.PctText = redSeatYard.pct;
            _seatRed.NameText = redSeatYard.name;
            _seatBlue.PctText = blueSeatYard.pct;
            _seatBlue.NameText = blueSeatYard.name;

            _seatGreen.NameText.text = "BOT GREEN";
            _seatYellow.NameText.text = "BOT YELLOW";
            _seatRed.NameText.text = "SUPER PLAYER";
            _seatBlue.NameText.text = "BOT BLUE";

            // Tactile 3D Dice Button right next to bottom-left Red avatar (exact ludo.html!)
            _diceWrapImg = UiKit.CreatePanel("DiceButton", botRow, "dice_slot_ready", true);
            _diceRect = _diceWrapImg.rectTransform;
            UiKit.SetAnchor(_diceRect, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(262f, 0f), new Vector2(148f, 148f));
            _diceBtn = _diceWrapImg.gameObject.AddComponent<UnityEngine.UI.Button>();
            _diceBtn.targetGraphic = _diceWrapImg;
            _diceWrapImg.gameObject.AddComponent<UiButtonJuice>();

            _diceFaceImg = UiKit.CreateImage("DiceFace", _diceWrapImg.transform, LudoArtFactory.GetDiceSprite("white", 6), Color.white);
            UiKit.StretchFill(_diceFaceImg.rectTransform, 14f, 14f, 14f, 14f);

            // Quick Cartoon Emoji Reaction Pill Bar at Bottom (exact 5 emojis from ludo.html)
            var reactBar = UiKit.CreateImage("QuickReactionsBar", parent,
                LudoArtFactory.GetRoundedPanelSprite("quick_pill_bg", Palette.Hex("#051028", 0.66f), Palette.Hex("#040D20", 0.72f), new Color(1f, 1f, 1f, 0.22f), 22f, 2f, 0f, default, false),
                Color.white, false, UnityEngine.UI.Image.Type.Sliced);
            UiKit.SetAnchor(reactBar.rectTransform, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0f, 76f), new Vector2(570f, 106f));
            var hlg = reactBar.gameObject.AddComponent<UnityEngine.UI.HorizontalLayoutGroup>();
            hlg.spacing = 18f;
            hlg.padding = new RectOffset(24, 24, 12, 12);
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = true;
            hlg.childForceExpandHeight = true;

            _emojiButtons = new UnityEngine.UI.Button[5];
            for (int i = 0; i < 5; i++)
            {
                var emoImg = UiKit.CreateImage($"Emoji_{i}", reactBar.transform, LudoArtFactory.GetEmojiSprite(i), Color.white, true);
                emoImg.preserveAspect = true;
                var eb = emoImg.gameObject.AddComponent<UnityEngine.UI.Button>();
                eb.targetGraphic = emoImg;
                emoImg.gameObject.AddComponent<UiButtonJuice>();
                _emojiButtons[i] = eb;
            }
        }

        public void BindRuntime(LudoVibeApp app)
        {
            _app = app;

            _seats.Clear();
            if (_seatGreen != null)  _seats[PlayerColor.Green]  = _seatGreen;
            if (_seatYellow != null) _seats[PlayerColor.Yellow] = _seatYellow;
            if (_seatRed != null)    _seats[PlayerColor.Red]    = _seatRed;
            if (_seatBlue != null)   _seats[PlayerColor.Blue]   = _seatBlue;

            if (_particles != null && _particles.PoolSize == 0 && _pfxHost != null)
                _particles.Initialize(_pfxHost, 56);

            ApplyTheme(_app.State.CurrentArenaTheme);

            UiKit.BindTopBar(
                _topBar,
                onBack: () => _app.OpenPauseSettings(),
                onProfileClick: null,
                onCoinClick: () => _app.ShowToast(_isOnlineMatch
                    ? "Friendly Online Match: no coins won or lost."
                    : (Engine.LastConfig != null && Engine.LastConfig.IsPractice
                        ? "Practice match: no coins won or lost."
                        : $"Pot Prize: {Engine.PotPrize:N0} Coins!")),
                onSettingsClick: () => _app.OpenPauseSettings());

            if (_diceBtn != null)
            {
                _diceBtn.onClick.RemoveAllListeners();
                _diceBtn.onClick.AddListener(OnDiceClicked);
            }

            // Disable UiButtonJuice on DiceButton at runtime so it never fights dice pulse/shuffle scale
            if (_diceWrapImg != null)
            {
                var juice = _diceWrapImg.GetComponent<UiButtonJuice>();
                if (juice != null) juice.enabled = false;
            }

            _turnTimer.OnTurnExpired -= OnHumanTurnTimedOut;
            _turnTimer.OnTurnExpired += OnHumanTurnTimedOut;

            if (_emojiButtons != null)
            {
                for (int i = 0; i < _emojiButtons.Length; i++)
                {
                    int capturedIdx = i;
                    UiKit.BindButton(_emojiButtons[i], () => SendHumanEmoji(capturedIdx));
                }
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
                [(6, 1)]  = (Palette.Hex("#039E1A"), Color.white),
                [(1, 8)]  = (Palette.Hex("#FFB400"), Color.white),
                [(8, 13)] = (Palette.Hex("#1189F5"), Color.white),
                [(13, 6)] = (Palette.Hex("#E00C0C"), Color.white),
                [(2, 6)]  = (Palette.BoardWhite, Palette.NeutralStar),
                [(6, 12)] = (Palette.BoardWhite, Palette.NeutralStar),
                [(12, 8)] = (Palette.BoardWhite, Palette.NeutralStar),
                [(8, 2)]  = (Palette.BoardWhite, Palette.NeutralStar)
            };

            foreach (var kv in LudoEngine.HomeLanes)
            {
                Color laneColor = kv.Key switch
                {
                    PlayerColor.Green  => Palette.Hex("#039E1A"),
                    PlayerColor.Yellow => Palette.Hex("#FFB400"),
                    PlayerColor.Blue   => Palette.Hex("#1189F5"),
                    _                  => Palette.Hex("#E00C0C")
                };
                foreach (var cell in kv.Value)
                    cellMeta[(cell.x, cell.y)] = (laneColor, null);
            }

            Sprite starSpr = LudoArtFactory.GetStarSprite();
            for (int r = 0; r < 15; r++)
            {
                for (int c = 0; c < 15; c++)
                {
                    var borderBg = UiKit.CreateImage($"C_{r}_{c}", gridRt, null, Palette.Hex("#121C30", 0.45f));
                    var fillCol = cellMeta.TryGetValue((r, c), out var info) ? info.bg : Palette.BoardWhite;
                    var inner = UiKit.CreateImage("Fill", borderBg.transform, null, fillCol);
                    UiKit.StretchFill(inner.rectTransform, 1.1f, 1.1f, 1.1f, 1.1f);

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
            (TextMeshProUGUI pct, TextMeshProUGUI name) MakeYard(PlayerColor col, Color yardHex, Vector2 minA, Vector2 maxA)
            {
                var yard = UiKit.CreateImage($"Yard_{col}", boardStage, null, Palette.Hex("#121212"));
                yard.rectTransform.anchorMin = minA;
                yard.rectTransform.anchorMax = maxA;
                yard.rectTransform.offsetMin = Vector2.zero;
                yard.rectTransform.offsetMax = Vector2.zero;

                var fill = UiKit.CreateImage("ColorFill", yard.transform, null, yardHex);
                UiKit.StretchFill(fill.rectTransform, 3f, 3f, 3f, 3f);

                var pctTxt = UiKit.CreateText("Pct", fill.transform, "0.00%", 28f, Palette.TextLight, TextAlignmentOptions.Center, FontStyles.Bold, TextStroke.Small);
                UiKit.SetAnchor(pctTxt.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0, -6f), new Vector2(-16f, 44f));

                var whiteBox = UiKit.CreateImage("WhiteBox", fill.transform,
                    LudoArtFactory.GetRoundedPanelSprite("yard_white_v2", Color.white, Palette.Hex("#F6F9FE"), Color.clear, 26f, 0f, 0f, default, false),
                    Color.white, false, UnityEngine.UI.Image.Type.Sliced);
                UiKit.SetAnchor(whiteBox.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -2f), new Vector2(268f, 268f));

                var dotGrid = whiteBox.gameObject.AddComponent<UnityEngine.UI.GridLayoutGroup>();
                dotGrid.constraint = UnityEngine.UI.GridLayoutGroup.Constraint.FixedColumnCount;
                dotGrid.constraintCount = 2;
                dotGrid.cellSize = new Vector2(88f, 88f);
                dotGrid.spacing = new Vector2(36f, 36f);
                dotGrid.childAlignment = TextAnchor.MiddleCenter;

                Sprite circle = LudoArtFactory.GetCircleSprite();
                for (int i = 0; i < 4; i++)
                    UiKit.CreateImage($"Dot_{i}", whiteBox.transform, circle, yardHex);

                var nameTxt = UiKit.CreateText("PlayerName", fill.transform, "—", 25f, Palette.TextLight, TextAlignmentOptions.Center, FontStyles.Bold, TextStroke.Small);
                UiKit.SetAnchor(nameTxt.rectTransform, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 0), new Vector2(0, 6f), new Vector2(-16f, 40f));
                return (pctTxt, nameTxt);
            }

            var g = MakeYard(PlayerColor.Green,  Palette.Hex("#039E1A"), new Vector2(0.0f, 0.6f), new Vector2(0.4f, 1.0f));
            var y = MakeYard(PlayerColor.Yellow, Palette.Hex("#FFB400"), new Vector2(0.6f, 0.6f), new Vector2(1.0f, 1.0f));
            redRefs  = MakeYard(PlayerColor.Red, Palette.Hex("#E00C0C"), new Vector2(0.0f, 0.0f), new Vector2(0.4f, 0.4f));
            blueRefs = MakeYard(PlayerColor.Blue, Palette.Hex("#1189F5"), new Vector2(0.6f, 0.0f), new Vector2(1.0f, 0.4f));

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

        public void StartMatch(MatchSetupConfig cfg, string matchId = null, LudoRuleSet ruleSet = null)
        {
            UnbindOnlineEvents();
            _isOnlineMatch = false;
            _onlineNet = null;
            _onlineQueue.Clear();
            _onlineQueueBusy = false;

            StopAllCoroutines();
            ClearEmojiBubbles();
            ClearDestinationHighlights();
            _turnRoutine = null;
            _isAnimating = false;
            _animatingActorColor = null;
            _diceTumbling = false;
            _dicePulsing = false;
            _validator.Reset();
            _turnTimer.Stop();

            _engine.StartMatch(cfg, _app.State.Data.PlayerName, _app.State.Data.AvatarIndex, ruleSet, matchId, _app.State.CurrentBotDifficulty);
            _replay.BeginMatch(_engine.MatchId);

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
            RefreshVisuals(instant: true);
            _app.Events?.Publish(MatchEventType.MatchStarted, _engine.MatchId, _engine.CurrentPlayer.Color);
            BeginTurnControl();
        }

        public void StartOnlineMatch(NetworkMatchManager netMgr, PlayerColor localColor)
        {
            UnbindOnlineEvents();
            StopAllCoroutines();
            ClearEmojiBubbles();
            ClearDestinationHighlights();
            _turnRoutine = null;
            _isAnimating = false;
            _animatingActorColor = null;
            _diceTumbling = false;
            _dicePulsing = false;
            _onlineQueue.Clear();
            _onlineQueueBusy = false;
            _validator.Reset();
            _turnTimer.Stop();

            _isOnlineMatch = true;
            _onlineNet = netMgr;
            _onlineLocalColor = localColor;

            if (_onlineNet != null)
                _onlineNet.OnAuthoritativeApplied += HandleOnlinePacket;

            SyncOnlineSeatsAndWidgets();
            RefreshVisuals(instant: true);
            BeginTurnControl();
        }

        private void UnbindOnlineEvents()
        {
            if (_onlineNet != null)
                _onlineNet.OnAuthoritativeApplied -= HandleOnlinePacket;
        }

        private void SyncOnlineSeatsAndWidgets()
        {
            foreach (PlayerColor col in System.Enum.GetValues(typeof(PlayerColor)))
            {
                var p = Engine.FindPlayer(col);
                var seat = _seats[col];
                seat.Group.alpha = p != null ? 1f : 0.28f;
                seat.Avatar.sprite = LudoArtFactory.GetAvatarSprite(p != null ? p.AvatarIndex : LudoEngine.SeatAvatars[col], true);
                seat.NameText.text = p != null ? (p.IsBot ? $"{p.Name} [BOT]" : p.Name) : "—";
                seat.PctText.text = p != null ? (p.CompletionPercent <= 0.001f ? "0.00%" : $"{p.CompletionPercent:0.0}%") : "0.00%";
            }
            RebuildTokenWidgets();
        }

        /// <summary>
        /// Restores an interrupted active Ludo match from a validated snapshot without deducting an entry fee.
        /// Reconstructs all seats, token widgets, turn indicators, and resumes normal gameplay control.
        /// </summary>
        public bool RestoreMatch(LudoMatchSnapshot snap)
        {
            StopAllCoroutines();
            ClearEmojiBubbles();
            ClearDestinationHighlights();
            _turnRoutine = null;
            _isAnimating = false;
            _animatingActorColor = null;
            _diceTumbling = false;
            _dicePulsing = false;
            _validator.Reset();
            _turnTimer.Stop();

            if (!_engine.ApplySnapshot(snap)) return false;
            // Ensure engine is never stranded in transient LudoPhase.Animating after interruption
            if (_engine.Phase == LudoPhase.Animating)
                _engine.Phase = LudoPhase.Roll;

            _replay.BeginMatch(_engine.MatchId);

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
            RefreshVisuals(instant: true);
            _app.Events?.Publish(MatchEventType.StateReconciled, _engine.MatchId, _engine.CurrentPlayer.Color);
            BeginTurnControl();
            return true;
        }

        /// <summary>
        /// Safely interrupts any in-flight dice/hop/capture animation and immediately reconstructs all board
        /// visuals to match the authoritative LudoEngine state with zero stuck locks or dangling coroutines.
        /// </summary>
        public void ForceReconstructVisuals()
        {
            StopAllCoroutines();
            ClearEmojiBubbles();
            ClearDestinationHighlights();
            _turnRoutine = null;
            _isAnimating = false;
            _animatingActorColor = null;
            _diceTumbling = false;
            _dicePulsing = false;
            _turnTimer.Stop();

            foreach (var tw in _tokenWidgets)
            {
                tw.IsAnimating = false;
                if (tw.Root != null) tw.Root.localRotation = Quaternion.identity;
            }
            if (_diceFaceImg != null)
            {
                _diceFaceImg.rectTransform.anchoredPosition = Vector2.zero;
                _diceFaceImg.rectTransform.localRotation = Quaternion.identity;
                _diceFaceImg.rectTransform.localScale = Vector3.one;
            }
            if (_diceRect != null) _diceRect.localScale = Vector3.one;

            if (Engine.IsActive && Engine.Phase == LudoPhase.Animating)
                Engine.Phase = LudoPhase.Roll;

            if (_isOnlineMatch)
                SyncOnlineSeatsAndWidgets();

            RefreshVisuals(instant: true);
            if (Engine.IsActive)
                BeginTurnControl();
        }

        public Vector2 GetTokenVisualPosition(PlayerColor color, int tokenIndex)
        {
            var tw = _tokenWidgets.Find(w => w.Color == color && w.TokenIndex == tokenIndex);
            return tw != null && tw.Root != null ? tw.Root.anchoredPosition : Vector2.zero;
        }

        public Vector2 GetExpectedTokenLocalPos(PlayerColor color, int tokenIndex)
        {
            var tw = _tokenWidgets.Find(w => w.Color == color && w.TokenIndex == tokenIndex);
            return tw != null ? tw.BasePos : Vector2.zero;
        }

        public bool IsAnimating => _isAnimating;

        public void RestartMatch()
        {
            if (_engine.LastConfig != null) StartMatch(_engine.LastConfig);
        }

        public void StopMatch()
        {
            StopAllCoroutines();
            ClearEmojiBubbles();
            ClearDestinationHighlights();
            _turnRoutine = null;
            _isAnimating = false;
            _animatingActorColor = null;
            _diceTumbling = false;
            _dicePulsing = false;
            _turnTimer.Stop();
            _onlineQueue.Clear();
            _onlineQueueBusy = false;
            UnbindOnlineEvents();
            _isOnlineMatch = false;
            _onlineNet = null;
            foreach (var tw in _tokenWidgets) tw.IsAnimating = false;
            if (_diceFaceImg != null)
            {
                _diceFaceImg.rectTransform.anchoredPosition = Vector2.zero;
                _diceFaceImg.rectTransform.localRotation = Quaternion.identity;
                _diceFaceImg.rectTransform.localScale = Vector3.one;
            }
            if (_diceRect != null) _diceRect.localScale = Vector3.one;
            _engine.Stop();
        }

        private void ClearEmojiBubbles()
        {
            for (int i = _activeBubbles.Count - 1; i >= 0; i--)
                if (_activeBubbles[i] != null) Destroy(_activeBubbles[i]);
            _activeBubbles.Clear();
        }

        private void ClearDestinationHighlights()
        {
            for (int i = 0; i < _destHighlights.Count; i++)
                if (_destHighlights[i] != null) _destHighlights[i].gameObject.SetActive(false);
        }

        private void UpdateDestinationHighlights(LudoPlayerState cur, List<int> eligible)
        {
            ClearDestinationHighlights();
            if (cur == null || cur.IsBot || eligible == null || eligible.Count == 0 || _tokensLayer == null) return;

            float boardSize = _tokensLayer.rect.width > 10f ? _tokensLayer.rect.width : 992f;
            float halfBoard = boardSize * 0.5f;
            Sprite circle = LudoArtFactory.GetCircleSprite();

            while (_destHighlights.Count < eligible.Count)
            {
                var img = UiKit.CreateImage($"DestHint_{_destHighlights.Count}", _tokensLayer, circle, new Color(Palette.HighlightGreen.r, Palette.HighlightGreen.g, Palette.HighlightGreen.b, 0.36f));
                img.rectTransform.anchorMin = new Vector2(0.5f, 0.5f);
                img.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
                img.rectTransform.sizeDelta = new Vector2(46f, 46f);
                img.gameObject.SetActive(false);
                _destHighlights.Add(img);
            }

            for (int i = 0; i < eligible.Count; i++)
            {
                int ti = eligible[i];
                int curProg = cur.Tokens[ti];
                int destProg = curProg == -1 ? 0 : curProg + Engine.DiceValue;
                Vector2 rc = LudoEngine.GetTokenGridCoord(cur.Color, destProg, ti);
                Vector2 pos = GridCoordToLocalPos(rc, boardSize, halfBoard);

                var h = _destHighlights[i];
                h.rectTransform.anchoredPosition = pos;
                h.rectTransform.SetAsFirstSibling();
                h.gameObject.SetActive(true);
            }
        }

        private static Vector2 GridCoordToLocalPos(Vector2 rc, float boardSize, float halfBoard)
        {
            float normX = rc.y / 15f;
            float normY = 1f - rc.x / 15f;
            return new Vector2(normX * boardSize - halfBoard, normY * boardSize - halfBoard);
        }

        private void RebuildTokenWidgets()
        {
            for (int i = _tokensLayer.childCount - 1; i >= 0; i--)
                Destroy(_tokensLayer.GetChild(i).gameObject);
            _tokenWidgets.Clear();
            _destHighlights.Clear();

            string skinId = _app.State.Data.EquippedToken;
            Sprite circle = LudoArtFactory.GetCircleSprite();

            foreach (var p in Engine.Players)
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

        public void RefreshVisuals() => RefreshVisuals(false);

        public void RefreshVisuals(bool instant)
        {
            if (_app == null || _app.State == null) return;
            if (_topBar != null && _topBar.CoinText != null)
                _topBar.CoinText.text = _app.State.Data.Coins.ToString("N0");

            if (!Engine.IsActive) return;

            string tokenSkin = _app.State.Data.EquippedToken;
            string diceSkin = _app.State.Data.EquippedDice;
            var cur = (_isAnimating && _animatingActorColor.HasValue)
                ? (Engine.FindPlayer(_animatingActorColor.Value) ?? Engine.CurrentPlayer)
                : Engine.CurrentPlayer;

            foreach (var kv in _seats)
            {
                bool activeTurn = cur != null && kv.Key == cur.Color;
                kv.Value.TurnRing.gameObject.SetActive(activeTurn);
                if (instant)
                    kv.Value.Avatar.rectTransform.localScale = activeTurn ? Vector3.one * 1.1f : Vector3.one;
                if (_isOnlineMatch)
                {
                    var sp = Engine.FindPlayer(kv.Key);
                    if (sp != null)
                        kv.Value.NameText.text = sp.IsBot ? $"{sp.Name} [BOT]" : sp.Name;
                }
            }

            if (!_diceTumbling)
                _diceFaceImg.sprite = LudoArtFactory.GetDiceSprite(diceSkin, Engine.DiceValue);

            _dicePulsing = !_isAnimating && !_diceTumbling && !_onlineQueueBusy && Engine.Phase == LudoPhase.Roll && cur != null && !cur.IsBot && (!_isOnlineMatch || cur.Color == _onlineLocalColor);
            _diceBtn.interactable = CanAcceptRollInput;
            if (_diceWrapImg != null)
                _diceWrapImg.sprite = LudoArtFactory.GetButtonSprite(_dicePulsing ? "dice_slot_ready" : "dice_slot");

            if (cur != null)
            {
                bool isOtherOnlineTurn = _isOnlineMatch && cur.Color != _onlineLocalColor;
                _statusPill.text = Engine.Phase switch
                {
                    LudoPhase.Roll      => (cur.IsBot || isOtherOnlineTurn) ? $"{cur.Name} rolling..." : $"{cur.Name}: Tap Dice!",
                    LudoPhase.PickToken => (cur.IsBot || isOtherOnlineTurn) ? $"{cur.Name} rolled {Engine.DiceValue}" : $"Rolled {Engine.DiceValue} — Tap a Token!",
                    _                   => $"{cur.Name} moved {Engine.DiceValue}"
                };
            }

            var eligible = (!_isAnimating && !_onlineQueueBusy && Engine.Phase == LudoPhase.PickToken && cur != null && !cur.IsBot && (!_isOnlineMatch || cur.Color == _onlineLocalColor))
                ? Engine.GetEligibleTokens(cur, Engine.DiceValue)
                : new List<int>();

            UpdateDestinationHighlights(cur, eligible);

            var groups = new Dictionary<string, List<(TokenWidget w, Vector2 rc, int prog)>>();
            foreach (var tw in _tokenWidgets)
            {
                var p = Engine.FindPlayer(tw.Color);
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
                        if (prog == 56)
                        {
                            // Fan multiple finished tokens cleanly along the base of their own colored finish triangle
                            scale = n == 2 ? 0.82f : 0.70f;
                            float spread = (idx - (n - 1) * 0.5f) * 0.34f;
                            if (tw.Color == PlayerColor.Green || tw.Color == PlayerColor.Blue) oy = spread;
                            else ox = spread;
                        }
                        else if (n == 2)
                        {
                            scale = 0.72f;
                            ox = idx == 0 ? -0.20f : 0.20f;
                        }
                        else if (n == 3)
                        {
                            scale = 0.64f;
                            if (idx == 0) { ox = -0.20f; oy = -0.14f; }
                            else if (idx == 1) { ox = 0.20f; oy = -0.14f; }
                            else { ox = 0f; oy = 0.20f; }
                        }
                        else
                        {
                            scale = 0.58f;
                            ox = (idx % 2 == 0) ? -0.20f : 0.20f;
                            oy = (idx < 2) ? -0.18f : 0.18f;
                        }
                    }

                    float normX = (rc.y + ox) / 15f;
                    float normY = 1f - (rc.x + oy) / 15f;
                    Vector2 pos = new Vector2(normX * boardSize - halfBoard, normY * boardSize - halfBoard);
                    Vector2 sz;
                    if (prog == -1)
                    {
                        // Fit cleanly inside the 88x88 colored yard dot with grounded tip
                        sz = new Vector2(78f, 78f);
                        pos.y += 3f;
                    }
                    else if (prog == 56)
                    {
                        sz = new Vector2(54f, 54f);
                    }
                    else
                    {
                        // Fit 100% cleanly inside the 66.13x66.13 track square with subtle top/bottom breathing margin
                        sz = new Vector2(62f, 62f);
                    }

                    tw.BasePos = pos;
                    tw.TargetScale = scale;
                    tw.TargetSize = sz;

                    if (instant && !tw.IsAnimating)
                    {
                        tw.Root.anchoredPosition = pos;
                        tw.Root.sizeDelta = sz;
                        tw.Root.localScale = Vector3.one * scale;
                    }

                    tw.SpriteImg.sprite = LudoArtFactory.GetTokenSprite(tokenSkin, tw.Color);
                    tw.SpriteImg.color = Color.white;

                    bool canPick = cur != null && tw.Color == cur.Color && eligible.Contains(tw.TokenIndex);
                    tw.Selectable = canPick;
                    tw.Halo.gameObject.SetActive(canPick);
                    tw.Button.interactable = canPick;
                    if (canPick) tw.Root.SetAsLastSibling();
                }
            }

            foreach (var kv in _seats)
            {
                var p = Engine.FindPlayer(kv.Key);
                if (p == null) { kv.Value.PctText.text = "0.00%"; continue; }
                float pct = p.CompletionPercent;
                kv.Value.PctText.text = pct <= 0.001f ? "0.00%" : (pct >= 99.95f ? "100%" : $"{pct:0.0}%");
            }
        }

        private void OnDiceClicked()
        {
            if (!CanAcceptRollInput)
            {
                if (Engine.IsActive && _app.RunState == GameRunState.Playing && _app.Modals.ActiveModal == ModalId.None)
                    SfxManager.Instance?.Play(SfxId.Invalid);
                return;
            }
            if (_isOnlineMatch)
            {
                var cmdOnline = GameCommand.CreateRoll(Engine.MatchId, Engine.TurnNumber, Engine.StateVersion, _onlineLocalColor);
                _onlineNet.SubmitCommand(cmdOnline);
                return;
            }
            var cur = (_isAnimating && _animatingActorColor.HasValue)
                ? (_engine.FindPlayer(_animatingActorColor.Value) ?? _engine.CurrentPlayer)
                : _engine.CurrentPlayer;
            var cmd = GameCommand.CreateRoll(_engine.MatchId, _engine.TurnNumber, _engine.StateVersion, cur.Color);
            TryDispatchRoll(cmd, enforceHumanOnly: true);
        }

        public void TriggerHumanRoll(int? forcedValue = null)
        {
            if (!_engine.IsActive || _app == null || _app.RunState != GameRunState.Playing || _app.Modals.ActiveModal != ModalId.None) return;
            var cur = (_isAnimating && _animatingActorColor.HasValue)
                ? (_engine.FindPlayer(_animatingActorColor.Value) ?? _engine.CurrentPlayer)
                : _engine.CurrentPlayer;
            if (cur == null || cur.IsBot || _isAnimating || _diceTumbling) return;
            var cmd = GameCommand.CreateRoll(_engine.MatchId, _engine.TurnNumber, _engine.StateVersion, cur.Color, forcedValue);
            TryDispatchRoll(cmd, enforceHumanOnly: true);
        }

        private bool TryDispatchRoll(GameCommand cmd, bool enforceHumanOnly)
        {
            var check = _validator.ValidateLudoCommand(
                _engine, cmd, _app.RunState, _app.Modals.ActiveModal, _isAnimating || _diceTumbling, enforceHumanOnly);
            if (!check.IsValid)
            {
                _app.Events?.Publish(MatchEventType.InvalidAction, _engine.MatchId, cmd.ActorColor, 0, check.Reason);
                return false;
            }
            _validator.MarkProcessed(cmd.CommandId);
            if (_turnRoutine != null) StopCoroutine(_turnRoutine);
            _turnRoutine = StartCoroutine(RollDiceRoutine(cmd));
            return true;
        }

        private IEnumerator RollDiceRoutine(GameCommand cmd)
        {
            _isAnimating = true;
            _dicePulsing = false;
            _diceTumbling = true;
            _turnTimer.Stop();
            _diceBtn.interactable = false;
            if (_diceWrapImg != null) _diceWrapImg.sprite = LudoArtFactory.GetButtonSprite("dice_slot");

            var actor = _engine.CurrentPlayer;
            _animatingActorColor = actor != null ? actor.Color : (PlayerColor?)null;
            // Execute roll atomically in pure C# engine BEFORE animation runs
            var rollRes = _engine.ExecuteRoll(cmd.ForcedDiceValue);
            if (!rollRes.Valid)
            {
                _isAnimating = false;
                _diceTumbling = false;
                RefreshVisuals(false);
                yield break;
            }

            _replay.Record(cmd, rollRes.DiceValue, -1, rollRes.StateVersion);
            _app.Events?.Publish(MatchEventType.DiceRolled, _engine.MatchId, rollRes.ActorColor, rollRes.DiceValue);
            _app.PersistActiveMatchSnapshot();

            SfxManager.Instance?.Play(SfxId.Dice);
            string diceSkin = _app.State.Data.EquippedDice;

            // Silky 60fps physical dice shuffle with continuous decelerating 3D tumble & landing bounce
            yield return Ease.AnimateDiceShuffle(_diceRect, _diceFaceImg, diceSkin, rollRes.DiceValue);
            _diceTumbling = false;

            if (rollRes.DiceValue == 6)
                SfxManager.Instance?.Play(SfxId.Six);

            if (rollRes.ThreeSixesForfeited)
            {
                _app.Events?.Publish(MatchEventType.ThreeSixesForfeited, _engine.MatchId, rollRes.ActorColor, 6);
                SfxManager.Instance?.Play(SfxId.Forfeit);
                _app.ShowToast($"{actor.Name} rolled three 6s — Turn skipped!");
                yield return new WaitForSeconds(0.75f);
                _isAnimating = false;
                _animatingActorColor = null;
                RefreshVisuals(false);
                BeginTurnControl();
                yield break;
            }

            if (rollRes.BonusRollOnUnplayableSix)
            {
                _app.ShowToast($"{actor.Name} rolled 6 (no move) — Bonus Roll!");
                yield return new WaitForSeconds(0.55f);
                _isAnimating = false;
                _animatingActorColor = null;
                RefreshVisuals(false);
                BeginTurnControl();
                yield break;
            }

            if (rollRes.TurnAdvanced || rollRes.EligibleTokens == null || rollRes.EligibleTokens.Count == 0)
            {
                yield return new WaitForSeconds(0.55f);
                _isAnimating = false;
                _animatingActorColor = null;
                RefreshVisuals(false);
                BeginTurnControl();
                yield break;
            }

            // Engine is now in LudoPhase.PickToken with validated EligibleTokens
            _isAnimating = false;
            _animatingActorColor = null;
            RefreshVisuals(false);

            if (actor.IsBot)
            {
                yield return new WaitForSeconds(0.32f);
                if (!_engine.IsActive || _engine.Phase != LudoPhase.PickToken || _engine.CurrentPlayer != actor) yield break;
                int pick = _engine.ChooseBotToken(actor, rollRes.EligibleTokens, rollRes.DiceValue);
                if (pick >= 0)
                {
                    var pickCmd = GameCommand.CreatePickToken(_engine.MatchId, _engine.TurnNumber, _engine.StateVersion, actor.Color, pick);
                    TryDispatchMove(pickCmd, enforceHumanOnly: false);
                }
            }
            else if (rollRes.EligibleTokens.Count == 1)
            {
                _turnTimer.StartTurn();
                yield return new WaitForSeconds(0.24f);
                if (_engine.IsActive && _engine.Phase == LudoPhase.PickToken && _engine.CurrentPlayer == actor && !_isAnimating)
                {
                    var autoCmd = GameCommand.CreatePickToken(_engine.MatchId, _engine.TurnNumber, _engine.StateVersion, actor.Color, rollRes.EligibleTokens[0]);
                    TryDispatchMove(autoCmd, enforceHumanOnly: true);
                }
            }
            else
            {
                _lastWarnSec = -1;
                _turnTimer.StartTurn();
                if (_engine.Phase == LudoPhase.Roll)
                    SfxManager.Instance?.Play(SfxId.TurnStart, 0.02f);
            }
        }

        private void OnTokenClicked(PlayerColor col, int tokenIndex)
        {
            if (!CanAcceptTokenInput)
            {
                if (Engine.IsActive && _app.RunState == GameRunState.Playing && _app.Modals.ActiveModal == ModalId.None)
                    SfxManager.Instance?.Play(SfxId.Invalid);
                return;
            }
            if (_isOnlineMatch)
            {
                if (col != _onlineLocalColor || !Engine.GetEligibleTokens(Engine.CurrentPlayer, Engine.DiceValue).Contains(tokenIndex))
                {
                    SfxManager.Instance?.Play(SfxId.Invalid);
                    return;
                }
                var cmdOnline = GameCommand.CreatePickToken(Engine.MatchId, Engine.TurnNumber, Engine.StateVersion, _onlineLocalColor, tokenIndex);
                _onlineNet.SubmitCommand(cmdOnline);
                return;
            }
            var cmd = GameCommand.CreatePickToken(_engine.MatchId, _engine.TurnNumber, _engine.StateVersion, col, tokenIndex);
            if (!TryDispatchMove(cmd, enforceHumanOnly: true))
                SfxManager.Instance?.Play(SfxId.Invalid);
        }

        private bool TryDispatchMove(GameCommand cmd, bool enforceHumanOnly)
        {
            var check = _validator.ValidateLudoCommand(
                _engine, cmd, _app.RunState, _app.Modals.ActiveModal, _isAnimating || _diceTumbling, enforceHumanOnly);
            if (!check.IsValid)
            {
                _app.Events?.Publish(MatchEventType.InvalidAction, _engine.MatchId, cmd.ActorColor, cmd.TokenIndex, check.Reason);
                return false;
            }
            _validator.MarkProcessed(cmd.CommandId);
            var actor = _engine.CurrentPlayer;
            if (_turnRoutine != null) StopCoroutine(_turnRoutine);
            _turnRoutine = StartCoroutine(MoveTokenRoutine(actor, cmd));
            return true;
        }

        private IEnumerator MoveTokenRoutine(LudoPlayerState player, GameCommand cmd)
        {
            _isAnimating = true;
            _animatingActorColor = player != null ? player.Color : (PlayerColor?)null;
            _turnTimer.Stop();
            ClearDestinationHighlights();

            // Snapshot current visual positions BEFORE atomic commit so hops & captured fly-backs animate seamlessly
            var preMovePos = new Dictionary<(PlayerColor, int), Vector2>(_tokenWidgets.Count);
            foreach (var w in _tokenWidgets)
                if (w.Root != null) preMovePos[(w.Color, w.TokenIndex)] = w.Root.anchoredPosition;

            // Execute move atomically in pure C# engine BEFORE playing visual steps
            var res = _engine.ExecuteMove(cmd.TokenIndex);
            if (!res.Valid)
            {
                _isAnimating = false;
                RefreshVisuals(false);
                yield break;
            }

            _replay.Record(cmd, _engine.DiceValue, cmd.TokenIndex, res.StateVersion);
            _app.Events?.Publish(MatchEventType.TokenMoved, _engine.MatchId, res.ActorColor, res.EndProgress);
            _app.PersistActiveMatchSnapshot();

            TokenWidget tw = _tokenWidgets.Find(w => w.Color == player.Color && w.TokenIndex == cmd.TokenIndex);
            if (tw != null)
            {
                tw.IsAnimating = true;
                tw.Selectable = false;
                tw.Halo.gameObject.SetActive(false);
                tw.Root.SetAsLastSibling();
            }

            // Lock captured victims visually at their pre-capture square until the mover lands on them
            var capturedWidgets = new List<(TokenWidget w, Vector2 from)>();
            if (res.CapturedOpponent && res.CapturedTokens != null)
            {
                for (int i = 0; i < res.CapturedTokens.Count; i++)
                {
                    var cap = res.CapturedTokens[i];
                    var cw = _tokenWidgets.Find(w => w.Color == cap.Color && w.TokenIndex == cap.TokenIndex);
                    if (cw != null)
                    {
                        cw.IsAnimating = true;
                        Vector2 startCap = preMovePos.TryGetValue((cap.Color, cap.TokenIndex), out var p) ? p : cw.Root.anchoredPosition;
                        capturedWidgets.Add((cw, startCap));
                    }
                }
            }

            // Update final layout targets for all tokens (non-animating tokens gently spread; mover + victims animate)
            RefreshVisuals(false);

            float boardSize = _tokensLayer.rect.width > 10f ? _tokensLayer.rect.width : 992f;
            float halfBoard = boardSize * 0.5f;

            // Play smooth hop-by-hop visual sequence along the pre-validated StepGridCoords
            int stepCount = res.StepGridCoords != null ? res.StepGridCoords.Count : 0;
            for (int s = 0; s < stepCount; s++)
            {
                bool isLastStep = s == stepCount - 1;
                SfxManager.Instance?.Play(SfxId.Step, 0.08f);

                if (tw != null && tw.Root != null)
                {
                    Vector2 fromPos = tw.Root.anchoredPosition;
                    Vector3 fromScale = tw.Root.localScale;
                    float fromSizeW = tw.Root.sizeDelta.x;

                    Vector2 stepDest = isLastStep ? tw.BasePos : GridCoordToLocalPos(res.StepGridCoords[s], boardSize, halfBoard);
                    Vector2 stepSize = isLastStep ? tw.TargetSize : new Vector2(62f, 62f);
                    Vector3 stepScale = isLastStep ? Vector3.one * tw.TargetScale : Vector3.one;

                    tw.Root.SetAsLastSibling();
                    tw.Root.sizeDelta = stepSize;
                    Vector3 compensatedFromScale = fromScale * (fromSizeW / Mathf.Max(1f, stepSize.x));

                    bool isYardExit = res.StartProgress == -1 && s == 0;
                    float hopDur = isYardExit ? 0.29f : 0.165f;
                    float hopH = isYardExit ? 68f : 38f;
                    float tiltDeg = isYardExit ? 13f : 9f;

                    yield return Ease.AnimateTokenHop(
                        tw.Root,
                        fromPos,
                        stepDest,
                        compensatedFromScale,
                        stepScale,
                        hopDur,
                        hopH,
                        tiltDeg);
                }
                else
                {
                    yield return new WaitForSeconds(0.165f);
                }
            }

            if (tw != null) tw.IsAnimating = false;

            if (res.CapturedOpponent && capturedWidgets.Count > 0)
            {
                _app.Events?.Publish(MatchEventType.OpponentCaptured, _engine.MatchId, res.ActorColor, capturedWidgets.Count);
                SfxManager.Instance?.Play(SfxId.Capture);
                _particles.EmitNormalized(res.BoardNormalizedPos, Palette.PlayerMain(player.Color), 36);
                ShowEmojiBubble(player.Color, 2); // Cool sunglasses emoji
                _app.ShowToast($"{player.Name} captured an opponent! Bonus Roll!");
                yield return AnimateCapturedFlyBackRoutine(capturedWidgets);
            }

            if (res.FinishedToken)
            {
                _app.Events?.Publish(MatchEventType.TokenFinished, _engine.MatchId, res.ActorColor, cmd.TokenIndex);
                SfxManager.Instance?.Play(SfxId.FinishToken);
                _particles.EmitNormalized(res.BoardNormalizedPos, Palette.GoldBright, 36);
                _app.FlashAccent(Palette.GoldBright);
                if (tw != null) StartCoroutine(Ease.ScalePop(tw.Root, Vector3.one * tw.TargetScale, 1.32f, 0.24f, false));
            }
            else if (res.LandedSafe)
            {
                _app.Events?.Publish(MatchEventType.SafeLanding, _engine.MatchId, res.ActorColor, res.EndProgress);
                SfxManager.Instance?.Play(SfxId.Safe);
                if (tw != null) StartCoroutine(Ease.ScalePop(tw.Root, Vector3.one * tw.TargetScale, 1.18f, 0.18f, false));
            }

            if (res.WonMatch)
            {
                _isAnimating = false;
                _animatingActorColor = null;
                RefreshVisuals(false);
                yield return new WaitForSeconds(0.45f);
                var ranks = _engine.BuildFinalRankings(player);
                GameMode matchMode = _engine.LastConfig != null ? _engine.LastConfig.Mode : GameMode.VsComputer;
                _app.OnMatchFinished(_engine.MatchId, matchMode, ranks);
                yield break;
            }

            if (res.TurnAdvanced)
            {
                yield return new WaitForSeconds(0.24f);
                _app.Events?.Publish(MatchEventType.TurnChanged, _engine.MatchId, _engine.CurrentPlayer.Color, _engine.TurnNumber);
            }
            else if (res.BonusTurn)
            {
                _app.Events?.Publish(MatchEventType.BonusTurnGranted, _engine.MatchId, res.ActorColor, _engine.DiceValue);
            }

            _isAnimating = false;
            _animatingActorColor = null;
            RefreshVisuals(false);
            BeginTurnControl();
        }

        private IEnumerator AnimateCapturedFlyBackRoutine(List<(TokenWidget w, Vector2 from)> captured)
        {
            const float dur = 0.46f;
            foreach (var item in captured)
            {
                item.w.Root.SetAsLastSibling();
                item.w.Root.sizeDelta = item.w.TargetSize;
            }

            float t = 0f;
            while (t < dur)
            {
                t += Time.deltaTime;
                float u = Mathf.Clamp01(t / dur);
                float moveT = Ease.InOutSine(u);
                float arc = Mathf.Sin(u * Mathf.PI) * 118f;
                float spin = u * 540f;
                float sc = 1f + Mathf.Sin(u * Mathf.PI) * 0.28f;

                foreach (var item in captured)
                {
                    if (item.w.Root == null) continue;
                    item.w.Root.anchoredPosition = Vector2.Lerp(item.from, item.w.BasePos, moveT) + new Vector2(0f, arc);
                    item.w.Root.localRotation = Quaternion.Euler(0f, 0f, spin);
                    item.w.Root.localScale = Vector3.one * (item.w.TargetScale * sc);
                }
                yield return null;
            }

            foreach (var item in captured)
            {
                if (item.w.Root != null)
                {
                    item.w.Root.anchoredPosition = item.w.BasePos;
                    item.w.Root.localRotation = Quaternion.identity;
                    item.w.Root.localScale = Vector3.one * item.w.TargetScale;
                }
                item.w.IsAnimating = false;
            }
        }

        private void BeginTurnControl()
        {
            if (!Engine.IsActive) return;
            var cur = Engine.CurrentPlayer;
            if (cur == null) return;

            if (_isOnlineMatch)
            {
                _turnTimer.Stop();
                if (!cur.IsBot && cur.Color == _onlineLocalColor && Engine.Phase == LudoPhase.Roll)
                {
                    _lastWarnSec = -1;
                    _turnTimer.StartTurn();
                    SfxManager.Instance?.Play(SfxId.TurnStart, 0.02f);
                }
                return;
            }

            if (cur.IsBot)
            {
                _turnTimer.Stop();
                if (_engine.Phase == LudoPhase.Roll)
                {
                    if (Random.value < 0.16f)
                    {
                        int[] botEmojis = { 1, 2, 3 };
                        ShowEmojiBubble(cur.Color, botEmojis[Random.Range(0, botEmojis.Length)]);
                    }
                    if (_turnRoutine != null) StopCoroutine(_turnRoutine);
                    _turnRoutine = StartCoroutine(BotDelayRoll(cur));
                }
                else if (_engine.Phase == LudoPhase.PickToken)
                {
                    var eligible = _engine.GetEligibleTokens(cur, _engine.DiceValue);
                    if (eligible.Count > 0)
                    {
                        int pick = _engine.ChooseBotToken(cur, eligible, _engine.DiceValue);
                        if (pick >= 0)
                        {
                            var pickCmd = GameCommand.CreatePickToken(_engine.MatchId, _engine.TurnNumber, _engine.StateVersion, cur.Color, pick);
                            TryDispatchMove(pickCmd, enforceHumanOnly: false);
                        }
                    }
                }
            }
            else
            {
                _lastWarnSec = -1;
                _turnTimer.StartTurn();
                if (_engine.Phase == LudoPhase.Roll)
                    SfxManager.Instance?.Play(SfxId.TurnStart, 0.02f);
            }
        }

        private void OnHumanTurnTimedOut()
        {
            if (_isOnlineMatch) return; // AuthoritativeLudoSession owns turn timeout online
            if (!_engine.IsActive || _isAnimating || _diceTumbling) return;
            if (_app == null || _app.RunState != GameRunState.Playing || _app.Modals.ActiveModal != ModalId.None) return;
            var cur = (_isAnimating && _animatingActorColor.HasValue)
                ? (_engine.FindPlayer(_animatingActorColor.Value) ?? _engine.CurrentPlayer)
                : _engine.CurrentPlayer;
            if (cur == null || cur.IsBot) return;

            _app.Events?.Publish(MatchEventType.TurnTimeout, _engine.MatchId, cur.Color);
            if (_engine.Phase == LudoPhase.Roll)
            {
                _app.ShowToast($"{cur.Name} timed out — Auto Roll!");
                var cmd = GameCommand.CreateRoll(_engine.MatchId, _engine.TurnNumber, _engine.StateVersion, cur.Color);
                TryDispatchRoll(cmd, enforceHumanOnly: false);
            }
            else if (_engine.Phase == LudoPhase.PickToken)
            {
                var eligible = _engine.GetEligibleTokens(cur, _engine.DiceValue);
                if (eligible.Count > 0)
                {
                    int pick = _engine.ChooseBotToken(cur, eligible, _engine.DiceValue);
                    _app.ShowToast($"{cur.Name} timed out — Auto Move!");
                    var cmd = GameCommand.CreatePickToken(_engine.MatchId, _engine.TurnNumber, _engine.StateVersion, cur.Color, pick);
                    TryDispatchMove(cmd, enforceHumanOnly: false);
                }
            }
        }

        private IEnumerator BotDelayRoll(LudoPlayerState bot)
        {
            yield return new WaitForSeconds(0.62f);
            if (_engine.IsActive && _engine.CurrentPlayer == bot && _engine.Phase == LudoPhase.Roll && !_isAnimating)
            {
                var cmd = GameCommand.CreateRoll(_engine.MatchId, _engine.TurnNumber, _engine.StateVersion, bot.Color);
                TryDispatchRoll(cmd, enforceHumanOnly: false);
            }
        }

        public void SendHumanEmoji(int emojiIndex)
        {
            if (_isOnlineMatch)
            {
                if (_app?.Online?.Sessions?.Authority != null)
                    _app.Online.Sessions.Authority.SendEmojiWire(Engine.MatchId, _onlineLocalColor, emojiIndex);
                else
                    ShowEmojiBubble(_onlineLocalColor, emojiIndex, fromRemoteSync: true);
                return;
            }
            var human = _engine.Players.Find(p => p.IsHuman) ?? _engine.CurrentPlayer;
            if (human != null) ShowEmojiBubble(human.Color, emojiIndex);
        }

        public void ShowEmojiBubble(PlayerColor color, int emojiIndex, bool fromRemoteSync = false)
        {
            if (!_seats.TryGetValue(color, out var seat) || seat.BubbleAnchor == null) return;
            SfxManager.Instance?.Play(SfxId.Emoji, 0.08f);
            StartCoroutine(EmojiBubbleRoutine(seat.BubbleAnchor, color == PlayerColor.Yellow || color == PlayerColor.Blue, emojiIndex));
        }

        private void HandleOnlinePacket(AuthoritativePacket pkt)
        {
            if (!_isOnlineMatch || pkt == null) return;

            if (pkt.Type == AuthoritativePacketType.CommandRejected)
            {
                SfxManager.Instance?.Play(SfxId.Invalid);
                if (!string.IsNullOrEmpty(pkt.RejectionReason))
                    _app?.ShowToast(pkt.RejectionReason);
                return;
            }
            if (pkt.Type == AuthoritativePacketType.MatchAborted)
            {
                _onlineQueue.Clear();
                _onlineQueueBusy = false;
                _isAnimating = false;
                _diceTumbling = false;
                return;
            }
            if (pkt.Type == AuthoritativePacketType.SeatControlChanged)
            {
                var p = Engine.FindPlayer(pkt.Color);
                string nm = p != null ? p.Name : pkt.Color.ToString();
                _app?.ShowToast(pkt.ReplacedByBot ? $"{nm} disconnected — Bot took over" : $"{nm} rejoined the match!");
                RefreshVisuals(false);
                return;
            }
            if (pkt.Type == AuthoritativePacketType.PlayerDisconnected)
            {
                var p = Engine.FindPlayer(pkt.Color);
                _app?.ShowToast($"{(p != null ? p.Name : pkt.Color.ToString())} disconnected (30s grace)...");
                return;
            }
            if (pkt.Type == AuthoritativePacketType.PlayerReconnected)
            {
                var p = Engine.FindPlayer(pkt.Color);
                _app?.ShowToast($"{(p != null ? p.Name : pkt.Color.ToString())} reconnected!");
                return;
            }
            if (pkt.Type == AuthoritativePacketType.SnapshotSync)
            {
                _onlineQueue.Clear();
                _onlineQueueBusy = false;
                ForceReconstructVisuals();
                return;
            }

            if (pkt.Type == AuthoritativePacketType.RollApplied ||
                pkt.Type == AuthoritativePacketType.MoveApplied ||
                pkt.Type == AuthoritativePacketType.MatchSettled)
            {
                _onlineQueue.Enqueue(pkt);
                if (!_onlineQueueBusy)
                    StartCoroutine(OnlinePlaybackQueueRoutine());
            }
        }

        private IEnumerator OnlinePlaybackQueueRoutine()
        {
            _onlineQueueBusy = true;
            while (_onlineQueue.Count > 0 && _isOnlineMatch)
            {
                var pkt = _onlineQueue.Dequeue();
                if (pkt.Type == AuthoritativePacketType.RollApplied)
                {
                    _isAnimating = true;
                    _dicePulsing = false;
                    _diceTumbling = true;
                    _animatingActorColor = pkt.Color;
                    _turnTimer.Stop();
                    _diceBtn.interactable = false;

                    SfxManager.Instance?.Play(SfxId.Dice);
                    string diceSkin = _app.State.Data.EquippedDice;
                    yield return Ease.AnimateDiceShuffle(_diceRect, _diceFaceImg, diceSkin, pkt.RollResult.DiceValue);
                    _diceTumbling = false;

                    if (pkt.RollResult.DiceValue == 6) SfxManager.Instance?.Play(SfxId.Six);
                    if (pkt.RollResult.ThreeSixesForfeited)
                    {
                        SfxManager.Instance?.Play(SfxId.Forfeit);
                        var p = Engine.FindPlayer(pkt.Color);
                        _app?.ShowToast($"{(p != null ? p.Name : pkt.Color.ToString())} rolled three 6s — Turn skipped!");
                        yield return new WaitForSeconds(0.55f);
                    }
                    else if (pkt.RollResult.BonusRollOnUnplayableSix)
                    {
                        var p = Engine.FindPlayer(pkt.Color);
                        _app?.ShowToast($"{(p != null ? p.Name : pkt.Color.ToString())} rolled 6 (no move) — Bonus Roll!");
                        yield return new WaitForSeconds(0.42f);
                    }
                    else if (pkt.RollResult.TurnAdvanced)
                    {
                        yield return new WaitForSeconds(0.35f);
                    }

                    _isAnimating = false;
                    _animatingActorColor = null;
                    if (_onlineQueue.Count == 0)
                        RefreshVisuals(false);
                }
                else if (pkt.Type == AuthoritativePacketType.MoveApplied)
                {
                    var res = pkt.MoveResult;
                    _isAnimating = true;
                    _animatingActorColor = pkt.Color;
                    _turnTimer.Stop();
                    ClearDestinationHighlights();

                    TokenWidget tw = _tokenWidgets.Find(w => w.Color == pkt.Color && w.TokenIndex == res.TokenIndex);
                    if (tw != null)
                    {
                        tw.IsAnimating = true;
                        tw.Selectable = false;
                        tw.Halo.gameObject.SetActive(false);
                        tw.Root.SetAsLastSibling();
                    }

                    var capturedWidgets = new List<(TokenWidget w, Vector2 from)>();
                    float boardSize = _tokensLayer.rect.width > 10f ? _tokensLayer.rect.width : 992f;
                    float halfBoard = boardSize * 0.5f;
                    if (res.CapturedOpponent && res.CapturedTokens != null)
                    {
                        for (int i = 0; i < res.CapturedTokens.Count; i++)
                        {
                            var cap = res.CapturedTokens[i];
                            var cw = _tokenWidgets.Find(w => w.Color == cap.Color && w.TokenIndex == cap.TokenIndex);
                            if (cw != null)
                            {
                                cw.IsAnimating = true;
                                Vector2 startCap = cw.Root != null ? cw.Root.anchoredPosition : Vector2.zero;
                                capturedWidgets.Add((cw, startCap));
                            }
                        }
                    }

                    RefreshVisuals(false);

                    int stepCount = res.StepGridCoords != null ? res.StepGridCoords.Count : 0;
                    for (int s = 0; s < stepCount; s++)
                    {
                        bool isLastStep = s == stepCount - 1;
                        SfxManager.Instance?.Play(SfxId.Step, 0.08f);
                        if (tw != null && tw.Root != null)
                        {
                            Vector2 fromPos = tw.Root.anchoredPosition;
                            Vector3 fromScale = tw.Root.localScale;
                            float fromSizeW = tw.Root.sizeDelta.x;
                            Vector2 stepDest = isLastStep ? tw.BasePos : GridCoordToLocalPos(res.StepGridCoords[s], boardSize, halfBoard);
                            Vector2 stepSize = isLastStep ? tw.TargetSize : new Vector2(62f, 62f);
                            Vector3 stepScale = isLastStep ? Vector3.one * tw.TargetScale : Vector3.one;

                            tw.Root.SetAsLastSibling();
                            tw.Root.sizeDelta = stepSize;
                            Vector3 compensatedFromScale = fromScale * (fromSizeW / Mathf.Max(1f, stepSize.x));
                            bool isYardExit = res.StartProgress == -1 && s == 0;
                            yield return Ease.AnimateTokenHop(
                                tw.Root, fromPos, stepDest, compensatedFromScale, stepScale,
                                isYardExit ? 0.29f : 0.165f, isYardExit ? 68f : 38f, isYardExit ? 13f : 9f);
                        }
                        else
                        {
                            yield return new WaitForSeconds(0.165f);
                        }
                    }

                    if (tw != null) tw.IsAnimating = false;

                    if (res.CapturedOpponent && capturedWidgets.Count > 0)
                    {
                        SfxManager.Instance?.Play(SfxId.Capture);
                        _particles.EmitNormalized(res.BoardNormalizedPos, Palette.PlayerMain(pkt.Color), 36);
                        ShowEmojiBubble(pkt.Color, 2, fromRemoteSync: true);
                        var p = Engine.FindPlayer(pkt.Color);
                        _app?.ShowToast($"{(p != null ? p.Name : pkt.Color.ToString())} captured an opponent! Bonus Roll!");
                        yield return AnimateCapturedFlyBackRoutine(capturedWidgets);
                    }

                    if (res.FinishedToken)
                    {
                        SfxManager.Instance?.Play(SfxId.FinishToken);
                        _particles.EmitNormalized(res.BoardNormalizedPos, Palette.GoldBright, 36);
                        _app?.FlashAccent(Palette.GoldBright);
                        if (tw != null) StartCoroutine(Ease.ScalePop(tw.Root, Vector3.one * tw.TargetScale, 1.32f, 0.24f, false));
                    }
                    else if (res.LandedSafe)
                    {
                        SfxManager.Instance?.Play(SfxId.Safe);
                        if (tw != null) StartCoroutine(Ease.ScalePop(tw.Root, Vector3.one * tw.TargetScale, 1.18f, 0.18f, false));
                    }

                    _isAnimating = false;
                    _animatingActorColor = null;
                    RefreshVisuals(false);
                }
                else if (pkt.Type == AuthoritativePacketType.MatchSettled)
                {
                    RefreshVisuals(false);
                    yield return new WaitForSeconds(0.45f);
                    var winner = Engine.FindPlayer(pkt.Color) ?? (Engine.Players.Count > 0 ? Engine.Players[0] : null);
                    var ranks = Engine.BuildFinalRankings(winner);
                    _onlineQueueBusy = false;
                    _app?.OnOnlineMatchFinished(pkt.MatchId, ranks);
                    yield break;
                }
            }

            _onlineQueueBusy = false;
            if (_isOnlineMatch && Engine.IsActive)
                BeginTurnControl();
        }

        private IEnumerator EmojiBubbleRoutine(RectTransform anchor, bool rightSide, int emojiIndex)
        {
            // Render bubble above avatar (keeps bottom-left bubble cleanly clear of the adjacent Dice button!)
            anchor.SetAsLastSibling();
            var bubble = UiKit.CreatePanel("EmojiBubble", anchor, "speech_bubble", false);
            _activeBubbles.Add(bubble.gameObject);
            var rt = bubble.rectTransform;
            Vector2 startPos = new Vector2(rightSide ? -92f : 72f, 108f);
            UiKit.SetAnchor(rt, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), startPos, new Vector2(96f, 84f));
            var emo = UiKit.CreateImage("Emoji", rt, LudoArtFactory.GetEmojiSprite(emojiIndex), Color.white);
            UiKit.StretchFill(emo.rectTransform, 14f, 14f, 10f, 12f);
            emo.preserveAspect = true;
            var cg = bubble.gameObject.AddComponent<CanvasGroup>();

            yield return Ease.Tween(0.22f, u =>
            {
                if (rt != null) rt.localScale = Vector3.one * u;
            }, Ease.OutBack, true);

            yield return new WaitForSecondsRealtime(1.45f);

            yield return Ease.Tween(0.28f, u =>
            {
                if (cg != null) cg.alpha = 1f - u;
                if (rt != null) rt.anchoredPosition = startPos + new Vector2(0f, u * 26f);
            }, Ease.OutCubic, true);

            if (bubble != null)
            {
                _activeBubbles.Remove(bubble.gameObject);
                Destroy(bubble.gameObject);
            }
        }

        private void Update()
        {
            bool paused = _app != null && (_app.RunState == GameRunState.Paused || _app.Modals.ActiveModal != ModalId.None);
            if (paused) return;

            float t = Time.time;
            float dt = Time.deltaTime;
            float seatDamp = Ease.Damp(12f, dt);
            float tokDamp = Ease.Damp(16f, dt);
            var cur = Engine.IsActive
                ? ((_isAnimating && _animatingActorColor.HasValue) ? (Engine.FindPlayer(_animatingActorColor.Value) ?? Engine.CurrentPlayer) : Engine.CurrentPlayer)
                : null;

            // Tick per-turn countdown during active human phases (offline executes timeout; online renders warning ring/ticks only)
            if (Engine.IsActive && cur != null && !cur.IsBot && !_isAnimating && !_diceTumbling && !_onlineQueueBusy)
            {
                if (!_isOnlineMatch)
                {
                    _turnTimer.Tick(dt, paused: false);
                }
                else if (cur.Color == _onlineLocalColor && _turnTimer.IsRunning)
                {
                    // UI warning display only — never invoke timeout auto-action on online clients
                    float prevRem = _turnTimer.RemainingSeconds;
                    if (prevRem > 0.1f)
                        _turnTimer.Tick(dt, paused: false);
                }

                if (_turnTimer.IsWarning)
                {
                    int sec = Mathf.CeilToInt(_turnTimer.RemainingSeconds);
                    if (sec != _lastWarnSec && sec > 0 && sec <= 3)
                    {
                        _lastWarnSec = sec;
                        SfxManager.Instance?.Play(SfxId.TimerWarn, 0.02f);
                    }
                }
            }

            foreach (var kv in _seats)
            {
                if (kv.Value.TurnRing.gameObject.activeSelf)
                {
                    float ringSpeed = (cur != null && kv.Key == cur.Color && _turnTimer.IsWarning) ? -170f : -85f;
                    kv.Value.TurnRing.Rotate(0f, 0f, ringSpeed * dt);
                }

                bool activeTurn = cur != null && kv.Key == cur.Color;
                Vector3 targetAvScale = activeTurn ? Vector3.one * 1.1f : Vector3.one;
                if (kv.Value.Avatar != null)
                    kv.Value.Avatar.rectTransform.localScale = Vector3.Lerp(kv.Value.Avatar.rectTransform.localScale, targetAvScale, seatDamp);
            }

            if (_dicePulsing && _diceRect != null)
            {
                float s = 1f + Mathf.Sin(t * 5.2f) * 0.065f;
                _diceRect.localScale = Vector3.Lerp(_diceRect.localScale, Vector3.one * s, Ease.Damp(18f, dt));
            }
            else if (!_diceTumbling && _diceRect != null)
            {
                _diceRect.localScale = Vector3.Lerp(_diceRect.localScale, Vector3.one, Ease.Damp(12f, dt));
            }

            for (int i = 0; i < _tokenWidgets.Count; i++)
            {
                var tw = _tokenWidgets[i];
                if (tw.Root == null || tw.IsAnimating) continue;

                Vector2 goalPos = tw.BasePos;
                if (tw.Selectable)
                {
                    float bounce = Mathf.Abs(Mathf.Sin(t * 6.5f)) * 14f;
                    goalPos += new Vector2(0f, bounce);
                    tw.Halo.rectTransform.localScale = Vector3.one * (1f + Mathf.Sin(t * 7f) * 0.14f);
                }

                tw.Root.anchoredPosition = Vector2.Lerp(tw.Root.anchoredPosition, goalPos, tokDamp);
                tw.Root.localScale = Vector3.Lerp(tw.Root.localScale, Vector3.one * tw.TargetScale, tokDamp);
                tw.Root.sizeDelta = Vector2.Lerp(tw.Root.sizeDelta, tw.TargetSize, tokDamp);
            }
        }
    }
}
