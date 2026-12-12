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
        private static void ResetStatics() => Instance = null;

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
        public GameRunState RunState { get; private set; } = GameRunState.Title;
        public ScreenId ActiveScreen { get; private set; } = ScreenId.Lobby;
        public GameMode ActiveMatchMode { get; private set; } = GameMode.VsComputer;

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

        private float _timerShort = 10540f;  // 02:55:40
        private float _timerLong  = 43194f;  // 11h 59m 54s
        private float _timerDiwali = 88210f; // 24h 30m 10s
        private float _timerUiAccum;
        private bool _spinClaimed;

        public event Action<GameRunState> OnRunStateChanged;

        private void Awake()
        {
            Instance = this;
            State = new GameStateManager();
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
            ShowScreenImmediate(ScreenId.Lobby);
            RefreshAllViews();
            await State.InitializeLiveServicesAsync();
            RefreshAllViews();
        }

        private void OnApplicationFocus(bool hasFocus)
        {
            if (hasFocus && State != null)
            {
                _ = State.RefreshLiveOpsFlagAsync();
            }
        }

        private void OnApplicationQuit()
        {
            State?.Save();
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
        }

        private void SetRunState(GameRunState next)
        {
            if (RunState == next) return;
            RunState = next;
            Time.timeScale = next == GameRunState.Paused ? 0f : 1f;
            OnRunStateChanged?.Invoke(next);
        }

        public void GoScreen(ScreenId screenId)
        {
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
                SetRunState(GameRunState.Title);
            else
                SetRunState(GameRunState.Playing);
        }

        public void OpenSetup(GameMode mode)
        {
            _setupConfig.Mode = mode;
            Modals.OpenMatchSetup(_setupConfig);
        }

        public void OpenModal(ModalId id)
        {
            switch (id)
            {
                case ModalId.MatchSetup:    Modals.OpenMatchSetup(_setupConfig); break;
                case ModalId.RewardRush:    Modals.OpenRewardRush(); break;
                case ModalId.DailyRewards:  Modals.OpenDailyRewards(); break;
                case ModalId.DiwaliSpecial: Modals.OpenDiwaliSpecial(); break;
                case ModalId.RenewNoAds:    Modals.OpenRenewNoAds(); break;
                case ModalId.FacebookGroup: Modals.OpenFacebookGroup(); break;
                case ModalId.CoinOffer:     Modals.OpenCoinOffer(); break;
                case ModalId.DailySpin:     Modals.OpenDailySpin(); break;
                case ModalId.Profile:       Modals.OpenProfile(); break;
                case ModalId.Settings:      Modals.OpenSettings(IsInGameplayScreen()); break;
            }
        }

        public void OpenPauseSettings()
        {
            bool inMatch = IsInGameplayScreen();
            if (inMatch) SetRunState(GameRunState.Paused);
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
            int fee = cfg.EntryFee;
            if (!State.SpendCoins(fee))
            {
                ShowToast("Not enough coins! Tap GET +500 or lower Entry Fee.");
                return;
            }

            ActiveMatchMode = cfg.Mode;
            Modals.Close(true);

            Transitions.CrossFade(() =>
            {
                if (cfg.Mode == GameMode.SnakeLadder)
                {
                    ShowScreenImmediate(ScreenId.SnakeLadder);
                    SnakeView.StartMatch(cfg.PlayerCount, true, fee);
                }
                else
                {
                    ShowScreenImmediate(ScreenId.Ludo);
                    LudoView.StartMatch(cfg);
                }
                RefreshAllViews();
            });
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
            ActiveMatchMode = mode;
            Modals.Close(true);
            ShowScreenImmediate(ScreenId.Ludo);
            LudoView.StartMatch(cfg);
            RefreshAllViews();
        }

        public void QuickStartSnake(int players = 2)
        {
            ActiveMatchMode = GameMode.SnakeLadder;
            Modals.Close(true);
            ShowScreenImmediate(ScreenId.SnakeLadder);
            SnakeView.StartMatch(players, true, 100);
            RefreshAllViews();
        }

        public void RestartActiveMatch()
        {
            SetRunState(GameRunState.Playing);
            if (ActiveMatchMode == GameMode.SnakeLadder)
            {
                ShowScreenImmediate(ScreenId.SnakeLadder);
                SnakeView.RestartMatch();
            }
            else
            {
                ShowScreenImmediate(ScreenId.Ludo);
                LudoView.RestartMatch();
            }
            RefreshAllViews();
        }

        public void LeaveActiveMatchToLobby()
        {
            LudoView.StopMatch();
            SnakeView.StopMatch();
            SetRunState(GameRunState.Title);
            GoScreen(ScreenId.Lobby);
        }

        public void OnMatchFinished(GameMode mode, List<MatchRankingEntry> rankings, int humanPrize)
        {
            SetRunState(GameRunState.Ended);
            bool humanWon = rankings.Count > 0 && rankings[0].IsHuman;
            State.RecordMatchResult(humanWon);
            if (humanPrize > 0) State.AddCoins(humanPrize);
            SfxManager.Instance?.Play(SfxId.Win);
            Transitions.FlashAccent(Palette.GoldBright, 0.5f, 0.25f);
            Modals.OpenVictory(mode, rankings, humanPrize);
            RefreshAllViews();
        }

        public void GrantCoins(int amount, string toastMsg)
        {
            State.AddCoins(amount);
            SfxManager.Instance?.Play(SfxId.Coin);
            if (!string.IsNullOrEmpty(toastMsg)) ShowToast(toastMsg);
            RefreshAllViews();
        }

        public void BuyPack(string packName, int coins, int noAdsDays, string congratsLabel)
        {
            if (coins > 0) State.AddCoins(coins);
            if (noAdsDays > 0)
            {
                State.Data.NoAdsDays += noAdsDays;
                State.Save();
            }
            RefreshAllViews();
            Modals.OpenCongrats("YOU PURCHASED", congratsLabel, coins <= 0 && noAdsDays > 0);
        }

        public void ClaimFreeShopCoins(int amount)
        {
            State.AddCoins(amount);
            RefreshAllViews();
            Modals.OpenCongrats("FREE REWARD", $"+{amount:N0} COINS", false);
        }

        public void WatchNoAdsProgress()
        {
            State.Data.NoAdsAdProgress++;
            if (State.Data.NoAdsAdProgress >= 5)
            {
                State.Data.NoAdsAdProgress = 0;
                State.Data.NoAdsDays += 1;
                State.Save();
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
            ShowToast($"Arena Theme: {theme}");
        }

        public void MarkSpinClaimed() => _spinClaimed = true;
        public void ShowToast(string msg) => Transitions?.ShowToast(msg);
        public void FlashAccent(Color col) => Transitions?.FlashAccent(col);

        public void RefreshAllViews()
        {
            string shortStr = FormatHms(_timerShort);
            LobbyView?.Refresh(State, shortStr, _spinClaimed);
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
            _timerShort  = _timerShort  > 1f ? _timerShort  - dt : 10800f;
            _timerLong   = _timerLong   > 1f ? _timerLong   - dt : 43200f;
            _timerDiwali = _timerDiwali > 1f ? _timerDiwali - dt : 86400f;

            _timerUiAccum += dt;
            if (_timerUiAccum >= 1f)
            {
                _timerUiAccum = 0f;
                if (LobbyView != null) LobbyView.Refresh(State, FormatHms(_timerShort), _spinClaimed);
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
