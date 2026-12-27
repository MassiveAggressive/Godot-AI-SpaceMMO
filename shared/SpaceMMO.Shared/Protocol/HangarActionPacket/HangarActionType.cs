namespace SpaceMMO.Shared.Protocol;

/// <summary>What a <see cref="HangarActionPacket"/> asks for. Values are part of the protocol.</summary>
public enum HangarActionType : byte
{
    /// <summary>Arg: ship type (also one more of a model owned already). Ships are bought at a base station, what follows at any station.</summary>
    BuyShip = 1,
    /// <summary>Arg: ship id (<see cref="Economy.ShipId"/>).</summary>
    ActivateShip = 2,
    /// <summary>Arg: item type, Count: how many (0 means one).</summary>
    BuyItem = 3,
    /// <summary>Arg: item id; fits it to the ship (the packet's, else the active one).</summary>
    Equip = 4,
    /// <summary>Arg: item id; takes it off the ship or off one of its drones.</summary>
    Unequip = 5,
    // 6 was Upgrade (paid upgrades were removed); not to be used again.
    /// <summary>
    /// Arg: ammo type (laser ammunition or rockets), Count: rounds; at any station, into its inventory, or (Target 1) into the ship's hold
    /// as far as there is room.
    /// </summary>
    BuyAmmo = 7,
    /// <summary>Arg: ammo type: laser ammunition, or rockets for the launchers. Works anywhere, not only at the station.</summary>
    SelectAmmo = 8,
    /// <summary>Development servers only: free credits for testing. Arg: how many.</summary>
    DevGrantCredits = 9,
    // 10 was SwitchConfig (configurations were removed); not to be used again.
    /// <summary>Arg: drone type, Count: how many (0 means one).</summary>
    BuyDrone = 11,
    /// <summary>Arg: item id, Target: drone id.</summary>
    EquipDrone = 12,
    /// <summary>Takes every item off the ship, its drones and its pet, and the pet's modules out.</summary>
    UnequipAll = 13,
    /// <summary>Arg: drone id. Its items go to the inventory; needs selling unlocked; at the station it is at.</summary>
    SellDrone = 14,
    // 15 and 16 were SaveLayout and RestoreLayout (there are named fittings now); not to be used again.
    /// <summary>Arg: item id (in a <see cref="HangarBulkPacket"/> drones too). Needs selling unlocked; at the station it is at.</summary>
    SellItem = 17,
    // 18 was UpgradeDrone (paid upgrades were removed); not to be used again.
    /// <summary>
    /// Arg: material type (0: every one the station takes), Count: how many units (0: all). Only at a station;
    /// pirate materials (for energy) only at the outpost's (5-4).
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
    // 24 was SetAutomation (launchers no longer join in a laser attack by themselves); not to be used again.
    /// <summary>Buys Count pets (0 means one); at a station.</summary>
    BuyPet = 25,
    // 26 was UpgradePet (paid upgrades were removed); not to be used again.
    /// <summary>Buys Count (0 means one) of pet module Arg (a <see cref="Economy.PetModule"/>); at a station.</summary>
    BuyPetModule = 27,
    /// <summary>Puts pet module Arg into a slot of the ship's pet (Count 1) or takes it out (Count 0); only at a station.</summary>
    FitPetModule = 28,
    /// <summary>Arg: item id. Fits a laser to the pet; only at a station.</summary>
    EquipPet = 29,
    /// <summary>Arg: item id. Takes it off the pet; only at a station.</summary>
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
    // 37 was UpgradeShip (paid upgrades were removed); not to be used again.
    // 38 was LearnSkill (skill points were removed); not to be used again.
    /// <summary>Takes quest Arg; allowed anywhere.</summary>
    AcceptQuest = 39,
    /// <summary>Gives up quest Arg (its progress is lost; it may be taken again); allowed anywhere.</summary>
    AbandonQuest = 40,
    /// <summary>Collects the reward of quest Arg once it reached its target; allowed anywhere.</summary>
    ClaimQuest = 41,
    /// <summary>Puts Count of the free XP into skill Arg (<see cref="Progression.SkillType"/>); allowed anywhere.</summary>
    InvestXp = 42,
    /// <summary>Development servers only (testing): Arg free XP; negative takes that much away again (at most all).</summary>
    DevGrantXp = 43,
    /// <summary>Development servers only (testing): opens every closed line (Count 1) or closes them again (Count 0).</summary>
    DevOpenLines = 44,
    /// <summary>
    /// Development servers only (testing): takes Count XP back out of skill Arg (<see cref="Progression.SkillType"/>) into
    /// the free XP; Arg 0: all the XP of every skill.
    /// </summary>
    DevTakeBackXp = 45,
    /// <summary>
    /// Buys a lost ship again with everything that was on it (Arg: <see cref="Economy.ShipLoss.Id"/>), each item in its
    /// old place, and flies it; only at a base station.
    /// </summary>
    Rebuy = 46,
    /// <summary>
    /// Puts drone Arg (0: all there is room for) with the ship (Count 1) or takes it off (Count 0; 0: all); only at a base
    /// station.
    /// </summary>
    SetShipDrone = 47,
    /// <summary>Puts pet Arg with the ship, in place of the one there (Count 1), or takes the ship's off (Count 0); only at a base station.</summary>
    SetShipPet = 48,
    // 49 and 50 were DepotStore and DepotTake (things are moved with a StoragePacket); not to be used again.
    /// <summary>
    /// Refines materials in the station's inventory into Count of part Arg (<see cref="Industry.PartType"/>); only at a base station.
    /// </summary>
    Refine = 51,
    /// <summary>Development servers only (testing): Arg units of every material into the inventory of the station the ship is at, else into its hold.</summary>
    DevGrantMaterials = 52,
    /// <summary>Buys the original blueprint of a product (Arg: <see cref="Industry.Product.ToId"/>) into the station's inventory; only at a base station.</summary>
    BuyBlueprint = 53,
    /// <summary>Starts building Count runs with blueprint Arg; this and the next two only at a base station.</summary>
    StartJob = 54,
    /// <summary>Collects finished job Arg of this station (0: every finished one).</summary>
    CollectJobs = 55,
    /// <summary>Calls job Arg of this station off: the parts come back, the fee does not.</summary>
    CancelJob = 56,
    /// <summary>
    /// Researches original blueprint Arg by Count levels (Target: <see cref="Industry.JobKind"/>, the parts or the time); this and the
    /// next two only at a base station.
    /// </summary>
    StartResearch = 57,
    /// <summary>Makes Target copies of original blueprint Arg, each good for Count runs.</summary>
    CopyBlueprint = 58,
    /// <summary>Takes Count unfitted items of model Arg (<see cref="Economy.ItemType"/>) apart: some of their parts go into the station's inventory.</summary>
    Dismantle = 59,
    /// <summary>Throws blueprint copy Arg away, if it is within reach.</summary>
    DiscardBlueprint = 60,
    /// <summary>
    /// Only in a <see cref="HangarBulkPacket"/>: puts the things (items, drones, a pet, spare pet modules; <see cref="Economy.LoadoutRules"/>)
    /// on the ship, wherever there is room or first at the packet's target; only at a base station.
    /// </summary>
    PutOn = 61,
    /// <summary>Only in a <see cref="HangarBulkPacket"/>: takes the things off the ship again; only at a base station.</summary>
    TakeOff = 62,
    /// <summary>The pilot read what moved when its hangar was put at stations (<see cref="Economy.MoveNotice"/>); anywhere.</summary>
    DismissMoveNotice = 63,
    /// <summary>Development servers only (testing): everything kept anywhere, and every ship, comes to this base station.</summary>
    DevBringAll = 64,
    /// <summary>Flies a starter ship from here: one parked at this base, or a new one with its lasers, for free; only at a base station.</summary>
    TakeStarter = 65,
    /// <summary>
    /// How much of ammunition Arg the ship's hold is filled up to at stations (Count, 0: none of it; <see cref="Economy.OwnedShip.Refill"/>).
    /// Arg 0: what is selected again (Count 1) or nothing at all (Count 0). Anywhere.
    /// </summary>
    SetRefill = 66,
    /// <summary>
    /// Puts named fitting Arg (<see cref="Economy.SavedFitting"/>) on the ship, with the things within reach; this and <see cref="BuyMissing"/> only at a
    /// base station.
    /// </summary>
    ApplyFitting = 67,
    /// <summary>Forgets named fitting Arg; anywhere.</summary>
    DeleteFitting = 68,
    /// <summary>Buys what is not here of named fitting Arg for the ship, and puts it on.</summary>
    BuyMissing = 69,
}
