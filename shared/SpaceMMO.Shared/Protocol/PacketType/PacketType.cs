namespace SpaceMMO.Shared.Protocol;

/// <summary>
/// First byte of every packet. Values are part of the protocol: never reuse or renumber one,
/// only add new ones (and bump <see cref="Net.NetConfig.ProtocolVersion"/>).
/// </summary>
public enum PacketType : byte
{
    // Client -> server: 1..99
    Hello = 1,
    MoveTo = 2,
    TimeSyncRequest = 3,
    SelectTarget = 4,
    Attack = 5,
    HangarAction = 6,
    Jump = 7,
    ChatSend = 8,
    SocialAction = 9,
    UnlockSelling = 10,
    HangarBulk = 11,
    CollectLoot = 12,
    // 13, 14 and 15 were LaunchRockets, LayMine and UseExtra: gone, never reused.
    CollectOre = 16,
    Weapons = 17,
    Warp = 18,
    WarpCancel = 19,
    Storage = 20,
    SaveFitting = 21,

    // Server -> client: 100..199
    Welcome = 100,
    Error = 101,
    TimeSyncResponse = 102,
    EntitySpawn = 103,
    EntityDespawn = 104,
    EntityMove = 105,
    Shot = 106,
    Health = 107,
    Death = 108,
    Reward = 109,
    CombatState = 110,
    /// <summary>Container of several server packets; see <see cref="PacketBatch"/>.</summary>
    Batch = 111,
    Hangar = 112,
    Ammo = 113,
    ShipChanged = 114,
    Transfer = 115,
    Notice = 116,
    ChatMessage = 117,
    SocialState = 118,
    Invite = 119,
    PilotTag = 120,
    Rocket = 121,
    RocketHit = 122,
    Loot = 123,
    LootGone = 124,
    Materials = 125,
    SellLock = 126,
    Launcher = 127,
    // 128, 129 and 130 were Mine, MineGone and Speed: gone, never reused.
    Ore = 131,
    OreGone = 132,
    Progress = 133,
    Mining = 134,
    WarpState = 135,
    WarpSign = 136,
    Wreck = 137,
}
