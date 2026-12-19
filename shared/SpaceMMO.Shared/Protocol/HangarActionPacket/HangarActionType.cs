namespace SpaceMMO.Shared.Protocol;

/// <summary>What a <see cref="HangarActionPacket"/> asks for. Values are part of the protocol.</summary>
public enum HangarActionType : byte
{
    /// <summary>Arg: ship type. Buying works anywhere, not only at the station.</summary>
    BuyShip = 1,
    /// <summary>Arg: ship type.</summary>
    ActivateShip = 2,
    /// <summary>Arg: item type, Count: how many (0 means one).</summary>
    BuyItem = 3,
    /// <summary>Arg: item id, Count: configuration (1 or 2); fits it to the active ship in that configuration.</summary>
    Equip = 4,
    /// <summary>Arg: item id, Count: configuration (1 or 2); takes it off the active ship or off its drone there.</summary>
    Unequip = 5,
    /// <summary>Arg: item id. Works anywhere.</summary>
    Upgrade = 6,
    /// <summary>Arg: ammo type (laser ammunition or rockets), Count: rounds.</summary>
    BuyAmmo = 7,
    /// <summary>Arg: ammo type: laser ammunition, or rockets for the launchers. Works anywhere, not only at the station.</summary>
    SelectAmmo = 8,
    /// <summary>Development servers only: free credits for testing. Arg: how many.</summary>
    DevGrantCredits = 9,
    /// <summary>Arg: configuration (1 or 2) to use. Works anywhere, not only at the station.</summary>
    SwitchConfig = 10,
    /// <summary>Arg: drone type, Count: how many (0 means one).</summary>
    BuyDrone = 11,
    /// <summary>Arg: item id, Count: configuration (1 or 2), Target: drone id.</summary>
    EquipDrone = 12,
    /// <summary>Count: configuration (1 or 2); takes every item off the active ship and the drones in that configuration.</summary>
    UnequipAll = 13,
    /// <summary>Arg: drone id. Its items go to the inventory; needs selling unlocked; works anywhere.</summary>
    SellDrone = 14,
    /// <summary>Keeps where every item is fitted (all ships and drones, both configurations). Works anywhere.</summary>
    SaveLayout = 15,
    /// <summary>Puts every item back where <see cref="SaveLayout"/> kept it.</summary>
    RestoreLayout = 16,
    /// <summary>Arg: item id. Needs selling unlocked; works anywhere.</summary>
    SellItem = 17,
    /// <summary>Arg: drone id. Works anywhere.</summary>
    UpgradeDrone = 18,
    /// <summary>
    /// Arg: material type (0: every one the trade post takes), Count: how many units (0: all). Only at a station's
    /// trade post; pirate materials (for energy) only at the outpost's (5-2).
    /// </summary>
    SellMaterials = 19,
    /// <summary>Arg: material type, Count: how many units to put in (at most all). Works anywhere.</summary>
    UseMaterial = 20,
    /// <summary>Development servers only: free Eter for testing. Arg: how much.</summary>
    DevGrantEter = 21,
    /// <summary>Buys drone formation Arg (a <see cref="Economy.FormationType"/>); allowed anywhere.</summary>
    BuyFormation = 22,
    /// <summary>Flies the drones in formation Arg from now on (owned, or the default); allowed anywhere.</summary>
    SelectFormation = 23,
    /// <summary>
    /// Turns firing on its own while attacking on (Count 1) or off (Count 0) for the rocket launcher (Arg 1) or the
    /// multi rocket launcher (Arg 2); allowed anywhere. Off, it fires only when asked (Space).
    /// </summary>
    SetAutomation = 24,
    /// <summary>Buys the pet (once); allowed anywhere.</summary>
    BuyPet = 25,
    /// <summary>Raises the pet a level; allowed anywhere.</summary>
    UpgradePet = 26,
    /// <summary>Buys pet module Arg (a <see cref="Economy.PetModule"/>); allowed anywhere.</summary>
    BuyPetModule = 27,
    /// <summary>Puts pet module Arg into a slot (Count 1) or takes it out (Count 0); only at a station.</summary>
    FitPetModule = 28,
    /// <summary>Arg: item id, Count: configuration. Fits a laser or shield generator to the pet; only at a station.</summary>
    EquipPet = 29,
    /// <summary>Arg: item id, Count: configuration. Takes it off the pet; only at a station.</summary>
    UnequipPet = 30,
    /// <summary>The pet does module Arg from now on (0: it only follows); allowed anywhere.</summary>
    SetPetModule = 31,
    /// <summary>Arg: the <see cref="Economy.PetCollectGroup"/> bits the collecting pet picks up; allowed anywhere.</summary>
    SetPetCollect = 32,
    /// <summary>
    /// Launches the pet (Count 1) or calls it back (Count 0); allowed anywhere. Target (module + 1, 0: keep it) switches
    /// the module as it goes out.
    /// </summary>
    LaunchPet = 33,
    /// <summary>
    /// Development servers only (testing): the ship goes to map Arg at once, any map, the pirate ones too, keeping its
    /// damage. The answer is the new map (or a notice), not a hangar.
    /// </summary>
    DevTeleport = 35,
    /// <summary>
    /// Moves Count units (0: all) of material Arg between the ship's hold and the pet's: Target 1 into the pet's,
    /// 0 into the ship's. Only while the pet is out and within <see cref="Economy.PetCatalog.TransferRange"/>.
    /// </summary>
    PetTransfer = 36,
    /// <summary>Raises ship Arg (owned) a level; allowed anywhere.</summary>
    UpgradeShip = 37,
    /// <summary>Raises skill Arg (<see cref="Progression.SkillType"/>) a level with its branch's points; allowed anywhere.</summary>
    LearnSkill = 38,
    /// <summary>Takes quest Arg; allowed anywhere.</summary>
    AcceptQuest = 39,
    /// <summary>Gives up quest Arg (its progress is lost; it may be taken again); allowed anywhere.</summary>
    AbandonQuest = 40,
    /// <summary>Collects the reward of quest Arg once it reached its target; allowed anywhere.</summary>
    ClaimQuest = 41,
}
