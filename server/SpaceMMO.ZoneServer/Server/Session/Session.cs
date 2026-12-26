using System.Numerics;
using LiteNetLib;
using LiteNetLib.Utils;
using SpaceMMO.Shared.Economy;
using SpaceMMO.Shared.Gameplay;
using SpaceMMO.Shared.Protocol;

namespace SpaceMMO.ZoneServer;

/// <summary>
/// One connected client. A valid Hello (a game ticket) starts loading its pilot from the database
/// (<see cref="IsLoading"/>); once loaded the session is accepted and gets an <see cref="Observer.Ship"/> on one of
/// the server's maps (<see cref="Host"/>). As an <see cref="Observer"/> it sees the ships around that ship.
/// While warping it has no ship for a few seconds (<see cref="Travel"/>).
/// A move to a map of another server ends with <see cref="IsTransferring"/>: no ship, waiting for the client to go.
/// </summary>
public sealed class Session : Observer, ICarrySession
{
    public Session(NetPeer peer)
    {
        Peer = peer;
        PacketBatch.Begin(Outbox);
    }

    public NetPeer Peer { get; }

    public string? PlayerName { get; set; }
    public bool IsAccepted => Ship is not null;

    bool ICarrySession.SellUnlocked { get => SellUnlocked; set => SellUnlocked = value; }

    /// <summary>Hello was accepted and the pilot is being loaded.</summary>
    public bool IsLoading { get; set; }

    /// <summary>The pilot this client plays (from its game ticket); 0 before Hello.</summary>
    public long PilotId { get; set; }
    public long AccountId { get; set; }
    public Faction Faction { get; set; }

    /// <summary>Server time of the last accepted move command, for rate limiting.</summary>
    public long LastMoveCommandMs { get; set; } = long.MinValue / 2; // "long ago", without overflow in now - last

    /// <summary>
    /// A move command that came too soon after the previous one; it is applied once the interval has passed instead
    /// of being dropped (the client already flies there, so dropping it would pull its ship back).
    /// </summary>
    public Vector2? DeferredMoveTarget { get; set; }

    /// <summary>The pilot's progress, loaded from the database and saved back regularly.</summary>
    public long Xp { get; set; }
    public HangarState Hangar { get; set; } = new();
    public long Credits => Hangar.Credits;

    /// <summary>Credits earned from kills (and the kills behind them) since the last save, for the audit log.</summary>
    internal long UnsavedCredits { get; set; }
    /// <summary>Eter earned from kills since the last save, for the audit log.</summary>
    internal long UnsavedEter { get; set; }
    internal int UnsavedKills { get; set; }
    /// <summary>Other ledger lines (purchases) since the last save.</summary>
    internal List<LedgerEntry> UnsavedLedger { get; } = new();
    /// <summary>The hangar changed since the last save (equipment, ammunition used).</summary>
    internal bool HangarDirty { get; set; }

    /// <summary>When the next periodic save is due, and what was saved last (to skip saving nothing new).</summary>
    internal long NextSaveMs { get; set; }
    internal long SavedXp { get; set; }
    internal long SavedCredits { get; set; }
    internal Vector2 SavedPosition { get; set; }

    /// <summary>Server time of the last hangar action, for rate limiting.</summary>
    internal long LastHangarActionMs { get; set; } = long.MinValue / 2;

    /// <summary>Selling items and drones is unlocked for this session (password given once).</summary>
    internal bool SellUnlocked { get; set; }

    /// <summary>How fast the pilot's skills learn, for the log.</summary>
    internal SkillMeter SkillMeter { get; } = new();

    /// <summary>Server time before which a full hold is not said again.</summary>
    internal long CargoFullNoticeMs { get; set; }

    /// <summary>Server time of the last jump attempt, for rate limiting.</summary>
    internal long LastJumpMs { get; set; } = long.MinValue / 2;

    /// <summary>
    /// The warp under way, null otherwise: the pilot has no ship on any map (<see cref="Carry"/> keeps what it takes
    /// along) and is saved at the tower it goes to.
    /// </summary>
    internal WarpTravel? Travel { get; set; }

    /// <summary>The map the ship is on; null while loading, warping or transferring.</summary>
    internal MapHost? Host { get; set; }

    /// <summary>
    /// What the pilot's next ship takes over (damage, cooldowns, effects; <see cref="ShipCarry"/>): from its last ship
    /// on this server, or from the handover ticket of another one; null for a fresh login (repaired, all ready).
    /// </summary>
    internal ShipCarry? Carry { get; set; }

    /// <summary>
    /// The pilot was handed to another zone server: it has been saved there, the client got its
    /// <see cref="TransferPacket"/> (or will, once the save is done) and its packets are ignored until it leaves.
    /// </summary>
    internal bool IsTransferring { get; set; }

    /// <summary>Came with a zone server's handover ticket (it moved here; a fresh login leaves its group).</summary>
    internal bool IsHandover { get; set; }

    /// <summary>
    /// While another server still holds the pilot (<see cref="PilotLoadResult.BusyOn"/>): when to try loading
    /// again, until when, and whether that server was asked to let it go.
    /// </summary>
    internal long RetryLoadAtMs { get; set; }
    internal long LoadDeadlineMs { get; set; }
    internal bool AskedToRelease { get; set; }

    /// <summary>Group, clan and friends, as last loaded.</summary>
    internal SocialView Social { get; set; } = SocialView.Empty;

    /// <summary>Invitations waiting for an answer.</summary>
    internal List<PendingInvite> Invites { get; } = new();

    /// <summary>Server times of recent chat messages and of the last global one, for rate limiting.</summary>
    internal Queue<long> RecentChats { get; } = new();
    internal long LastGlobalChatMs { get; set; } = long.MinValue / 2;
    internal long LastSocialActionMs { get; set; } = long.MinValue / 2;

    /// <summary>Packets waiting to go out together as one <see cref="PacketBatch"/> (sent at the end of the tick).</summary>
    internal NetDataWriter Outbox { get; } = new();

    /// <summary>True if the outbox holds more than the batch header.</summary>
    internal bool HasPending => Outbox.Length > 1;
}
