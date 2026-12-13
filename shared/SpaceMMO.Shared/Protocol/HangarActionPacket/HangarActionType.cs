namespace SpaceMMO.Shared.Protocol;

/// <summary>What a <see cref="HangarActionPacket"/> asks for. Values are part of the protocol.</summary>
public enum HangarActionType : byte
{
    /// <summary>Arg: ship type.</summary>
    BuyShip = 1,
    /// <summary>Arg: ship type.</summary>
    ActivateShip = 2,
    /// <summary>Arg: item type.</summary>
    BuyItem = 3,
    /// <summary>Arg: item id, Count: configuration (1 or 2); fits it to the active ship in that configuration.</summary>
    Equip = 4,
    /// <summary>Arg: item id, Count: configuration (1 or 2) of the active ship to take it out of.</summary>
    Unequip = 5,
    /// <summary>Arg: item id.</summary>
    Upgrade = 6,
    /// <summary>Arg: ammo type, Count: rounds.</summary>
    BuyAmmo = 7,
    /// <summary>Arg: ammo type. Works anywhere, not only at the station.</summary>
    SelectAmmo = 8,
    /// <summary>Development servers only: free credits for testing.</summary>
    DevGrantCredits = 9,
    /// <summary>Arg: configuration (1 or 2) to use. Works anywhere, not only at the station.</summary>
    SwitchConfig = 10,
    /// <summary>Arg: drone type.</summary>
    BuyDrone = 11,
    /// <summary>Arg: item id, Count: configuration (1 or 2), Target: drone id.</summary>
    EquipDrone = 12,
}
