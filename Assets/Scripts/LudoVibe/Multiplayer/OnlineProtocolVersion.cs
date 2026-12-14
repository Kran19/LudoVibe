using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace LudoVibe
{
    public enum OnlineWireKind
    {
        Unknown = 0,
        Command = 1,
        AuthoritativePacket = 2,
        LobbyRoster = 3,
        RequestSnapshot = 4,
        EmojiReaction = 5,
        Ping = 6
    }

    [Serializable]
    public sealed class OnlineSeatRosterEntry
    {
        public string PlayerId;
        public string DisplayName;
        public int AvatarIndex;
        public string TokenSkinId;
        public PlayerColor Color;
        public bool IsHost;
        public bool IsReady;
        public bool IsConnected;
        public bool ReplacedByBot;
    }

    [Serializable]
    public sealed class OnlineLobbyRosterPayload
    {
        public int ProtocolVersion = OnlineProtocolVersion.WireProtocolVersion;
        public int SchemaVersion = OnlineProtocolVersion.PayloadSchemaVersion;
        public string RoomCode = string.Empty;
        public int Capacity = 4;
        public bool MatchStarted;
        public string ActiveMatchId = string.Empty;
        public List<OnlineSeatRosterEntry> Seats = new List<OnlineSeatRosterEntry>(4);
    }

    [Serializable]
    public sealed class OnlineWireMessage
    {
        public int ProtocolVersion = OnlineProtocolVersion.WireProtocolVersion;
        public int SchemaVersion = OnlineProtocolVersion.PayloadSchemaVersion;
        public OnlineWireKind Kind;

        // Command fields (Client -> Server)
        public string MatchId = string.Empty;
        public string CommandId = string.Empty;
        public int TurnNumber;
        public int ExpectedStateVersion;
        public int ActorColor;
        public int CommandType;
        public int TokenIndex = -1;

        // Authoritative Packet fields (Server -> Clients)
        public int Sequence;
        public int PacketType;
        public int StateVersion;
        public int DiceValue;
        public string PlayerId = string.Empty;
        public bool ReplacedByBot;
        public string Reason = string.Empty;
        public int ServerAwardedWinnerPot;
        public string SnapshotJson = string.Empty;
        public string RosterJson = string.Empty;
        public int EmojiIndex = -1;
    }

    /// <summary>
    /// Wire protocol versioning, bounded payload checks, and safe snapshot validation before live mirror mutation.
    /// Rejects malformed, oversized, out-of-range, or mismatched-version payloads before deserializing into engine state.
    /// </summary>
    public static class OnlineProtocolVersion
    {
        public const int WireProtocolVersion = 1;
        public const int PayloadSchemaVersion = 1;
        public const int MaxWireMessageBytes = 32768;
        public const int MaxSnapshotBytes = 24576;
        public const int MaxRosterBytes = 8192;
        public const int MaxRoomCodeLength = 12;

        public static string SerializeCommand(GameCommand cmd)
        {
            var msg = new OnlineWireMessage
            {
                ProtocolVersion = WireProtocolVersion,
                SchemaVersion = PayloadSchemaVersion,
                Kind = OnlineWireKind.Command,
                MatchId = cmd.MatchId ?? string.Empty,
                CommandId = cmd.CommandId ?? string.Empty,
                TurnNumber = cmd.TurnNumber,
                ExpectedStateVersion = cmd.ExpectedStateVersion,
                ActorColor = (int)cmd.ActorColor,
                CommandType = (int)cmd.Type,
                TokenIndex = cmd.TokenIndex
            };
            return JsonUtility.ToJson(msg);
        }

        public static string SerializePacket(AuthoritativePacket pkt)
        {
            if (pkt == null) return string.Empty;
            int diceVal = 0;
            int tokIdx = -1;
            if (pkt.Type == AuthoritativePacketType.RollApplied)
                diceVal = pkt.RollResult.DiceValue;
            else if (pkt.Type == AuthoritativePacketType.MoveApplied)
                tokIdx = pkt.MoveResult.TokenIndex;

            string snapJson = pkt.Snapshot != null ? JsonUtility.ToJson(pkt.Snapshot) : string.Empty;

            var msg = new OnlineWireMessage
            {
                ProtocolVersion = WireProtocolVersion,
                SchemaVersion = PayloadSchemaVersion,
                Kind = OnlineWireKind.AuthoritativePacket,
                MatchId = pkt.MatchId ?? string.Empty,
                CommandId = pkt.CommandId ?? string.Empty,
                PacketType = (int)pkt.Type,
                Sequence = pkt.Sequence,
                StateVersion = pkt.StateVersion,
                ActorColor = (int)pkt.Color,
                DiceValue = diceVal,
                TokenIndex = tokIdx,
                PlayerId = pkt.PlayerId ?? string.Empty,
                ReplacedByBot = pkt.ReplacedByBot,
                Reason = pkt.RejectionReason ?? string.Empty,
                ServerAwardedWinnerPot = pkt.ServerAwardedWinnerPot,
                SnapshotJson = snapJson
            };
            return JsonUtility.ToJson(msg);
        }

        public static string SerializeRoster(OnlineLobbyRosterPayload roster)
        {
            if (roster == null) return string.Empty;
            var msg = new OnlineWireMessage
            {
                ProtocolVersion = WireProtocolVersion,
                SchemaVersion = PayloadSchemaVersion,
                Kind = OnlineWireKind.LobbyRoster,
                MatchId = roster.ActiveMatchId ?? string.Empty,
                RosterJson = JsonUtility.ToJson(roster)
            };
            return JsonUtility.ToJson(msg);
        }

        public static string SerializeSnapshotRequest(string matchId)
        {
            var msg = new OnlineWireMessage
            {
                ProtocolVersion = WireProtocolVersion,
                SchemaVersion = PayloadSchemaVersion,
                Kind = OnlineWireKind.RequestSnapshot,
                MatchId = matchId ?? string.Empty
            };
            return JsonUtility.ToJson(msg);
        }

        public static string SerializeEmoji(string matchId, PlayerColor color, int emojiIndex)
        {
            var msg = new OnlineWireMessage
            {
                ProtocolVersion = WireProtocolVersion,
                SchemaVersion = PayloadSchemaVersion,
                Kind = OnlineWireKind.EmojiReaction,
                MatchId = matchId ?? string.Empty,
                ActorColor = (int)color,
                EmojiIndex = emojiIndex
            };
            return JsonUtility.ToJson(msg);
        }

        public static bool ValidateAndDeserialize(string rawJson, out OnlineWireMessage msg, out string error)
        {
            msg = null;
            if (string.IsNullOrEmpty(rawJson))
            {
                error = "Empty wire payload.";
                return false;
            }
            if (Encoding.UTF8.GetByteCount(rawJson) > MaxWireMessageBytes)
            {
                error = $"Wire payload exceeds {MaxWireMessageBytes} byte cap.";
                return false;
            }

            try
            {
                msg = JsonUtility.FromJson<OnlineWireMessage>(rawJson);
            }
            catch (Exception e)
            {
                error = $"Malformed wire JSON: {e.Message}";
                return false;
            }

            if (msg == null)
            {
                error = "Null wire message.";
                return false;
            }
            if (msg.ProtocolVersion != WireProtocolVersion || msg.SchemaVersion != PayloadSchemaVersion)
            {
                error = $"Unsupported protocol/schema version v{msg.ProtocolVersion}.{msg.SchemaVersion}.";
                return false;
            }
            if (!Enum.IsDefined(typeof(OnlineWireKind), msg.Kind) || msg.Kind == OnlineWireKind.Unknown)
            {
                error = "Unknown wire kind.";
                return false;
            }
            if (!Enum.IsDefined(typeof(PlayerColor), msg.ActorColor))
            {
                error = "Invalid actor color in wire payload.";
                return false;
            }

            if (msg.Kind == OnlineWireKind.Command)
            {
                if (!Enum.IsDefined(typeof(GameCommandType), msg.CommandType))
                {
                    error = "Invalid command type.";
                    return false;
                }
                if (string.IsNullOrEmpty(msg.CommandId) || msg.CommandId.Length > 64)
                {
                    error = "Invalid CommandId.";
                    return false;
                }
                if (msg.TokenIndex < -1 || msg.TokenIndex > 3)
                {
                    error = "TokenIndex out of bounds.";
                    return false;
                }
            }
            else if (msg.Kind == OnlineWireKind.AuthoritativePacket)
            {
                if (!Enum.IsDefined(typeof(AuthoritativePacketType), msg.PacketType))
                {
                    error = "Invalid packet type.";
                    return false;
                }
                var pt = (AuthoritativePacketType)msg.PacketType;
                if (pt == AuthoritativePacketType.RollApplied && (msg.DiceValue < 1 || msg.DiceValue > 6))
                {
                    error = "Dice value out of range [1..6].";
                    return false;
                }
                if (pt == AuthoritativePacketType.MoveApplied && (msg.TokenIndex < 0 || msg.TokenIndex > 3))
                {
                    error = "Move token index out of range [0..3].";
                    return false;
                }
                if (pt == AuthoritativePacketType.SnapshotSync || pt == AuthoritativePacketType.MatchSettled)
                {
                    if (!ValidateSnapshotJson(msg.SnapshotJson, msg.MatchId, pt == AuthoritativePacketType.MatchSettled, out error))
                        return false;
                }
            }
            else if (msg.Kind == OnlineWireKind.LobbyRoster)
            {
                if (string.IsNullOrEmpty(msg.RosterJson) || Encoding.UTF8.GetByteCount(msg.RosterJson) > MaxRosterBytes)
                {
                    error = "Invalid or oversized lobby roster JSON.";
                    return false;
                }
            }

            error = string.Empty;
            return true;
        }

        public static bool ValidateSnapshotJson(string snapshotJson, string expectedMatchId, bool allowEnded, out string error)
        {
            if (string.IsNullOrEmpty(snapshotJson))
            {
                error = "Missing snapshot payload.";
                return false;
            }
            if (Encoding.UTF8.GetByteCount(snapshotJson) > MaxSnapshotBytes)
            {
                error = $"Snapshot exceeds {MaxSnapshotBytes} byte limit.";
                return false;
            }

            LudoMatchSnapshot snap;
            try
            {
                snap = JsonUtility.FromJson<LudoMatchSnapshot>(snapshotJson);
            }
            catch (Exception e)
            {
                error = $"Corrupt snapshot JSON: {e.Message}";
                return false;
            }

            return ValidateSnapshotObject(snap, expectedMatchId, allowEnded, out error);
        }

        public static bool ValidateSnapshotObject(LudoMatchSnapshot snap, string expectedMatchId, bool allowEnded, out string error)
        {
            if (snap == null || string.IsNullOrEmpty(snap.MatchId))
            {
                error = "Snapshot or MatchId missing.";
                return false;
            }
            if (!string.IsNullOrEmpty(expectedMatchId) && snap.MatchId != expectedMatchId)
            {
                error = "Snapshot MatchId mismatch.";
                return false;
            }
            if (!allowEnded && (!snap.IsActive || snap.Phase == LudoPhase.Over))
            {
                error = "Inactive or ended snapshot rejected for active sync.";
                return false;
            }
            if (snap.Players == null || snap.Players.Count < 2 || snap.Players.Count > 4)
            {
                error = "Invalid player count in snapshot.";
                return false;
            }
            if (snap.TurnIndex < 0 || snap.TurnIndex >= snap.Players.Count)
            {
                error = "TurnIndex out of bounds in snapshot.";
                return false;
            }
            if (snap.DiceValue < 1 || snap.DiceValue > 6)
            {
                error = "DiceValue out of bounds in snapshot.";
                return false;
            }
            if (snap.StateVersion < 1)
            {
                error = "StateVersion out of bounds in snapshot.";
                return false;
            }

            var seenColors = new HashSet<PlayerColor>();
            for (int i = 0; i < snap.Players.Count; i++)
            {
                var p = snap.Players[i];
                if (p == null || !seenColors.Add(p.Color) || p.Tokens == null || p.Tokens.Length != 4)
                {
                    error = $"Invalid or duplicate player seat at index {i}.";
                    return false;
                }
                for (int t = 0; t < 4; t++)
                {
                    if (p.Tokens[t] < -1 || p.Tokens[t] > 56)
                    {
                        error = $"Token {t} progress {p.Tokens[t]} out of bounds.";
                        return false;
                    }
                }
            }

            error = string.Empty;
            return true;
        }

        public static bool TryBuildPacketFromWire(OnlineWireMessage msg, out AuthoritativePacket pkt, out string error)
        {
            pkt = null;
            if (msg == null || msg.Kind != OnlineWireKind.AuthoritativePacket)
            {
                error = "Not an authoritative packet.";
                return false;
            }

            var pt = (AuthoritativePacketType)msg.PacketType;
            LudoMatchSnapshot snap = null;
            if (pt == AuthoritativePacketType.SnapshotSync || pt == AuthoritativePacketType.MatchSettled)
            {
                if (!ValidateSnapshotJson(msg.SnapshotJson, msg.MatchId, pt == AuthoritativePacketType.MatchSettled, out error))
                    return false;
                snap = JsonUtility.FromJson<LudoMatchSnapshot>(msg.SnapshotJson);
            }

            pkt = new AuthoritativePacket
            {
                Sequence = msg.Sequence,
                MatchId = msg.MatchId,
                CommandId = msg.CommandId,
                StateVersion = msg.StateVersion,
                Type = pt,
                Color = (PlayerColor)msg.ActorColor,
                PlayerId = msg.PlayerId,
                ReplacedByBot = msg.ReplacedByBot,
                RejectionReason = msg.Reason,
                ServerAwardedWinnerPot = msg.ServerAwardedWinnerPot,
                Snapshot = snap,
                RollResult = new LudoRollResult
                {
                    Valid = pt == AuthoritativePacketType.RollApplied,
                    ActorColor = (PlayerColor)msg.ActorColor,
                    DiceValue = msg.DiceValue,
                    StateVersion = msg.StateVersion
                },
                MoveResult = new LudoMoveResult
                {
                    Valid = pt == AuthoritativePacketType.MoveApplied,
                    ActorColor = (PlayerColor)msg.ActorColor,
                    TokenIndex = msg.TokenIndex,
                    StateVersion = msg.StateVersion
                }
            };
            error = string.Empty;
            return true;
        }

        public static GameCommand ExtractCommand(OnlineWireMessage msg)
        {
            return new GameCommand
            {
                CommandId = msg.CommandId,
                MatchId = msg.MatchId,
                TurnNumber = msg.TurnNumber,
                ExpectedStateVersion = msg.ExpectedStateVersion,
                ActorColor = (PlayerColor)msg.ActorColor,
                Type = (GameCommandType)msg.CommandType,
                TokenIndex = msg.TokenIndex,
                ForcedDiceValue = null // Always stripped at the wire boundary!
            };
        }
    }
}
