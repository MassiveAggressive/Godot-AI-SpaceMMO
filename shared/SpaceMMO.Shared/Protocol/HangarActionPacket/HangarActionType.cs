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
    /// <summary>Arg: item id; fits it to the active ship.</summary>
    Equip = 4,
    /// <summary>Arg: item id.</summary>
    Unequip = 5,
    /// <summary>Arg: item id.</summary>
    Upgrade = 6,
    /// <summary>Arg: ammo type, Count: rounds.</summary>
    BuyAmmo = 7,
    /// <summary>Arg: ammo type. Works anywhere, not only at the station.</summary>
    SelectAmmo = 8,
    /// <summary>Development servers only: free credits for testing.</summary>
    DevGrantCredits = 9,
}
