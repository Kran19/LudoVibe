using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace LudoVibe
{
    /// <summary>
    /// Single top-level owner of Ludo Vibe runtime state, screens, modals, timers, audio settings, and UGS live services.
    /// </summary>
    public sealed class LudoVibeApp : MonoBehaviour
    {
        public static LudoVibeApp Instance { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Instance = null;
            // Runs once at the start of every Play session (before any test SetUp), so test-only flags can never
            // leak into a normal Play session even when domain reload is disabled.
            SuppressLiveServicesForTests = false;
            PersistenceFrozenForTests = false;
        }

        /// <summary>
        /// When true, OnApplicationPause/OnApplicationQuit skip saving. Set ONLY by PlayMode test teardown after it
        /// has restored the developer's original PlayerPrefs, so exiting Play Mode cannot overwrite them with test state.
        /// </summary>
        public static bool PersistenceFrozenForTests { get; set; }

        [SerializeField] private Canvas rootCanvas;
        [SerializeField] private RectTransform portraitViewport;
        [SerializeField] private GameObject screenLobby;
        [SerializeField] private GameObject screenInventory;
        [SerializeField] private GameObject screenShop;
        [SerializeField] private GameObject screenLudo;
        [SerializeField] private GameObject screenSnake;
        [SerializeField] private LobbyScreenView lobbyView;
        [SerializeField] private InventoryScreenView inventoryView;
        [SerializeField] private ShopScreenView shopView;
        [SerializeField] private LudoBoardView ludoView;
        [SerializeField] private SnakeBoardView snakeView;
        [SerializeField] private ModalManager modals;
        [SerializeField] private ScreenTransitionOverlay transitions;

        public GameStateManager State { get; private set; }
        public MatchTransactionManager Transactions { get; private set; }
        public MatchRecoveryManager Recovery { get; private set; }
        public MatchEventDispatcher Events { get; private set; }
        public GameplayAnalytics Analytics { get; private set; }
        public OnlineMatchCoordinator Online { get; private set; }
        public OnlineRoomOverlay OnlineOverlay => _onlineOverlay;
        public IAdService Ads { get; set; }
        public IIapService Iap { get; set; }

        public GameRunState RunState { get; private set; } = GameRunState.Title;
        public ScreenId ActiveScreen { get; private set; } = ScreenId.Lobby;
        public GameMode ActiveMatchMode { get; private set; } = GameMode.VsComputer;
        public string ActiveMatchId { get; private set; } = string.Empty;

        public LobbyScreenView LobbyView => lobbyView;
        public InventoryScreenView InventoryView => inventoryView;
        public ShopScreenView ShopView => shopView;
        public LudoBoardView LudoView => ludoView;
        public SnakeBoardView SnakeView => snakeView;
        public ModalManager Modals => modals;
        public ScreenTransitionOverlay Transitions => transitions;

        public bool HasBakedUi =>
            portraitViewport != null &&
            screenLobby != null &&
            screenInventory != null &&
            screenShop != null &&
            screenLudo != null &&
            screenSnake != null &&
            lobbyView != null &&
            inventoryView != null &&
            shopView != null &&
            ludoView != null &&
            snakeView != null &&
            modals != null &&
            transitions != null;

        private readonly Dictionary<ScreenId, GameObject> _screens = new Dictionary<ScreenId, GameObject>();
        private readonly MatchSetupConfig _setupConfig = new MatchSetupConfig();
        private OnlineRoomOverlay _onlineOverlay;

        private float _timerShort = 10540f;  // 02:55:40
        private float _timerLong  = 43194f;  // 11h 59m 54s
        private float _timerDiwali = 88210f; // 24h 30m 10s
        private float _timerUiAccum;
        private bool _matchSetupBonusInFlight;

        public event Action<GameRunState> OnRunStateChanged;

        /// <summary>
        /// When true, startup and focus never contact UGS (no sign-in-dependent Cloud Save load/merge/sync and no
        /// Remote Config refresh). Set ONLY by automated PlayMode tests so they never read from or write to a real
        /// player's cloud save slot. Defaults to false; production behavior is unchanged.
        /// </summary>
        public static bool SuppressLiveServicesForTests { get; set; }

        private void Awake()
        {
            Instance = this;
            State = new GameStateManager();
            Transactions = new MatchTransactionManager(State);
            Recovery = new MatchRecoveryManager();
            Events = new MatchEventDispatcher();
            Analytics = new GameplayAnalytics();
            Online = new OnlineMatchCoordinator(this);
            Ads = ServiceProviderFactory.CreateDefaultAdService();
            Iap = ServiceProviderFactory.CreateDefaultIapService();
            Debug.Log($"[LudoVibe] Providers initialized: Ads={Ads.ProviderName} ({Ads.Availability}), Iap={Iap.ProviderName} ({Iap.Availability})");

            // Refund any PendingEntry transaction if a prior run crashed during fade-in before gameplay started
            int refunded = Transactions.RecoverInterruptedPendingEntries();
            if (refunded > 0)
                Debug.Log($"[LudoVibe] Recovered and refunded {refunded} interrupted pending match entry.");

            var sfx = EnsureAudioManager();
            sfx?.ApplySettings(State.Data.SoundOn, State.Data.MusicVolume, State.Data.SfxVolume);

            if (!HasBakedUi)
            {
                if (rootCanvas == null)
                    rootCanvas = FindAnyObjectByType<Canvas>();
                BuildBakedUiHierarchy(rootCanvas);
            }

            BindBakedUiRuntime();
        }

        private async void Start()
        {
            if (!TryRecoverInterruptedActiveMatch())
            {
                ShowScreenImmediate(ScreenId.Lobby);
            }
            RefreshAllViews();
            if (SuppressLiveServicesForTests) return;
            await State.InitializeLiveServicesAsync();
            if (this == null) return; // Scene may have been unloaded while awaiting network
            EnforceLiveOpsModalGate();
            RefreshAllViews();
        }

        /// <summary>
        /// Safely evaluates any persisted active match snapshot against MatchTransactionManager on startup.
        /// - Resumes a valid Active match in-place WITHOUT deducting the entry fee again.
        /// - Refunds PendingEntry once (never also resuming).
        /// - Ignores and clears already Settled/Refunded/Abandoned matches.
        /// - Safely abandons &amp; clears corrupt/incompatible Active snapshots without duplicating coins.
        /// Idempotent across repeated calls / launches.
        /// </summary>
        public bool TryRecoverInterruptedActiveMatch()
        {
            if (Recovery == null || Transactions == null) return false;
            if (!Recovery.TryLoad(out var record)) return false;

            bool validSnap = MatchRecoveryManager.ValidateRecord(record, out string validationError);
            var disposition = Transactions.EvaluateMatchRecovery(record.MatchId, validSnap);

            switch (disposition)
            {
                case RecoveryDisposition.ResumeActive:
                {
                    if (!Transactions.AttachResumedActiveMatch(record.MatchId))
                    {
                        Recovery.Clear();
                        return false;
                    }

                    bool restored;
                    if (record.Mode == GameMode.SnakeLadder)
                    {
                        ActiveMatchMode = GameMode.SnakeLadder;
                        ActiveMatchId = record.MatchId;
                        ShowScreenImmediate(ScreenId.SnakeLadder);
                        restored = SnakeView.RestoreMatch(record.SnakeSnapshot);
                    }
                    else
                    {
                        ActiveMatchMode = record.Mode;
                        ActiveMatchId = record.MatchId;
                        ShowScreenImmediate(ScreenId.Ludo);
                        restored = LudoView.RestoreMatch(record.LudoSnapshot);
                    }

                    if (!restored)
                    {
                        Transactions.MarkMatchAbandoned(record.MatchId);
                        ActiveMatchId = string.Empty;
                        Recovery.Clear();
                        ShowScreenImmediate(ScreenId.Lobby);
                        ShowToast("Previous match could not be restored.");
                        return false;
                    }

                    Analytics?.Track("match_recovered", record.MatchId, new Dictionary<string, object>
                    {
                        ["mode"] = record.Mode.ToString()
                    });
                    ShowToast("Resumed your previous match!");
                    return true;
                }

                case RecoveryDisposition.RefundPendingAndClear:
                    Transactions.RefundPendingMatch(record.MatchId);
                    Recovery.Clear();
                    return false;

                case RecoveryDisposition.AbandonCorruptActive:
                    Debug.LogWarning($"[LudoVibe] Corrupt active recovery snapshot for MatchId={record.MatchId}: {validationError}. Safely marking abandoned.");
                    Transactions.MarkMatchAbandoned(record.MatchId);
                    Recovery.Clear();
                    ShowToast("Previous match could not be restored.");
                    return false;

                default:
                    // Settled, refunded, abandoned, or unknown MatchId -> clear stale snapshot cleanly
                    Recovery.Clear();
                    return false;
            }
        }

        private void OnApplicationFocus(bool hasFocus)
        {
            if (hasFocus && State != null && !SuppressLiveServicesForTests)
            {
                _ = RefreshLiveOpsAndViewsAsync();
            }
        }

        private async System.Threading.Tasks.Task RefreshLiveOpsAndViewsAsync()
        {
            await State.RefreshLiveOpsFlagAsync();
            if (this == null) return;
            EnforceLiveOpsModalGate();
            RefreshAllViews();
        }

        public static bool IsLiveOpsModal(ModalId id) =>
            id == ModalId.RewardRush ||
            id == ModalId.DailyRewards ||
            id == ModalId.DiwaliSpecial ||
            id == ModalId.DailySpin;

        public void EnforceLiveOpsModalGate()
        {
            if (State != null && !State.LiveOpsEnabled && Modals != null && IsLiveOpsModal(Modals.ActiveModal))
                Modals.Close(true);
        }

        private void OnApplicationPause(bool pauseStatus)
        {
            if (pauseStatus && !PersistenceFrozenForTests)
            {
                PersistActiveMatchSnapshot();
                State?.Save();
            }
            Online?.OnApplicationPause(pauseStatus);
        }

        private void OnApplicationQuit()
        {
            if (PersistenceFrozenForTests) return;
            PersistActiveMatchSnapshot();
            State?.Save();
            MultiplayerBootstrap.ShutdownNetwork();
        }

        public void PersistActiveMatchSnapshot()
        {
            if (Recovery == null) return;
            if (ActiveScreen == ScreenId.Ludo && ludoView != null && !ludoView.IsOnlineMatch && ludoView.Engine.IsActive)
                Recovery.SaveLudoSnapshot(ludoView.Engine);
            else if (ActiveScreen == ScreenId.SnakeLadder && snakeView != null && snakeView.Engine.IsActive)
                Recovery.SaveSnakeSnapshot(snakeView.Engine);
        }

        private SfxManager EnsureAudioManager()
        {
            if (SfxManager.Instance != null) return SfxManager.Instance;
            var existing = FindAnyObjectByType<SfxManager>();
            if (existing != null) return existing;
            var go = new GameObject("SfxManager");
            return go.AddComponent<SfxManager>();
        }

        /// <summary>
        /// Builds the complete portrait UI hierarchy under <paramref name="canvas"/> using persisted baked sprites
        /// and fonts. Invoked in Edit Mode by LudoVibeSceneBuilder (so Main.unity renders & is editable in Scene/Game View),
        /// and used as a runtime fallback if an unbaked scene is ever loaded.
        /// </summary>
        public void BuildBakedUiHierarchy(Canvas canvas)
        {
            rootCanvas = canvas != null ? canvas : FindAnyObjectByType<Canvas>();
            if (rootCanvas == null) return;

            Transform canvasTf = rootCanvas.transform;
            for (int i = canvasTf.childCount - 1; i >= 0; i--)
                UiKit.SafeDestroy(canvasTf.GetChild(i).gameObject);

            // Outer desktop stage backdrop (clean radial navy gradient on 16:9 around portrait chassis, matching ludo.html)
            var stageBg = UiKit.CreateImage("DesktopStageBg", canvasTf,
                LudoArtFactory.GetRadialBgSprite("bg_stage", Palette.Hex("#15347A"), Palette.Hex("#071638"), Palette.StageDark),
                Color.white);
            UiKit.StretchFill(stageBg.rectTransform);

            // Portrait 1080x1920 Phone Chassis centered over the Expand-scaled Canvas
            // (fills 100% on 9:16 phones, sits cleanly framed on 16:9 desktop with zero layout squashing)
            var chassisBorder = UiKit.CreatePanel("PortraitFrameShadow", canvasTf, "navy", false);
            UiKit.SetAnchor(chassisBorder.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1108f, 1948f));

            portraitViewport = UiKit.CreateRect("PortraitViewport", canvasTf);
            UiKit.SetAnchor(portraitViewport, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1080f, 1920f));

            var chassisFrame = portraitViewport.gameObject.AddComponent<UnityEngine.UI.Image>();
            chassisFrame.color = Palette.DeepNavy;
            chassisFrame.raycastTarget = false;
            portraitViewport.gameObject.AddComponent<UnityEngine.UI.RectMask2D>();

            RectTransform MakeScreenHost(string name)
            {
                var rt = UiKit.CreateRect(name, portraitViewport);
                UiKit.StretchFill(rt);
                return rt;
            }

            var lobbyRt = MakeScreenHost("Screen_Lobby");
            screenLobby = lobbyRt.gameObject;
            lobbyView = screenLobby.AddComponent<LobbyScreenView>();
            lobbyView.Build(lobbyRt);

            var invRt = MakeScreenHost("Screen_Inventory");
            screenInventory = invRt.gameObject;
            inventoryView = screenInventory.AddComponent<InventoryScreenView>();
            inventoryView.Build(invRt);

            var shopRt = MakeScreenHost("Screen_Shop");
            screenShop = shopRt.gameObject;
            shopView = screenShop.AddComponent<ShopScreenView>();
            shopView.Build(shopRt);

            var ludoRt = MakeScreenHost("Screen_Ludo");
            screenLudo = ludoRt.gameObject;
            ludoView = screenLudo.AddComponent<LudoBoardView>();
            ludoView.Build(ludoRt);

            var snakeRt = MakeScreenHost("Screen_SnakeLadder");
            screenSnake = snakeRt.gameObject;
            snakeView = screenSnake.AddComponent<SnakeBoardView>();
            snakeView.Build(snakeRt);

            // Modals Layer
            var modalHost = UiKit.CreateRect("ModalsLayer", portraitViewport);
            UiKit.StretchFill(modalHost);
            modals = modalHost.gameObject.AddComponent<ModalManager>();
            modals.Build(modalHost);

            // Screen Transitions, Milestone Flash, and Toast Layer
            var fxHost = UiKit.CreateRect("TransitionsLayer", portraitViewport);
            UiKit.StretchFill(fxHost);
            transitions = fxHost.gameObject.AddComponent<ScreenTransitionOverlay>();
            transitions.Build(fxHost);

            // Show Lobby by default in Edit Mode; user can toggle any other Screen_* active to edit it
            screenLobby.SetActive(true);
            screenInventory.SetActive(false);
            screenShop.SetActive(false);
            screenLudo.SetActive(false);
            screenSnake.SetActive(false);
        }

        private void BindBakedUiRuntime()
        {
            _screens.Clear();
            _screens[ScreenId.Lobby]       = screenLobby;
            _screens[ScreenId.Inventory]   = screenInventory;
            _screens[ScreenId.Shop]        = screenShop;
            _screens[ScreenId.Ludo]        = screenLudo;
            _screens[ScreenId.SnakeLadder] = screenSnake;

            lobbyView.BindRuntime(this);
            inventoryView.BindRuntime(this);
            shopView.BindRuntime(this);
            ludoView.BindRuntime(this);
            snakeView.BindRuntime(this);
            modals.BindRuntime(this);

            EnsureOnlineOverlay();
        }

        private void EnsureOnlineOverlay()
        {
            if (_onlineOverlay != null || portraitViewport == null) return;
            var go = new GameObject("OnlineRoomOverlay", typeof(RectTransform));
            go.transform.SetParent(portraitViewport, false);
            var rt = go.GetComponent<RectTransform>();
            UiKit.StretchFill(rt);
            _onlineOverlay = go.AddComponent<OnlineRoomOverlay>();
            _onlineOverlay.Build(rt);
            _onlineOverlay.BindRuntime(this, Online);
        }

        public void OpenOnlineLobby()
        {
            EnsureOnlineOverlay();
            _onlineOverlay?.OpenHome();
        }

        public void EnterOnlineLudoMatch(NetworkMatchManager netMgr, PlayerColor localColor)
        {
            _onlineOverlay?.Close();
            if (Modals != null && Modals.ActiveModal != ModalId.None) Modals.Close(true);
            ActiveMatchMode = GameMode.LocalMultiplayer;
            ActiveMatchId = netMgr != null ? netMgr.ActiveMatchId : string.Empty;
            ShowScreenImmediate(ScreenId.Ludo);
            ludoView.StartOnlineMatch(netMgr, localColor);
            RefreshAllViews();
        }

        public void OnOnlineMatchFinished(string matchId, List<MatchRankingEntry> rankings)
        {
            if (ActiveScreen != ScreenId.Ludo) return;
            SetRunState(GameRunState.Ended);
            SfxManager.Instance?.Play(SfxId.Win);
            Transitions.FlashAccent(Palette.GoldBright, 0.5f, 0.25f);
            Analytics?.Track("online_match_completed", matchId, new Dictionary<string, object>
            {
                ["players"] = rankings != null ? rankings.Count : 0,
                ["zero_economy"] = true
            });
            // Friendly online matches never modify coins, wins, or offline streaks
            Modals.OpenVictory(GameMode.LocalMultiplayer, rankings, 0, matchId, isOnlineFriendly: true);
            RefreshAllViews();
        }

        public void OnOnlineMatchAborted(string reason)
        {
            LudoView?.StopMatch();
            EnsureOnlineOverlay();
            if (ActiveScreen == ScreenId.Ludo)
            {
                SetRunState(GameRunState.Ended);
                _onlineOverlay?.ShowAbortModal(reason);
            }
            else
            {
                ShowToast(string.IsNullOrEmpty(reason) ? "Online room closed." : reason);
            }
        }

        private void SetRunState(GameRunState next)
        {
            if (RunState == next) return;
            RunState = next;
            Time.timeScale = next == GameRunState.Paused ? 0f : 1f;
            SfxManager.Instance?.SetPausedMellow(next == GameRunState.Paused);
            OnRunStateChanged?.Invoke(next);
        }

        public void GoScreen(ScreenId screenId)
        {
            if (Transitions != null && Transitions.IsTransitioning) return;
            if (Modals.ActiveModal != ModalId.None) Modals.Close(true);
            Transitions.CrossFade(() =>
            {
                ShowScreenImmediate(screenId);
                RefreshAllViews();
            });
        }

        public void ShowScreenImmediate(ScreenId screenId)
        {
            ActiveScreen = screenId;
            foreach (var kv in _screens)
                kv.Value.SetActive(kv.Key == screenId);

            if (screenId == ScreenId.Lobby || screenId == ScreenId.Inventory || screenId == ScreenId.Shop)
            {
                SetRunState(GameRunState.Title);
                SfxManager.Instance?.SetMusicTrack(MusicTrack.Lobby);
            }
            else
            {
                SetRunState(GameRunState.Playing);
                SfxManager.Instance?.SetMusicTrack(MusicTrack.Gameplay);
            }
        }

        private bool _practiceAutoSelected;

        public MatchSetupConfig SetupConfig => _setupConfig;

        public void OpenSetup(GameMode mode)
        {
            _setupConfig.Mode = mode;
            PrepareSetupConfig();
            Modals.OpenMatchSetup(_setupConfig);
        }

        /// <summary>
        /// A player who cannot afford the cheapest paid match is defaulted to Free Practice so they are never
        /// stuck. If Practice was only auto-selected and they can now afford a paid match, it is switched back.
        /// A Practice choice the player made manually is always left alone.
        /// </summary>
        private void PrepareSetupConfig()
        {
            bool canAffordPaid = State.Data.Coins >= GameCatalog.MinimumEntryFee;
            if (!canAffordPaid && !_setupConfig.IsPractice)
            {
                _setupConfig.IsPractice = true;
                _practiceAutoSelected = true;
            }
            else if (canAffordPaid && _practiceAutoSelected)
            {
                _setupConfig.IsPractice = false;
                _practiceAutoSelected = false;
            }
        }

        /// <summary>Called by the setup modal when the player changes the fee by hand.</summary>
        public void NotifySetupFeeChangedManually() => _practiceAutoSelected = false;

        public void OpenModal(ModalId id)
        {
            if (IsLiveOpsModal(id) && State != null && !State.LiveOpsEnabled)
            {
                SfxManager.Instance?.Play(SfxId.Invalid);
                ShowToast("Live events are currently unavailable.");
                return;
            }

            switch (id)
            {
                case ModalId.MatchSetup:    PrepareSetupConfig(); Modals.OpenMatchSetup(_setupConfig); break;
                case ModalId.RewardRush:    Modals.OpenRewardRush(); break;
                case ModalId.DailyRewards:  Modals.OpenDailyRewards(); break;
                case ModalId.DiwaliSpecial: Modals.OpenDiwaliSpecial(); break;
                case ModalId.RenewNoAds:    Modals.OpenRenewNoAds(); break;
                case ModalId.FacebookGroup: Modals.OpenFacebookGroup(); break;
                case ModalId.CoinOffer:     Modals.OpenCoinOffer(); break;
                case ModalId.DailySpin:     Modals.OpenDailySpin(); break;
                case ModalId.Profile:       Modals.OpenProfile(); break;
                case ModalId.Settings:      OpenPauseSettings(); break;
            }
        }

        public void OpenPauseSettings()
        {
            bool inMatch = IsInGameplayScreen();
            bool isOnline = inMatch && ludoView != null && ludoView.IsOnlineMatch;
            if (inMatch && !isOnline) SetRunState(GameRunState.Paused);
            Modals.OpenSettings(inMatch);
        }

        public void OnModalClosed()
        {
            if (RunState == GameRunState.Paused && IsInGameplayScreen())
                SetRunState(GameRunState.Playing);
            RefreshAllViews();
        }

        public void OpenItemPreview(bool isDice, string id)
        {
            Modals.OpenItemPreview(isDice, id);
        }

        public void StartConfiguredMatch(MatchSetupConfig cfg)
        {
            if (Transitions != null && Transitions.IsTransitioning) return;

            int fee = cfg.EntryFee;
            if (!Transactions.BeginMatchEntry(cfg.Mode, cfg.PlayerCount, fee, out var tx, out string err, null, cfg.IsPractice))
            {
                SfxManager.Instance?.Play(SfxId.Invalid);
                ShowToast(err ?? "Not enough coins! Tap GET +500 or lower Entry Fee.");
                return;
            }

            ActiveMatchMode = cfg.Mode;
            ActiveMatchId = tx.MatchId;
            Modals.Close(true);

            var capturedCfg = new MatchSetupConfig
            {
                Mode = cfg.Mode,
                PlayerCount = cfg.PlayerCount,
                HumanColor = cfg.HumanColor,
                FeeIndex = cfg.FeeIndex,
                SkinOffset = cfg.SkinOffset,
                IsPractice = cfg.IsPractice
            };

            Transitions.CrossFade(() =>
            {
                Transactions.MarkMatchActive(tx.MatchId);
                if (capturedCfg.Mode == GameMode.SnakeLadder)
                {
                    ShowScreenImmediate(ScreenId.SnakeLadder);
                    SnakeView.StartMatch(capturedCfg.PlayerCount, true, fee, capturedCfg.HumanColor, tx.MatchId, null, capturedCfg.IsPractice);
                }
                else
                {
                    ShowScreenImmediate(ScreenId.Ludo);
                    LudoView.StartMatch(capturedCfg, tx.MatchId);
                }
                PersistActiveMatchSnapshot();
                Analytics.Track("match_started", tx.MatchId, new Dictionary<string, object>
                {
                    ["mode"] = capturedCfg.Mode.ToString(),
                    ["players"] = capturedCfg.PlayerCount,
                    ["entry_fee"] = fee,
                    ["practice"] = capturedCfg.IsPractice
                });
                if (capturedCfg.IsPractice)
                    ShowToast("Practice match: no coins won or lost.");
                RefreshAllViews();
            }, blockInput: true);
        }

        public void QuickStartLudo(int players = 4, GameMode mode = GameMode.VsComputer)
        {
            var cfg = new MatchSetupConfig
            {
                Mode = mode,
                PlayerCount = players,
                HumanColor = PlayerColor.Red,
                FeeIndex = 0
            };
            if (!Transactions.BeginMatchEntry(mode, players, 0, out var tx, out _)) return;
            Transactions.MarkMatchActive(tx.MatchId);
            ActiveMatchMode = mode;
            ActiveMatchId = tx.MatchId;
            Modals.Close(true);
            ShowScreenImmediate(ScreenId.Ludo);
            LudoView.StartMatch(cfg, tx.MatchId);
            PersistActiveMatchSnapshot();
            RefreshAllViews();
        }

        public void QuickStartSnake(int players = 2)
        {
            if (!Transactions.BeginMatchEntry(GameMode.SnakeLadder, players, 0, out var tx, out _)) return;
            Transactions.MarkMatchActive(tx.MatchId);
            ActiveMatchMode = GameMode.SnakeLadder;
            ActiveMatchId = tx.MatchId;
            Modals.Close(true);
            ShowScreenImmediate(ScreenId.SnakeLadder);
            SnakeView.StartMatch(players, true, 0, PlayerColor.Red, tx.MatchId);
            PersistActiveMatchSnapshot();
            RefreshAllViews();
        }

        /// <summary>
        /// Rematch / Restart safely charges EntryFee through MatchTransactionManager before starting a fresh
        /// MatchId — eliminating the free-coin rematch exploit while keeping UI buttons identical.
        /// </summary>
        public void RestartActiveMatch()
        {
            if (Transitions != null && Transitions.IsTransitioning) return;

            // Mark any still-running match abandoned before opening a fresh paid match
            if (!string.IsNullOrEmpty(ActiveMatchId))
            {
                Transactions.MarkMatchAbandoned(ActiveMatchId);
                Recovery.Clear();
            }

            if (ActiveMatchMode == GameMode.SnakeLadder)
            {
                int players = SnakeView.Engine.LastPlayerCount;
                int fee = SnakeView.Engine.LastEntryFee;
                bool vsAi = SnakeView.Engine.LastVsAi;
                var hCol = SnakeView.Engine.LastHumanColor;
                bool practice = SnakeView.Engine.LastIsPractice;

                if (!Transactions.BeginMatchEntry(GameMode.SnakeLadder, players, fee, out var tx, out string err, null, practice))
                {
                    SfxManager.Instance?.Play(SfxId.Invalid);
                    ShowToast(err ?? "Not enough coins for rematch!");
                    LeaveActiveMatchToLobby();
                    return;
                }

                Transactions.MarkMatchActive(tx.MatchId);
                ActiveMatchId = tx.MatchId;
                SetRunState(GameRunState.Playing);
                ShowScreenImmediate(ScreenId.SnakeLadder);
                SnakeView.StartMatch(players, vsAi, fee, hCol, tx.MatchId, null, practice);
            }
            else
            {
                var cfg = LudoView.Engine.LastConfig ?? _setupConfig;
                int fee = cfg.EntryFee;
                if (!Transactions.BeginMatchEntry(cfg.Mode, cfg.PlayerCount, fee, out var tx, out string err, null, cfg.IsPractice))
                {
                    SfxManager.Instance?.Play(SfxId.Invalid);
                    ShowToast(err ?? "Not enough coins for rematch!");
                    LeaveActiveMatchToLobby();
                    return;
                }

                Transactions.MarkMatchActive(tx.MatchId);
                ActiveMatchId = tx.MatchId;
                SetRunState(GameRunState.Playing);
                ShowScreenImmediate(ScreenId.Ludo);
                LudoView.StartMatch(cfg, tx.MatchId);
            }

            PersistActiveMatchSnapshot();
            RefreshAllViews();
        }

        public void LeaveActiveMatchToLobby()
        {
            bool wasOnline = LudoView != null && LudoView.IsOnlineMatch;
            if (wasOnline)
            {
                ActiveMatchId = string.Empty;
                _onlineOverlay?.Close();
                _ = Online?.LeaveOnlineAsync();
            }
            else if (!string.IsNullOrEmpty(ActiveMatchId))
            {
                Transactions.MarkMatchAbandoned(ActiveMatchId);
                Analytics.Track("match_abandoned", ActiveMatchId);
                ActiveMatchId = string.Empty;
            }
            Recovery.Clear();
            LudoView.StopMatch();
            SnakeView.StopMatch();
            SetRunState(GameRunState.Title);
            GoScreen(ScreenId.Lobby);
        }

        public void OnMatchFinished(string matchId, GameMode mode, List<MatchRankingEntry> rankings)
        {
            string resolvedId = !string.IsNullOrEmpty(matchId) ? matchId : ActiveMatchId;
            SetRunState(GameRunState.Ended);
            Recovery.Clear();

            bool localOwnerWon = rankings != null && rankings.Count > 0 && rankings[0].IsLocalOwner;
            int awardedPrize = 0;

            if (!string.IsNullOrEmpty(resolvedId))
            {
                // Idempotent settlement: returns false if OnMatchFinished is accidentally invoked twice!
                if (!Transactions.SettleMatch(resolvedId, localOwnerWon, out awardedPrize))
                {
                    Debug.LogWarning($"[LudoVibe] Duplicate or unknown match settlement ignored for MatchId={resolvedId}");
                    return;
                }
            }

            if (ActiveMatchId == resolvedId) ActiveMatchId = string.Empty;

            SfxManager.Instance?.Play(SfxId.Win);
            Transitions.FlashAccent(Palette.GoldBright, 0.5f, 0.25f);
            Analytics.Track("match_completed", resolvedId, new Dictionary<string, object>
            {
                ["mode"] = mode.ToString(),
                ["local_owner_won"] = localOwnerWon,
                ["awarded_coins"] = awardedPrize
            });
            Modals.OpenVictory(mode, rankings, awardedPrize, resolvedId);
            RefreshAllViews();
        }

        // Backward-compatible overload (ignores client-supplied humanPrize and delegates to idempotent settlement)
        public void OnMatchFinished(GameMode mode, List<MatchRankingEntry> rankings, int _ignoredClientPrize)
        {
            OnMatchFinished(ActiveMatchId, mode, rankings);
        }

        public void GrantCoins(int amount, string toastMsg, string idempotencyTxId = null)
        {
            State.AddCoins(amount, idempotencyTxId);
            SfxManager.Instance?.Play(SfxId.Coin);
            if (!string.IsNullOrEmpty(toastMsg)) ShowToast(toastMsg);
            RefreshAllViews();
        }

        public void BuyPack(string packName, int coins, int noAdsDays, string congratsLabel)
        {
            if (Iap == null || !Iap.IsStoreAvailable)
            {
                SfxManager.Instance?.Play(SfxId.Invalid);
                ShowToast("In-app purchases are currently unavailable.");
                return;
            }

            Iap.PurchaseProductVerified(packName, res =>
            {
                if (!res.Succeeded || string.IsNullOrEmpty(res.VerifiedReceiptId))
                {
                    SfxManager.Instance?.Play(SfxId.Invalid);
                    ShowToast(string.IsNullOrEmpty(res.FailureReason) ? "Purchase cancelled or unavailable." : res.FailureReason);
                    return;
                }
                string txId = res.VerifiedReceiptId;
                if (coins > 0) State.AddCoins(coins, $"{txId}_coins");
                if (noAdsDays > 0) State.GrantNoAdsHours(noAdsDays * 24.0, $"{txId}_noads");
                Analytics.Track("iap_completed", txId, new Dictionary<string, object>
                {
                    ["pack"] = packName,
                    ["coins"] = coins,
                    ["no_ads_days"] = noAdsDays
                });
                RefreshAllViews();
                Modals.OpenCongrats("YOU PURCHASED", congratsLabel, coins <= 0 && noAdsDays > 0);
            });
        }

        public void ClaimMatchSetupBonusCoins(Action onGranted = null)
        {
            if (_matchSetupBonusInFlight) return;
            if (!State.CanClaimMatchSetupBonus(out TimeSpan rem))
            {
                SfxManager.Instance?.Play(SfxId.Invalid);
                ShowToast($"Next +500 Bonus ready in {(int)rem.TotalMinutes}m {rem.Seconds:00}s!");
                return;
            }
            if (Ads == null || !Ads.IsRewardedReady("match_setup_500"))
            {
                SfxManager.Instance?.Play(SfxId.Invalid);
                ShowToast("Rewarded ads are currently unavailable.");
                return;
            }

            _matchSetupBonusInFlight = true;
            bool handled = false;
            Ads.ShowRewardedVerified("match_setup_500", res =>
            {
                if (handled) return;
                handled = true;
                _matchSetupBonusInFlight = false;

                if (!res.Completed || string.IsNullOrEmpty(res.VerificationToken))
                {
                    SfxManager.Instance?.Play(SfxId.Invalid);
                    ShowToast(string.IsNullOrEmpty(res.FailureReason) ? "Watch full ad to claim +500 coins." : res.FailureReason);
                    return;
                }

                if (!State.TryConsumeMatchSetupBonus(res.VerificationToken, 500, out string reason))
                {
                    SfxManager.Instance?.Play(SfxId.Invalid);
                    ShowToast(reason ?? "Bonus reward unavailable.");
                    return;
                }

                SfxManager.Instance?.Play(SfxId.Coin);
                ShowToast("+500 Bonus Coins Collected!");
                RefreshAllViews();
                onGranted?.Invoke();
            });
        }

        public void ClaimFreeShopCoins(int amount)
        {
            if (!State.CanClaimFreeShopCoins(out TimeSpan rem))
            {
                SfxManager.Instance?.Play(SfxId.Invalid);
                ShowToast($"Next Free Coins ready in {(int)rem.TotalMinutes}m {rem.Seconds:00}s!");
                return;
            }
            if (Ads == null || !Ads.IsRewardedReady("shop_free_coins"))
            {
                SfxManager.Instance?.Play(SfxId.Invalid);
                ShowToast("Rewarded ads are currently unavailable.");
                return;
            }

            bool handled = false;
            Ads.ShowRewardedVerified("shop_free_coins", res =>
            {
                if (handled) return;
                handled = true;
                if (!res.Completed || string.IsNullOrEmpty(res.VerificationToken))
                {
                    SfxManager.Instance?.Play(SfxId.Invalid);
                    ShowToast(string.IsNullOrEmpty(res.FailureReason) ? "Watch full ad to claim coins!" : res.FailureReason);
                    return;
                }
                State.MarkFreeShopCoinsClaimedNow();
                State.AddCoins(amount, $"shop_free_{res.VerificationToken}");
                RefreshAllViews();
                Modals.OpenCongrats("FREE REWARD", $"+{amount:N0} COINS", false);
            });
        }

        public void WatchNoAdsProgress()
        {
            if (Ads == null || !Ads.IsRewardedReady("remove_ads_16h"))
            {
                SfxManager.Instance?.Play(SfxId.Invalid);
                ShowToast("Rewarded ads are currently unavailable.");
                return;
            }

            bool handled = false;
            Ads.ShowRewardedVerified("remove_ads_16h", res =>
            {
                if (handled) return;
                handled = true;
                if (!res.Completed || string.IsNullOrEmpty(res.VerificationToken))
                {
                    SfxManager.Instance?.Play(SfxId.Invalid);
                    ShowToast(string.IsNullOrEmpty(res.FailureReason) ? "Watch full ad for No-Ads progress!" : res.FailureReason);
                    return;
                }
                if (!State.RecordTransactionId($"noads_ad_{res.VerificationToken}")) return;

                State.Data.NoAdsAdProgress++;
                if (State.Data.NoAdsAdProgress >= 5)
                {
                    State.Data.NoAdsAdProgress = 0;
                    State.GrantNoAdsHours(16.0);
                    RefreshAllViews();
                    Modals.OpenCongrats("AD FREE UNLOCKED", "16 HOURS NO ADS", true);
                }
                else
                {
                    State.Save();
                    SfxManager.Instance?.Play(SfxId.Coin);
                    ShowToast($"No-Ads Progress: {State.Data.NoAdsAdProgress}/5 Ads");
                    RefreshAllViews();
                }
            });
        }

        public void ToggleSound()
        {
            State.Data.SoundOn = !State.Data.SoundOn;
            State.Save();
            SfxManager.Instance?.ApplySettings(State.Data.SoundOn, State.Data.MusicVolume, State.Data.SfxVolume);
            SfxManager.Instance?.Play(SfxId.Click);
        }

        public void SetMusicVolume(float v)
        {
            State.Data.MusicVolume = Mathf.Clamp01(v);
            SfxManager.Instance?.ApplySettings(State.Data.SoundOn, State.Data.MusicVolume, State.Data.SfxVolume);
            State.Save();
        }

        public void SetSfxVolume(float v)
        {
            State.Data.SfxVolume = Mathf.Clamp01(v);
            SfxManager.Instance?.ApplySettings(State.Data.SoundOn, State.Data.MusicVolume, State.Data.SfxVolume);
            State.Save();
        }

        public void SetArenaTheme(ArenaTheme theme)
        {
            State.SetArenaTheme(theme);
            LudoView.ApplyTheme(theme);
            SfxManager.Instance?.Play(SfxId.Equip);
            ShowToast($"Arena Theme: {theme}");
        }

        public void MarkSpinClaimed() => State?.MarkDailySpinClaimedNow();
        public void ShowToast(string msg) => Transitions?.ShowToast(msg);
        public void FlashAccent(Color col) => Transitions?.FlashAccent(col);

        public void RefreshAllViews()
        {
            TimeSpan spinRem = TimeSpan.Zero;
            bool spinReady = State != null && State.CanSpinDailyNow(out spinRem);
            string shortStr = spinReady ? FormatHms(_timerShort) : FormatHms((float)spinRem.TotalSeconds);
            LobbyView?.Refresh(State, shortStr, !spinReady);
            InventoryView?.Refresh(State);
            ShopView?.Refresh(State);
            LudoView?.RefreshVisuals();
            SnakeView?.RefreshVisuals();
        }

        private bool IsInGameplayScreen() => ActiveScreen == ScreenId.Ludo || ActiveScreen == ScreenId.SnakeLadder;

        private static string FormatHms(float seconds)
        {
            int s = Mathf.Max(0, Mathf.FloorToInt(seconds));
            return $"{s / 3600:00}:{(s % 3600) / 60:00}:{s % 60:00}";
        }

        private static string FormatLongHms(float seconds)
        {
            int s = Mathf.Max(0, Mathf.FloorToInt(seconds));
            return $"{s / 3600:00}h {(s % 3600) / 60:00}m {s % 60:00}s";
        }

        private static string FormatDiwaliHms(float seconds)
        {
            int s = Mathf.Max(0, Mathf.FloorToInt(seconds));
            return $"{s / 3600:00}h : {(s % 3600) / 60:00}m : {s % 60:00}s";
        }

        private void Update()
        {
            if (State == null) return;

            // Live countdown timers
            float dt = Time.unscaledDeltaTime;
            Online?.Tick(dt);
            _timerShort  = _timerShort  > 1f ? _timerShort  - dt : 10800f;
            _timerLong   = _timerLong   > 1f ? _timerLong   - dt : 43200f;
            _timerDiwali = _timerDiwali > 1f ? _timerDiwali - dt : 86400f;

            _timerUiAccum += dt;
            if (_timerUiAccum >= 1f)
            {
                _timerUiAccum = 0f;
                bool spinReady = State.CanSpinDailyNow(out TimeSpan spinRem);
                string shortStr = spinReady ? FormatHms(_timerShort) : FormatHms((float)spinRem.TotalSeconds);
                if (LobbyView != null) LobbyView.Refresh(State, shortStr, !spinReady);
                if (Modals != null) Modals.UpdateTimers(FormatLongHms(_timerLong), FormatDiwaliHms(_timerDiwali));
            }

            // Escape / Android Back via Input System
            if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
            {
                HandleBackPress();
            }
        }

        public void HandleBackPress()
        {
            if (Modals.ActiveModal != ModalId.None)
            {
                if (Modals.ActiveModal == ModalId.Victory) { Modals.Close(true); LeaveActiveMatchToLobby(); }
                else Modals.Close();
                return;
            }
            if (IsInGameplayScreen())
            {
                OpenPauseSettings();
                return;
            }
            if (ActiveScreen != ScreenId.Lobby)
            {
                GoScreen(ScreenId.Lobby);
            }
        }
    }
}
