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

        public GameStateManager State { get; private set; }
        public GameRunState RunState { get; private set; } = GameRunState.Title;
        public ScreenId ActiveScreen { get; private set; } = ScreenId.Lobby;
        public GameMode ActiveMatchMode { get; private set; } = GameMode.VsComputer;

        public LobbyScreenView LobbyView { get; private set; }
        public InventoryScreenView InventoryView { get; private set; }
        public ShopScreenView ShopView { get; private set; }
        public LudoBoardView LudoView { get; private set; }
        public SnakeBoardView SnakeView { get; private set; }
        public ModalManager Modals { get; private set; }
        public ScreenTransitionOverlay Transitions { get; private set; }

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
            EnsureAudioManager();
            SfxManager.Instance.ApplySettings(State.Data.SoundOn, State.Data.MusicVolume, State.Data.SfxVolume);
            BuildFullViewportUi();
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

        private void EnsureAudioManager()
        {
            if (SfxManager.Instance != null) return;
            var existing = FindAnyObjectByType<SfxManager>();
            if (existing != null) return;
            var go = new GameObject("SfxManager");
            go.AddComponent<SfxManager>();
        }

        private void BuildFullViewportUi()
        {
            if (rootCanvas == null)
                rootCanvas = FindAnyObjectByType<Canvas>();

            Transform canvasTf = rootCanvas.transform;
            for (int i = canvasTf.childCount - 1; i >= 0; i--)
                Destroy(canvasTf.GetChild(i).gameObject);

            // Outer desktop stage backdrop (visible on 16:9 screens around portrait chassis)
            var stageBg = UiKit.CreateImage("DesktopStageBg", canvasTf,
                LudoArtFactory.GetRadialBgSprite("bg_stage", Palette.Hex("#15347A"), Palette.Hex("#071638"), Palette.StageDark),
                Color.white);
            UiKit.StretchFill(stageBg.rectTransform);
            UiKit.CreatePatternBackground(stageBg.rectTransform);

            // Portrait 1080x1920 Phone Chassis centered over the Expand-scaled Canvas
            // (fills 100% on 9:16 phones, sits cleanly framed on 16:9 desktop with zero layout squashing)
            var chassisBorder = UiKit.CreatePanel("PortraitFrameShadow", canvasTf, "navy", false);
            UiKit.SetAnchor(chassisBorder.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1108f, 1948f));

            var chassis = UiKit.CreateRect("PortraitViewport", canvasTf);
            UiKit.SetAnchor(chassis, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1080f, 1920f));

            var chassisFrame = chassis.gameObject.AddComponent<UnityEngine.UI.Image>();
            chassisFrame.color = Palette.DeepNavy;
            chassisFrame.raycastTarget = false;
            chassis.gameObject.AddComponent<UnityEngine.UI.RectMask2D>();

            // Build all 5 screens
            RectTransform MakeScreenHost(ScreenId id)
            {
                var rt = UiKit.CreateRect($"Screen_{id}", chassis);
                UiKit.StretchFill(rt);
                _screens[id] = rt.gameObject;
                return rt;
            }

            var lobbyRt = MakeScreenHost(ScreenId.Lobby);
            LobbyView = lobbyRt.gameObject.AddComponent<LobbyScreenView>();
            LobbyView.Build(this, lobbyRt);

            var invRt = MakeScreenHost(ScreenId.Inventory);
            InventoryView = invRt.gameObject.AddComponent<InventoryScreenView>();
            InventoryView.Build(this, invRt);

            var shopRt = MakeScreenHost(ScreenId.Shop);
            ShopView = shopRt.gameObject.AddComponent<ShopScreenView>();
            ShopView.Build(this, shopRt);

            var ludoRt = MakeScreenHost(ScreenId.Ludo);
            LudoView = ludoRt.gameObject.AddComponent<LudoBoardView>();
            LudoView.Build(this, ludoRt);

            var snakeRt = MakeScreenHost(ScreenId.SnakeLadder);
            SnakeView = snakeRt.gameObject.AddComponent<SnakeBoardView>();
            SnakeView.Build(this, snakeRt);

            // Modals Layer
            var modalHost = UiKit.CreateRect("ModalsLayer", chassis);
            UiKit.StretchFill(modalHost);
            Modals = modalHost.gameObject.AddComponent<ModalManager>();
            Modals.Build(this, modalHost);

            // Screen Transitions, Milestone Flash, and Toast Layer
            var fxHost = UiKit.CreateRect("TransitionsLayer", chassis);
            UiKit.StretchFill(fxHost);
            Transitions = fxHost.gameObject.AddComponent<ScreenTransitionOverlay>();
            Transitions.Build(fxHost);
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
