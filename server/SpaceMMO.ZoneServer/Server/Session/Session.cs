using System.Numerics;
using LiteNetLib;
using LiteNetLib.Utils;
using SpaceMMO.Shared.Economy;
using SpaceMMO.Shared.Gameplay;
using SpaceMMO.Shared.Protocol;

namespace SpaceMMO.ZoneServer;

/// <summary>
/// One connected client. A valid Hello (a game ticket) starts loading its pilot from the database
/// (<see cref="IsLoading"/>); once loaded the session is accepted and gets an <see cref="Observer.Ship"/>. As an
/// <see cref="Observer"/> it sees the ships around that ship.
/// </summary>
public sealed class Session : Observer
{
    public Session(NetPeer peer)
    {
        Peer = peer;
        PacketBatch.Begin(Outbox);
    }

    public NetPeer Peer { get; }

    public string? PlayerName { get; set; }
    public bool IsAccepted => Ship is not null;

    /// <summary>Hello was accepted and the pilot is being loaded.</summary>
    public bool IsLoading { get; set; }

    /// <summary>The pilot this client plays (from its game ticket); 0 before Hello.</summary>
    public long PilotId { get; set; }
    public Faction Faction { get; set; }

    /// <summary>Server time of the last accepted move command, for rate limiting.</summary>
    public long LastMoveCommandMs { get; set; } = long.MinValue / 2; // "long ago", without overflow in now - last

    /// <summary>The pilot's progress, loaded from the database and saved back regularly.</summary>
    public long Xp { get; set; }
    public HangarState Hangar { get; set; } = new();
    public long Credits => Hangar.Credits;

    /// <summary>Credits earned from kills (and the kills behind them) since the last save, for the audit log.</summary>
    internal long UnsavedCredits { get; set; }
    internal int UnsavedKills { get; set; }
    /// <summary>Other ledger lines (purchases) since the last save.</summary>
    internal List<CreditEntry> UnsavedLedger { get; } = new();
    /// <summary>The hangar changed since the last save (equipment, ammunition used).</summary>
    internal bool HangarDirty { get; set; }

    /// <summary>When the next periodic save is due, and what was saved last (to skip saving nothing new).</summary>
    internal long NextSaveMs { get; set; }
    internal long SavedXp { get; set; }
    internal long SavedCredits { get; set; }
    internal Vector2 SavedPosition { get; set; }

    /// <summary>Server time of the last hangar action, for rate limiting.</summary>
    internal long LastHangarActionMs { get; set; } = long.MinValue / 2;

    /// <summary>Packets waiting to go out together as one <see cref="PacketBatch"/> (sent at the end of the tick).</summary>
    internal NetDataWriter Outbox { get; } = new();

    /// <summary>True if the outbox holds more than the batch header.</summary>
    internal bool HasPending => Outbox.Length > 1;
}
