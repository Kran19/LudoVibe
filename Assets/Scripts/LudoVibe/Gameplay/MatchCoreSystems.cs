using System;
using System.Collections.Generic;
using UnityEngine;

namespace LudoVibe
{
    // ==================== COMMAND & VALIDATION ====================

    public enum GameCommandType
    {
        RollDice = 0,
        PickToken = 1,
        TimeoutAutoAction = 2,
        Forfeit = 3
    }

    [Serializable]
    public struct GameCommand
    {
        public string CommandId;
        public string MatchId;
        public int TurnNumber;
        public int ExpectedStateVersion;
        public PlayerColor ActorColor;
        public GameCommandType Type;
        public int TokenIndex;
        [NonSerialized] public int? ForcedDiceValue; // Ignored by authoritative servers; allowed only in local/deterministic tests

        public static GameCommand CreateRoll(string matchId, int turnNumber, int stateVersion, PlayerColor actor, int? forcedDice = null, string commandId = null)
        {
            return new GameCommand
            {
                CommandId = string.IsNullOrEmpty(commandId) ? Guid.NewGuid().ToString("N") : commandId,
                MatchId = matchId ?? string.Empty,
                TurnNumber = turnNumber,
                ExpectedStateVersion = stateVersion,
                ActorColor = actor,
                Type = GameCommandType.RollDice,
                TokenIndex = -1,
                ForcedDiceValue = forcedDice
            };
        }

        public static GameCommand CreatePickToken(string matchId, int turnNumber, int stateVersion, PlayerColor actor, int tokenIndex, string commandId = null)
        {
            return new GameCommand
            {
                CommandId = string.IsNullOrEmpty(commandId) ? Guid.NewGuid().ToString("N") : commandId,
                MatchId = matchId ?? string.Empty,
                TurnNumber = turnNumber,
                ExpectedStateVersion = stateVersion,
                ActorColor = actor,
                Type = GameCommandType.PickToken,
                TokenIndex = tokenIndex
            };
        }
    }

    public readonly struct CommandValidationResult
    {
        public readonly bool IsValid;
        public readonly string Reason;

        public CommandValidationResult(bool isValid, string reason = null)
        {
            IsValid = isValid;
            Reason = reason ?? string.Empty;
        }

        public static CommandValidationResult Ok => new CommandValidationResult(true);
        public static CommandValidationResult Fail(string reason) => new CommandValidationResult(false, reason);
    }

    /// <summary>
    /// Unified single command gate rejecting duplicate CommandIds, wrong-phase inputs, out-of-turn commands,
    /// inputs during pause/modals/animations, stale StateVersion commands, and illegal token selections.
    /// </summary>
    public sealed class GameCommandValidator
    {
        private const int MaxTrackedCommandIds = 256;
        private readonly HashSet<string> _seenCommands = new HashSet<string>();
        private readonly Queue<string> _commandOrder = new Queue<string>();

        public void Reset()
        {
            _seenCommands.Clear();
            _commandOrder.Clear();
        }

        public bool IsDuplicate(string commandId) =>
            !string.IsNullOrEmpty(commandId) && _seenCommands.Contains(commandId);

        public void MarkProcessed(string commandId)
        {
            if (string.IsNullOrEmpty(commandId) || !_seenCommands.Add(commandId)) return;
            _commandOrder.Enqueue(commandId);
            while (_commandOrder.Count > MaxTrackedCommandIds)
                _seenCommands.Remove(_commandOrder.Dequeue());
        }

        public CommandValidationResult ValidateLudoCommand(
            LudoEngine engine,
            GameCommand cmd,
            GameRunState runState,
            ModalId activeModal,
            bool isAnimating,
            bool enforceHumanOnly = false,
            bool checkStateVersion = false)
        {
            if (engine == null || !engine.IsActive)
                return CommandValidationResult.Fail("Match is not active.");
            if (runState != GameRunState.Playing)
                return CommandValidationResult.Fail($"Input blocked in RunState {runState}.");
            if (activeModal != ModalId.None)
                return CommandValidationResult.Fail($"Input blocked while modal {activeModal} is open.");
            if (isAnimating)
                return CommandValidationResult.Fail("Animation in progress.");
            if (!string.IsNullOrEmpty(cmd.CommandId) && _seenCommands.Contains(cmd.CommandId))
                return CommandValidationResult.Fail("Duplicate command rejected.");
            if (!string.IsNullOrEmpty(cmd.MatchId) && !string.IsNullOrEmpty(engine.MatchId) && cmd.MatchId != engine.MatchId)
                return CommandValidationResult.Fail("MatchId mismatch.");
            if (checkStateVersion && cmd.ExpectedStateVersion > 0 && cmd.ExpectedStateVersion != engine.StateVersion)
                return CommandValidationResult.Fail($"Stale state version {cmd.ExpectedStateVersion} (expected {engine.StateVersion}).");

            var cur = engine.CurrentPlayer;
            if (cur == null)
                return CommandValidationResult.Fail("No current player.");
            if (cmd.ActorColor != cur.Color)
                return CommandValidationResult.Fail($"Out of turn: {cmd.ActorColor} attempted to act on {cur.Color}'s turn.");
            if (enforceHumanOnly && cur.IsBot)
                return CommandValidationResult.Fail("Human input rejected during bot turn.");

            if (cmd.Type == GameCommandType.RollDice)
            {
                if (engine.Phase != LudoPhase.Roll)
                    return CommandValidationResult.Fail($"Cannot roll during phase {engine.Phase}.");
                return CommandValidationResult.Ok;
            }

            if (cmd.Type == GameCommandType.PickToken)
            {
                if (engine.Phase != LudoPhase.PickToken)
                    return CommandValidationResult.Fail($"Cannot pick token during phase {engine.Phase}.");
                if (cmd.TokenIndex < 0 || cmd.TokenIndex >= 4)
                    return CommandValidationResult.Fail($"Invalid token index {cmd.TokenIndex}.");
                if (!engine.GetEligibleTokens(cur, engine.DiceValue).Contains(cmd.TokenIndex))
                    return CommandValidationResult.Fail($"Token {cmd.TokenIndex} is not a legal move.");
                return CommandValidationResult.Ok;
            }

            return CommandValidationResult.Ok;
        }

        public CommandValidationResult ValidateSnakeCommand(
            SnakeLadderEngine engine,
            GameCommand cmd,
            GameRunState runState,
            ModalId activeModal,
            bool isAnimating,
            bool enforceHumanOnly = false)
        {
            if (engine == null || !engine.IsActive)
                return CommandValidationResult.Fail("Snake & Ladder match is not active.");
            if (runState != GameRunState.Playing)
                return CommandValidationResult.Fail($"Input blocked in RunState {runState}.");
            if (activeModal != ModalId.None)
                return CommandValidationResult.Fail($"Input blocked while modal {activeModal} is open.");
            if (isAnimating || engine.IsBusy)
                return CommandValidationResult.Fail("Turn animation in progress.");
            if (!string.IsNullOrEmpty(cmd.CommandId) && _seenCommands.Contains(cmd.CommandId))
                return CommandValidationResult.Fail("Duplicate command rejected.");

            var cur = engine.CurrentPlayer;
            if (cur == null)
                return CommandValidationResult.Fail("No current player.");
            if (cmd.ActorColor != cur.Color)
                return CommandValidationResult.Fail("Out of turn.");
            if (enforceHumanOnly && cur.IsBot)
                return CommandValidationResult.Fail("Human input rejected during bot turn.");

            return CommandValidationResult.Ok;
        }
    }

    // ==================== EVENT DISPATCHER ====================

    public enum MatchEventType
    {
        MatchStarted,
        DiceRolled,
        ThreeSixesForfeited,
        TokenMoved,
        OpponentCaptured,
        SafeLanding,
        TokenFinished,
        LadderClimbed,
        SnakeSlid,
        BonusTurnGranted,
        TurnChanged,
        TurnTimeout,
        InvalidAction,
        MatchEnded,
        StateReconciled
    }

    public struct MatchEvent
    {
        public MatchEventType Type;
        public string MatchId;
        public PlayerColor ActorColor;
        public int Value;
        public string Detail;
        public long TimestampUtcTicks;
    }

    public sealed class MatchEventDispatcher
    {
        public event Action<MatchEvent> OnEvent;
        public int PublishedCount { get; private set; }

        public void Publish(MatchEventType type, string matchId, PlayerColor actor, int value = 0, string detail = null)
        {
            PublishedCount++;
            OnEvent?.Invoke(new MatchEvent
            {
                Type = type,
                MatchId = matchId ?? string.Empty,
                ActorColor = actor,
                Value = value,
                Detail = detail ?? string.Empty,
                TimestampUtcTicks = DateTime.UtcNow.Ticks
            });
        }
    }

    // ==================== TURN TIMER ====================

    /// <summary>
    /// Deterministic per-turn countdown timer with pause/animation gating and automatic expiration callback.
    /// </summary>
    public sealed class TurnTimerManager
    {
        public float TurnDurationSeconds { get; set; } = 15f;
        public float WarningThresholdSeconds { get; set; } = 4f;
        public float RemainingSeconds { get; private set; }
        public bool IsRunning { get; private set; }
        public bool IsWarning => IsRunning && RemainingSeconds <= WarningThresholdSeconds;
        public float NormalizedRemaining => TurnDurationSeconds > 0.001f ? Mathf.Clamp01(RemainingSeconds / TurnDurationSeconds) : 0f;

        public event Action OnTurnExpired;

        public void StartTurn(float? overrideDuration = null)
        {
            if (overrideDuration.HasValue) TurnDurationSeconds = Mathf.Max(1f, overrideDuration.Value);
            RemainingSeconds = TurnDurationSeconds;
            IsRunning = true;
        }

        public void Stop()
        {
            IsRunning = false;
            RemainingSeconds = TurnDurationSeconds;
        }

        public bool Tick(float deltaTime, bool paused)
        {
            if (!IsRunning || paused || deltaTime <= 0f) return false;
            RemainingSeconds -= deltaTime;
            if (RemainingSeconds <= 0f)
            {
                RemainingSeconds = 0f;
                IsRunning = false;
                OnTurnExpired?.Invoke();
                return true;
            }
            return false;
        }
    }

    // ==================== MATCH RECOVERY ====================

    [Serializable]
    public sealed class ActiveMatchRecoveryRecord
    {
        public string MatchId;
        public GameMode Mode;
        public long SavedUtcTicks;
        public LudoMatchSnapshot LudoSnapshot;
        public SnakeMatchSnapshot SnakeSnapshot;
    }

    /// <summary>
    /// Persists active match snapshots after every atomic turn and on pause/exit so interrupted matches
    /// can be safely recovered without state corruption.
    /// </summary>
    public sealed class MatchRecoveryManager
    {
        private const string RecoveryPrefsKey = "ludo_vibe_active_match_recovery_v1";
        private readonly bool _usePlayerPrefs;
        private string _inMemoryJson = string.Empty;

        public MatchRecoveryManager(bool usePlayerPrefs = true)
        {
            _usePlayerPrefs = usePlayerPrefs;
        }

        public void SaveLudoSnapshot(LudoEngine engine)
        {
            if (engine == null || !engine.IsActive) { Clear(); return; }
            var rec = new ActiveMatchRecoveryRecord
            {
                MatchId = engine.MatchId,
                Mode = engine.LastConfig != null ? engine.LastConfig.Mode : GameMode.VsComputer,
                SavedUtcTicks = DateTime.UtcNow.Ticks,
                LudoSnapshot = engine.ExportSnapshot()
            };
            Write(rec);
        }

        public void SaveSnakeSnapshot(SnakeLadderEngine engine)
        {
            if (engine == null || !engine.IsActive) { Clear(); return; }
            var rec = new ActiveMatchRecoveryRecord
            {
                MatchId = engine.MatchId,
                Mode = GameMode.SnakeLadder,
                SavedUtcTicks = DateTime.UtcNow.Ticks,
                SnakeSnapshot = engine.ExportSnapshot()
            };
            Write(rec);
        }

        public bool TryLoad(out ActiveMatchRecoveryRecord record)
        {
            record = null;
            string json = _usePlayerPrefs ? PlayerPrefs.GetString(RecoveryPrefsKey, string.Empty) : _inMemoryJson;
            if (string.IsNullOrEmpty(json)) return false;
            try
            {
                record = JsonUtility.FromJson<ActiveMatchRecoveryRecord>(json);
                return record != null && !string.IsNullOrEmpty(record.MatchId);
            }
            catch
            {
                return false;
            }
        }

        /// <summary>
        /// Validates that a loaded recovery record contains an intact, compatible, still-active match snapshot.
        /// Rejects corrupt JSON fields, ended matches, out-of-range tokens/tiles, or mismatched MatchIds.
        /// </summary>
        public static bool ValidateRecord(ActiveMatchRecoveryRecord rec, out string error)
        {
            error = null;
            if (rec == null || string.IsNullOrEmpty(rec.MatchId))
            {
                error = "Recovery record or MatchId is empty.";
                return false;
            }

            if (rec.Mode == GameMode.SnakeLadder)
            {
                var s = rec.SnakeSnapshot;
                if (s == null || string.IsNullOrEmpty(s.MatchId) || s.MatchId != rec.MatchId)
                {
                    error = "Snake snapshot missing or MatchId mismatch.";
                    return false;
                }
                if (!s.IsActive)
                {
                    error = "Snake snapshot is no longer active.";
                    return false;
                }
                if (s.Players == null || s.Players.Count < 2 || s.Players.Count > 4)
                {
                    error = "Snake snapshot player count invalid.";
                    return false;
                }
                if (s.TurnIndex < 0 || s.TurnIndex >= s.Players.Count)
                {
                    error = "Snake snapshot TurnIndex out of bounds.";
                    return false;
                }
                if (s.DiceValue < 1 || s.DiceValue > 6)
                {
                    error = "Snake snapshot DiceValue out of bounds.";
                    return false;
                }
                int boardMax = s.RuleSet != null ? s.RuleSet.BoardSize : 100;
                if (s.RuleSet != null && !GameRuleValidator.ValidateSnakeRuleSet(s.RuleSet).IsValid)
                {
                    error = "Snake snapshot RuleSet failed validation.";
                    return false;
                }
                for (int i = 0; i < s.Players.Count; i++)
                {
                    if (s.Players[i] == null || s.Players[i].Tile < 1 || s.Players[i].Tile >= boardMax)
                    {
                        error = $"Snake snapshot player {i} tile out of active bounds.";
                        return false;
                    }
                }
                return true;
            }
            else
            {
                var l = rec.LudoSnapshot;
                if (l == null || string.IsNullOrEmpty(l.MatchId) || l.MatchId != rec.MatchId)
                {
                    error = "Ludo snapshot missing or MatchId mismatch.";
                    return false;
                }
                if (!l.IsActive || l.Phase == LudoPhase.Over)
                {
                    error = "Ludo snapshot is no longer active.";
                    return false;
                }
                if (l.Players == null || l.Players.Count < 2 || l.Players.Count > 4)
                {
                    error = "Ludo snapshot player count invalid.";
                    return false;
                }
                if (l.TurnIndex < 0 || l.TurnIndex >= l.Players.Count)
                {
                    error = "Ludo snapshot TurnIndex out of bounds.";
                    return false;
                }
                if (l.DiceValue < 1 || l.DiceValue > 6)
                {
                    error = "Ludo snapshot DiceValue out of bounds.";
                    return false;
                }
                if (l.RuleSet != null && !GameRuleValidator.ValidateLudoRuleSet(l.RuleSet).IsValid)
                {
                    error = "Ludo snapshot RuleSet failed validation.";
                    return false;
                }
                for (int i = 0; i < l.Players.Count; i++)
                {
                    var p = l.Players[i];
                    if (p == null || p.Tokens == null || p.Tokens.Length != 4)
                    {
                        error = $"Ludo snapshot player {i} token array invalid.";
                        return false;
                    }
                    if (p.AllFinished)
                    {
                        error = $"Ludo snapshot player {i} already won.";
                        return false;
                    }
                    for (int t = 0; t < 4; t++)
                    {
                        if (p.Tokens[t] < -1 || p.Tokens[t] > 56)
                        {
                            error = $"Ludo snapshot player {i} token {t} progress {p.Tokens[t]} invalid.";
                            return false;
                        }
                    }
                }
                return true;
            }
        }

        public void SaveRawJsonForTesting(string rawJson)
        {
            _inMemoryJson = rawJson ?? string.Empty;
            if (_usePlayerPrefs)
            {
                PlayerPrefs.SetString(RecoveryPrefsKey, _inMemoryJson);
                PlayerPrefs.Save();
            }
        }

        public void Clear()
        {
            _inMemoryJson = string.Empty;
            if (_usePlayerPrefs)
            {
                PlayerPrefs.DeleteKey(RecoveryPrefsKey);
                PlayerPrefs.Save();
            }
        }

        private void Write(ActiveMatchRecoveryRecord rec)
        {
            string json = JsonUtility.ToJson(rec);
            _inMemoryJson = json;
            if (_usePlayerPrefs)
            {
                PlayerPrefs.SetString(RecoveryPrefsKey, json);
                PlayerPrefs.Save();
            }
        }
    }

    // ==================== REPLAY RECORDER & ANALYTICS ====================

    [Serializable]
    public struct ReplayEntry
    {
        public int Sequence;
        public string CommandId;
        public GameCommandType CommandType;
        public PlayerColor ActorColor;
        public int DiceValue;
        public int TokenIndex;
        public int ResultStateVersion;
        public long UtcTicks;
    }

    public sealed class MatchReplayRecorder
    {
        public string MatchId { get; private set; } = string.Empty;
        private readonly List<ReplayEntry> _entries = new List<ReplayEntry>(64);
        public IReadOnlyList<ReplayEntry> Entries => _entries;

        public void BeginMatch(string matchId)
        {
            MatchId = matchId ?? string.Empty;
            _entries.Clear();
        }

        public void Record(GameCommand cmd, int diceValue, int tokenIndex, int stateVersion)
        {
            _entries.Add(new ReplayEntry
            {
                Sequence = _entries.Count + 1,
                CommandId = cmd.CommandId,
                CommandType = cmd.Type,
                ActorColor = cmd.ActorColor,
                DiceValue = diceValue,
                TokenIndex = tokenIndex,
                ResultStateVersion = stateVersion,
                UtcTicks = DateTime.UtcNow.Ticks
            });
        }
    }

    public sealed class GameplayAnalytics
    {
        public sealed class AnalyticsRecord
        {
            public string EventName;
            public string MatchId;
            public Dictionary<string, object> Props;
            public long UtcTicks;
        }

        private readonly List<AnalyticsRecord> _log = new List<AnalyticsRecord>(64);
        public IReadOnlyList<AnalyticsRecord> Log => _log;
        public event Action<AnalyticsRecord> OnTracked;

        public void Track(string eventName, string matchId, Dictionary<string, object> props = null)
        {
            var rec = new AnalyticsRecord
            {
                EventName = eventName,
                MatchId = matchId ?? string.Empty,
                Props = props ?? new Dictionary<string, object>(),
                UtcTicks = DateTime.UtcNow.Ticks
            };
            _log.Add(rec);
            if (_log.Count > 200) _log.RemoveAt(0);
            OnTracked?.Invoke(rec);
        }
    }
}
