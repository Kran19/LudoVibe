using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace LudoVibe
{
    /// <summary>
    /// Runtime UI overlay for Online Private Ludo Rooms (Home -> Create/Join -> Room Lobby -> Reconnect/Abort).
    /// Created dynamically inside portraitViewport so Assets/Scenes/Main.unity remains 100% untouched.
    /// </summary>
    public sealed class OnlineRoomOverlay : MonoBehaviour
    {
        private LudoVibeApp _app;
        private OnlineMatchCoordinator _online;

        private GameObject _backdropGo;
        private RectTransform _panelBox;
        private GameObject _reconnectBannerGo;
        private TextMeshProUGUI _reconnectBannerTxt;

        private bool _showingLobby;
        private int _selectedCapacity = 4;
        private bool _localReady;
        private string _statusMessage = string.Empty;
        private Color _statusColor = Palette.TextSoftBlue;

        private TMP_InputField _codeInput;
        private TextMeshProUGUI _lobbyCodeText;
        private TextMeshProUGUI _lobbyStatusText;
        private UnityEngine.UI.Button _readyBtn;
        private TextMeshProUGUI _readyBtnTxt;
        private UnityEngine.UI.Button _startBtn;
        private readonly List<RectTransform> _seatRows = new List<RectTransform>(4);

        public bool IsOpen => _backdropGo != null && _backdropGo.activeSelf;

        public void Build(RectTransform portraitViewport)
        {
            var bg = UiKit.CreateImage("OnlineOverlayBackdrop", portraitViewport, null, new Color(0.02f, 0.06f, 0.18f, 0.86f), true);
            UiKit.StretchFill(bg.rectTransform);
            _backdropGo = bg.gameObject;

            _panelBox = UiKit.CreateRect("OnlinePanelHost", bg.transform);
            UiKit.SetAnchor(_panelBox, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(960f, 1340f));
            _backdropGo.SetActive(false);

            // Non-blocking in-match reconnect banner (top strip during Reconnecting / SyncingSnapshot)
            var banner = UiKit.CreatePanel("OnlineReconnectBanner", portraitViewport, "red", false);
            UiKit.SetAnchor(banner.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -138f), new Vector2(880f, 76f));
            _reconnectBannerTxt = UiKit.CreateText("Txt", banner.transform, "RECONNECTING TO ROOM... INPUT LOCKED", 28f, Color.white, TextAlignmentOptions.Center, FontStyles.Bold, TextStroke.Small);
            UiKit.StretchFill(_reconnectBannerTxt.rectTransform, 14f, 14f, 4f, 4f);
            _reconnectBannerGo = banner.gameObject;
            _reconnectBannerGo.SetActive(false);
        }

        public void BindRuntime(LudoVibeApp app, OnlineMatchCoordinator online)
        {
            _app = app;
            _online = online;
            if (_online != null)
            {
                _online.OnStateChanged -= HandleOnlineStateChanged;
                _online.OnStateChanged += HandleOnlineStateChanged;
                _online.OnRosterUpdated -= HandleRosterUpdated;
                _online.OnRosterUpdated += HandleRosterUpdated;
                _online.OnOnlineError -= HandleOnlineError;
                _online.OnOnlineError += HandleOnlineError;
            }
        }

        public void OpenHome()
        {
            if (_backdropGo == null) return;
            _showingLobby = false;
            _localReady = false;
            _statusMessage = string.Empty;
            _backdropGo.SetActive(true);
            transform.SetAsLastSibling();
            _backdropGo.transform.SetAsLastSibling();
            RebuildHomeView();
        }

        public void OpenRoomLobby()
        {
            if (_backdropGo == null) return;
            _showingLobby = true;
            _backdropGo.SetActive(true);
            _backdropGo.transform.SetAsLastSibling();
            RebuildRoomLobbyView();
        }

        public void ShowAbortModal(string reason)
        {
            if (_backdropGo == null) return;
            if (_reconnectBannerGo != null) _reconnectBannerGo.SetActive(false);
            _showingLobby = false;
            _backdropGo.SetActive(true);
            _backdropGo.transform.SetAsLastSibling();
            RebuildAbortView(reason);
        }

        public void Close()
        {
            if (_backdropGo != null) _backdropGo.SetActive(false);
            if (_reconnectBannerGo != null) _reconnectBannerGo.SetActive(false);
        }

        private void ClearHost()
        {
            for (int i = _panelBox.childCount - 1; i >= 0; i--)
                Destroy(_panelBox.GetChild(i).gameObject);
            _seatRows.Clear();
            _readyBtn = null;
            _readyBtnTxt = null;
            _startBtn = null;
            _lobbyCodeText = null;
            _lobbyStatusText = null;
            _codeInput = null;
        }

        private void RebuildHomeView()
        {
            ClearHost();
            var card = UiKit.CreatePanel("OnlineHomeCard", _panelBox, "navy", false);
            UiKit.StretchFill(card.rectTransform, 0f, 0f, 30f, 30f);
            UiKit.CreateCloseButton(_panelBox, () => Close(), new Vector2(-12f, -38f));

            var ribbon = UiKit.CreateRedRibbon("OnlineRibbon", _panelBox, "ONLINE LUDO", 760f, 132f, 48f);
            UiKit.SetAnchor(ribbon, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 0.5f), new Vector2(0f, -44f), new Vector2(760f, 132f));

            var badge = UiKit.CreatePanel("FriendlyBadge", card.transform, "pill", false);
            UiKit.SetAnchor(badge.rectTransform, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0f, -124f), new Vector2(720f, 68f));
            var badgeTxt = UiKit.CreateText("Txt", badge.transform, "PRIVATE ROOMS  •  ZERO COINS  •  2-4 PLAYERS", 26f, Palette.GoldBright, TextAlignmentOptions.Center, FontStyles.Bold, TextStroke.Small);
            UiKit.StretchFill(badgeTxt.rectTransform, 12f, 12f, 4f, 4f);

            // Section 1: Create Private Room + 2P/3P/4P capacity
            var createLbl = UiKit.CreateText("CreateLbl", card.transform, "CREATE PRIVATE ROOM", 32f, Palette.TextSoftBlue, TextAlignmentOptions.Center, FontStyles.Bold, TextStroke.Small);
            UiKit.SetAnchor(createLbl.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0f, -220f), new Vector2(0, 50f));

            var capRow = UiKit.CreateRect("CapRow", card.transform);
            UiKit.SetAnchor(capRow, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0f, -284f), new Vector2(760f, 108f));
            var hlg = capRow.gameObject.AddComponent<HorizontalLayoutGroup>();
            hlg.spacing = 24f; hlg.childControlWidth = true; hlg.childControlHeight = true; hlg.childForceExpandWidth = true; hlg.childForceExpandHeight = true;

            int[] caps = { 2, 3, 4 };
            foreach (int c in caps)
            {
                int cap = c;
                UiKit.CreateGlossyButton($"Cap_{c}P", capRow, $"{c} PLAYERS", _selectedCapacity == cap ? "orange" : "dark", 30f, () =>
                {
                    _selectedCapacity = cap;
                    RebuildHomeView();
                });
            }

            var createBtn = UiKit.CreateGlossyButton("CreateRoomBtn", card.transform, "CREATE ROOM", "green", 40f, () => OnCreateClicked());
            UiKit.SetAnchor(createBtn.GetComponent<RectTransform>(), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0f, -418f), new Vector2(760f, 126f));

            // Divider
            var div = UiKit.CreateImage("Div", card.transform, null, Palette.Hex("#48C2FF", 0.28f));
            UiKit.SetAnchor(div.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0f, -576f), new Vector2(-80f, 3f));

            // Section 2: Join Private Room by Code
            var joinLbl = UiKit.CreateText("JoinLbl", card.transform, "JOIN WITH ROOM CODE", 32f, Palette.TextSoftBlue, TextAlignmentOptions.Center, FontStyles.Bold, TextStroke.Small);
            UiKit.SetAnchor(joinLbl.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0f, -608f), new Vector2(0, 50f));

            var codeRow = UiKit.CreateRect("CodeRow", card.transform);
            UiKit.SetAnchor(codeRow, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0f, -674f), new Vector2(760f, 114f));

            var inputBg = UiKit.CreatePanel("CodeInputBg", codeRow, "pill", true);
            UiKit.SetAnchor(inputBg.rectTransform, new Vector2(0, 0.5f), new Vector2(0.73f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-12f, 110f));
            _codeInput = inputBg.gameObject.AddComponent<TMP_InputField>();
            _codeInput.characterLimit = OnlineProtocolVersion.MaxRoomCodeLength;
            _codeInput.contentType = TMP_InputField.ContentType.Alphanumeric;

            var textArea = UiKit.CreateRect("TextArea", inputBg.transform);
            UiKit.StretchFill(textArea, 20f, 20f, 12f, 12f);
            var placeholder = UiKit.CreateText("Placeholder", textArea, "ENTER ROOM CODE", 30f, new Color(0.65f, 0.78f, 1f, 0.5f), TextAlignmentOptions.Center, FontStyles.Bold, TextStroke.None);
            UiKit.StretchFill(placeholder.rectTransform);
            var inputTxt = UiKit.CreateText("Text", textArea, string.Empty, 40f, Palette.GoldBright, TextAlignmentOptions.Center, FontStyles.Bold, TextStroke.Small);
            UiKit.StretchFill(inputTxt.rectTransform);
            _codeInput.textViewport = textArea;
            _codeInput.textComponent = inputTxt;
            _codeInput.placeholder = placeholder;

            var pasteBtn = UiKit.CreateGlossyButton("PasteCodeBtn", codeRow, "PASTE", "blue", 28f, () =>
            {
                string clip = (GUIUtility.systemCopyBuffer ?? string.Empty).Trim().ToUpperInvariant();
                if (_codeInput != null && !string.IsNullOrEmpty(clip))
                    _codeInput.text = clip.Length > OnlineProtocolVersion.MaxRoomCodeLength ? clip.Substring(0, OnlineProtocolVersion.MaxRoomCodeLength) : clip;
            });
            UiKit.SetAnchor(pasteBtn.GetComponent<RectTransform>(), new Vector2(0.75f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-6f, 108f));

            var joinBtn = UiKit.CreateGlossyButton("JoinRoomBtn", card.transform, "JOIN ROOM", "gold_white", 42f, () => OnJoinClicked());
            UiKit.SetAnchor(joinBtn.GetComponent<RectTransform>(), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0f, -820f), new Vector2(760f, 132f));

            _lobbyStatusText = UiKit.CreateText("StatusTxt", card.transform, _statusMessage, 28f, _statusColor, TextAlignmentOptions.Center, FontStyles.Bold, TextStroke.Small);
            UiKit.SetAnchor(_lobbyStatusText.rectTransform, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 0), new Vector2(0f, 52f), new Vector2(-60f, 110f));
        }

        private void RebuildRoomLobbyView()
        {
            ClearHost();
            var card = UiKit.CreatePanel("RoomLobbyCard", _panelBox, "navy", false);
            UiKit.StretchFill(card.rectTransform, 0f, 0f, 20f, 20f);

            var ribbon = UiKit.CreateRedRibbon("RoomRibbon", _panelBox, "PRIVATE ROOM", 760f, 130f, 46f);
            UiKit.SetAnchor(ribbon, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 0.5f), new Vector2(0f, -34f), new Vector2(760f, 130f));

            // Room Code Banner + Copy + Share
            var codePanel = UiKit.CreatePanel("RoomCodePanel", card.transform, "pill", false);
            UiKit.SetAnchor(codePanel.rectTransform, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0f, -112f), new Vector2(820f, 126f));

            string code = _online?.Sessions?.RoomCode ?? "------";
            _lobbyCodeText = UiKit.CreateText("CodeTxt", codePanel.transform, $"CODE:  <color=#FFE629>{code}</color>", 44f, Color.white, TextAlignmentOptions.Left, FontStyles.Bold, TextStroke.Medium);
            UiKit.SetAnchor(_lobbyCodeText.rectTransform, new Vector2(0, 0.5f), new Vector2(0.58f, 0.5f), new Vector2(0, 0.5f), new Vector2(28f, 0f), new Vector2(0, 80f));

            var copyBtn = UiKit.CreateGlossyButton("CopyCodeBtn", codePanel.transform, "COPY", "blue", 26f, () =>
            {
                string rc = _online?.Sessions?.RoomCode ?? string.Empty;
                GUIUtility.systemCopyBuffer = rc;
                _app?.ShowToast($"Copied room code: {rc}");
            });
            UiKit.SetAnchor(copyBtn.GetComponent<RectTransform>(), new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-182f, 0f), new Vector2(146f, 84f));

            var shareBtn = UiKit.CreateGlossyButton("ShareCodeBtn", codePanel.transform, "INVITE", "gold", 26f, () =>
            {
                string rc = _online?.Sessions?.RoomCode ?? string.Empty;
                GUIUtility.systemCopyBuffer = $"Join my Ludo Vibe online match! Room Code: {rc}";
                _app?.ShowToast("Invite link text copied to clipboard!");
            });
            UiKit.SetAnchor(shareBtn.GetComponent<RectTransform>(), new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-20f, 0f), new Vector2(146f, 84f));

            // 4 Seat Rows
            var seatsHost = UiKit.CreateRect("SeatsHost", card.transform);
            UiKit.SetAnchor(seatsHost, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0f, -264f), new Vector2(820f, 540f));
            var vlg = seatsHost.gameObject.AddComponent<VerticalLayoutGroup>();
            vlg.spacing = 16f; vlg.childControlWidth = true; vlg.childControlHeight = false; vlg.childForceExpandWidth = true;

            for (int i = 0; i < 4; i++)
            {
                var row = UiKit.CreateRect($"SeatRow_{i}", seatsHost);
                row.sizeDelta = new Vector2(0f, 118f);
                _seatRows.Add(row);
            }

            _lobbyStatusText = UiKit.CreateText("LobbyStatusTxt", card.transform, _statusMessage, 27f, _statusColor, TextAlignmentOptions.Center, FontStyles.Bold, TextStroke.Small);
            UiKit.SetAnchor(_lobbyStatusText.rectTransform, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 0), new Vector2(0f, 296f), new Vector2(-60f, 56f));

            // Ready + Start buttons
            var actionRow = UiKit.CreateRect("ActionRow", card.transform);
            UiKit.SetAnchor(actionRow, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0f, 152f), new Vector2(820f, 120f));
            var ah = actionRow.gameObject.AddComponent<HorizontalLayoutGroup>();
            ah.spacing = 24f; ah.childControlWidth = true; ah.childControlHeight = true; ah.childForceExpandWidth = true; ah.childForceExpandHeight = true;

            _readyBtn = UiKit.CreateGlossyButton("ReadyBtn", actionRow, _localReady ? "READY ✓" : "TAP READY", _localReady ? "green" : "blue", 34f, () => OnToggleReadyClicked());
            _readyBtnTxt = _readyBtn.GetComponentInChildren<TextMeshProUGUI>();

            if (_online != null && _online.Sessions.IsHost)
                _startBtn = UiKit.CreateGlossyButton("StartOnlineBtn", actionRow, "START MATCH", "gold_white", 34f, () => OnStartMatchClicked());

            var leaveBtn = UiKit.CreateGlossyButton("LeaveRoomBtn", card.transform, "LEAVE ROOM", "red", 32f, () => OnLeaveRoomClicked());
            UiKit.SetAnchor(leaveBtn.GetComponent<RectTransform>(), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0f, 28f), new Vector2(560f, 98f));

            RefreshRoomLobbySeats();
        }

        private void RebuildAbortView(string reason)
        {
            ClearHost();
            var card = UiKit.CreatePanel("AbortCard", _panelBox, "navy", false);
            UiKit.SetAnchor(card.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(840f, 640f));

            var ribbon = UiKit.CreateRedRibbon("AbortRibbon", card.transform, "MATCH ENDED", 740f, 126f, 44f);
            UiKit.SetAnchor(ribbon, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(740f, 126f));

            var msg = UiKit.CreateText("AbortMsg", card.transform,
                $"{(string.IsNullOrEmpty(reason) ? "Host disconnected from the match." : reason)}\n\n<size=24><color=#B8DCFF>Friendly match aborted cleanly — no coins or stats changed.</color></size>",
                34f, Color.white, TextAlignmentOptions.Center, FontStyles.Bold, TextStroke.Small);
            UiKit.SetAnchor(msg.rectTransform, new Vector2(0, 0.5f), new Vector2(1, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 18f), new Vector2(-72f, 260f));

            var okBtn = UiKit.CreateGlossyButton("AbortOkBtn", card.transform, "RETURN TO LOBBY", "green", 36f, async () =>
            {
                Close();
                if (_online != null) await _online.LeaveOnlineAsync();
                _app?.LeaveActiveMatchToLobby();
            });
            UiKit.SetAnchor(okBtn.GetComponent<RectTransform>(), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0f, 48f), new Vector2(620f, 114f));
        }

        private void RefreshRoomLobbySeats()
        {
            var roster = _online?.Sessions?.CurrentRoster;
            if (roster == null) return;

            if (_lobbyCodeText != null)
                _lobbyCodeText.text = $"CODE:  <color=#FFE629>{_online.Sessions.RoomCode}</color>";

            int cap = Mathf.Clamp(roster.Capacity, 2, 4);
            PlayerColor[] slotColors = MultiplayerSessionService.GetSeatColors(cap);

            for (int i = 0; i < _seatRows.Count; i++)
            {
                var row = _seatRows[i];
                for (int c = row.childCount - 1; c >= 0; c--)
                    Destroy(row.GetChild(c).gameObject);

                bool withinCap = i < cap;
                row.gameObject.SetActive(withinCap);
                if (!withinCap) continue;

                var seat = i < roster.Seats.Count ? roster.Seats[i] : null;
                var panel = UiKit.CreatePanel("Bg", row, seat != null ? (seat.IsReady ? "green" : "pill") : "dark", false);
                UiKit.StretchFill(panel.rectTransform);

                PlayerColor col = seat != null ? seat.Color : (i < slotColors.Length ? slotColors[i] : PlayerColor.Red);
                var tok = UiKit.CreateImage("ColorTok", panel.transform, LudoArtFactory.GetTokenSprite("pin", col), Color.white);
                UiKit.SetAnchor(tok.rectTransform, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(22f, 0f), new Vector2(66f, 66f));
                tok.preserveAspect = true;

                if (seat != null)
                {
                    string hostTag = seat.IsHost ? " [HOST]" : string.Empty;
                    var nm = UiKit.CreateText("Name", panel.transform, $"{seat.DisplayName}{hostTag}", 31f, Color.white, TextAlignmentOptions.Left, FontStyles.Bold, TextStroke.Small);
                    UiKit.SetAnchor(nm.rectTransform, new Vector2(0, 0.5f), new Vector2(0.72f, 0.5f), new Vector2(0, 0.5f), new Vector2(106f, 0f), new Vector2(0, 64f));

                    string stateLbl = !seat.IsConnected ? "OFFLINE" : (seat.IsReady ? "READY" : "WAITING");
                    Color stateCol = !seat.IsConnected ? Palette.HighlightRed : (seat.IsReady ? Palette.HighlightGreen : Palette.GoldBright);
                    var st = UiKit.CreateText("ReadyState", panel.transform, stateLbl, 26f, stateCol, TextAlignmentOptions.Right, FontStyles.Bold, TextStroke.Small);
                    UiKit.SetAnchor(st.rectTransform, new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-26f, 0f), new Vector2(180f, 54f));
                }
                else
                {
                    var empty = UiKit.CreateText("Empty", panel.transform, $"Open Seat ({col}) — Waiting for friend...", 25f, new Color(0.75f, 0.85f, 1f, 0.65f), TextAlignmentOptions.Left, FontStyles.Bold, TextStroke.None);
                    UiKit.SetAnchor(empty.rectTransform, new Vector2(0, 0.5f), new Vector2(1, 0.5f), new Vector2(0, 0.5f), new Vector2(106f, 0f), new Vector2(-130f, 54f));
                }
            }

            if (_startBtn != null && _online != null && _online.Sessions.IsHost)
            {
                bool canStart = _online.Sessions.CanHostStartMatch(out string why);
                _startBtn.interactable = canStart;
                if (_lobbyStatusText != null)
                {
                    _lobbyStatusText.text = canStart ? "All players ready — tap START MATCH!" : why;
                    _lobbyStatusText.color = canStart ? Palette.HighlightGreen : Palette.GoldBright;
                }
            }
            else if (_lobbyStatusText != null)
            {
                _lobbyStatusText.text = _localReady ? "Ready! Waiting for host to start..." : "Tap READY when you're set to play.";
                _lobbyStatusText.color = Palette.TextSoftBlue;
            }
        }

        private async void OnCreateClicked()
        {
            if (_online == null) return;
            SetInlineStatus("Creating private room via Relay...", Palette.GoldBright);
            var res = await _online.CreatePrivateRoomAsync(_selectedCapacity);
            if (res.Succeeded)
            {
                _localReady = false;
                OpenRoomLobby();
            }
            else
            {
                SetInlineStatus(res.Message, Palette.HighlightRed);
            }
        }

        private async void OnJoinClicked()
        {
            if (_online == null) return;
            string code = _codeInput != null ? _codeInput.text : string.Empty;
            SetInlineStatus("Connecting to room...", Palette.GoldBright);
            var res = await _online.JoinPrivateRoomAsync(code);
            if (res.Succeeded)
            {
                _localReady = false;
                OpenRoomLobby();
            }
            else
            {
                SetInlineStatus(res.Message, Palette.HighlightRed);
            }
        }

        private async void OnToggleReadyClicked()
        {
            if (_online == null) return;
            _localReady = !_localReady;
            if (_readyBtnTxt != null) _readyBtnTxt.text = _localReady ? "READY ✓" : "TAP READY";
            if (_readyBtn != null)
                _readyBtn.GetComponent<UnityEngine.UI.Image>().sprite = LudoArtFactory.GetButtonSprite(_localReady ? "green" : "blue");

            var res = await _online.SetReadyAsync(_localReady);
            if (!res.Succeeded)
            {
                _localReady = !_localReady;
                SetInlineStatus(res.Message, Palette.HighlightRed);
            }
        }

        private async void OnStartMatchClicked()
        {
            if (_online == null) return;
            SetInlineStatus("Starting authoritative match...", Palette.GoldBright);
            var res = await _online.StartOnlineMatchAsync();
            if (!res.Succeeded)
                SetInlineStatus(res.Message, Palette.HighlightRed);
        }

        private async void OnLeaveRoomClicked()
        {
            Close();
            if (_online != null) await _online.LeaveOnlineAsync();
        }

        private void SetInlineStatus(string msg, Color col)
        {
            _statusMessage = msg ?? string.Empty;
            _statusColor = col;
            if (_lobbyStatusText != null)
            {
                _lobbyStatusText.text = _statusMessage;
                _lobbyStatusText.color = _statusColor;
            }
        }

        private void HandleRosterUpdated(OnlineLobbyRosterPayload roster)
        {
            if (_showingLobby && IsOpen)
                RefreshRoomLobbySeats();
        }

        private void HandleOnlineStateChanged(OnlineMatchState next)
        {
            if (_reconnectBannerGo != null)
                _reconnectBannerGo.SetActive(next == OnlineMatchState.Reconnecting);

            if (next == OnlineMatchState.Playing)
            {
                _showingLobby = false;
                if (_backdropGo != null) _backdropGo.SetActive(false);
            }
            else if (next == OnlineMatchState.Aborted)
            {
                ShowAbortModal(_online?.LastStatusMessage);
            }
        }

        private void HandleOnlineError(string msg)
        {
            SetInlineStatus(msg, Palette.HighlightRed);
            _app?.ShowToast(msg);
        }
    }
}
