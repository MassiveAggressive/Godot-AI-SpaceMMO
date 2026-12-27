namespace SpaceMMO.Shared.Economy;

/// <summary>Why a hangar action was refused. Values are part of the protocol.</summary>
public enum HangarError : byte
{
    None = 0,
    NotEnoughCredits = 1,
    UnknownShip = 2,
    UnknownItem = 3,
    UnknownAmmo = 4,
    AlreadyOwned = 5,
    NotOwned = 6,
    NoFreeSlot = 7,
    AlreadyEquipped = 8,
    NotEquipped = 9,
    MaxLevel = 10,
    InventoryFull = 11,
    InvalidCount = 12,
    /// <summary>Only at a station.</summary>
    NotDocked = 13,
    /// <summary>A development command on a server not started for development.</summary>
    NotAllowed = 14,
    /// <summary>Not while the ship is destroyed.</summary>
    ShipDestroyed = 15,
    /// <summary>Asked again too soon.</summary>
    TooSoon = 16,
    /// <summary>Drones and the pet carry only lasers.</summary>
    NotForDrone = 17,
    // 18 was TooManyDrones (a pilot may own as many as it likes now); not to be used again.
    // 19 was NothingSaved; not to be used again.
    NotEnoughEter = 20,
    /// <summary>Selling needs the password once per session first.</summary>
    SellLocked = 21,
    /// <summary>Ships are never sold.</summary>
    NotForSale = 22,
    /// <summary>The pilot has no pet yet.</summary>
    NoPet = 23,
    /// <summary>No longer sent: a destroyed pet is repaired at once (the value stays taken).</summary>
    PetNotReady = 24,
    // 25..28 were the mine layers' errors: gone, never reused.
    /// <summary>No longer sent (extras are gone); never reused.</summary>
    NoExtra = 29,
    NoSuchMap = 30,
    SameMap = 31,
    /// <summary>The station is an outpost (5-4): nothing is fitted, taken off or changed there.</summary>
    NoHangar = 32,
    /// <summary>No longer sent (the teleporter is gone); never reused.</summary>
    NoTeleport = 33,
    /// <summary>Pirate materials are traded (for energy) only at the outpost (5-4).</summary>
    NotAtOutpost = 34,
    /// <summary>No longer sent (the trade posts are gone: materials are sold anywhere at a station, <see cref="NotDocked"/>); never reused.</summary>
    NotAtTradePost = 35,
    /// <summary>The material strengthens nothing.</summary>
    CannotBoost = 36,
    /// <summary>The pet is not out or not close enough to pass materials.</summary>
    PetTooFar = 37,
    /// <summary>The hold it should go into is full.</summary>
    HoldFull = 38,
    // 39 was too few skill points: gone, never reused.
    /// <summary>The quest is already taken, already finished, or too many are taken.</summary>
    QuestUnavailable = 40,
    /// <summary>The quest is not taken.</summary>
    QuestNotActive = 41,
    /// <summary>The quest has not reached its target yet.</summary>
    QuestNotDone = 42,
    /// <summary>A skill is not high enough for it, or its line is still closed (<see cref="HangarResult.Missing"/>).</summary>
    SkillTooLow = 43,
    /// <summary>The skill cannot learn yet (<see cref="Progression.Requirements.CanLearn"/>).</summary>
    SkillClosed = 44,
    NotEnoughFreeXp = 45,
    /// <summary>The pilot has <see cref="HangarRules.MaxShips"/> ships.</summary>
    TooManyShips = 46,
    /// <summary>The ship already has as many drones as it takes.</summary>
    TooManyOnShip = 47,
    /// <summary>The drone is not put with that ship.</summary>
    DroneNotOnShip = 48,
    /// <summary>The pet is not put with that ship.</summary>
    PetNotOnShip = 49,
    /// <summary>The outpost has no refinery and runs no jobs.</summary>
    NoDepot = 50,
    /// <summary>The station's inventory does not hold what the parts take.</summary>
    NotEnoughMaterials = 51,
    /// <summary>The pilot does not have that blueprint.</summary>
    NoBlueprint = 52,
    /// <summary>A job is being built with that blueprint already.</summary>
    BlueprintInUse = 53,
    /// <summary>As many jobs as the pilot can run are there (finished ones count until collected).</summary>
    NoJobSlot = 54,
    /// <summary>The station's inventory does not hold the parts the job takes.</summary>
    NotEnoughParts = 55,
    NoSuchJob = 56,
    JobNotDone = 57,
    /// <summary>More than <see cref="HangarRules.MaxAmmo"/> of one ammunition.</summary>
    AmmoFull = 58,
    /// <summary>Only an original blueprint is researched or copied.</summary>
    NotOriginal = 59,
    /// <summary>The copy is not good for that many runs any more.</summary>
    NotEnoughRuns = 60,
    /// <summary>A blueprint is being researched or copied already.</summary>
    NoResearchSlot = 61,
    /// <summary>More than <see cref="Industry.ResearchCatalog.MaxCopies"/> copies.</summary>
    TooManyCopies = 62,
    /// <summary>That item cannot be taken apart (it is not built either).</summary>
    CannotDismantle = 63,
    /// <summary>The ship is too weak to take drones or a pet (<see cref="Gameplay.ShipStats.DroneBays"/>, <see cref="Gameplay.ShipStats.PetBay"/>).</summary>
    ShipTooWeak = 64,
    /// <summary>The ship or the thing is at another station, or the pilot is at none.</summary>
    NotHere = 65,
    /// <summary>It is on another ship here: it has to come off first.</summary>
    OnOtherShip = 66,
    /// <summary>It is kept there already.</summary>
    AlreadyThere = 67,
    /// <summary>A pet's hold takes only raw materials.</summary>
    OnlyMaterials = 68,
    /// <summary>Given with the starter ship: it cannot be sold or taken apart (<see cref="OwnedItem.Free"/>).</summary>
    FreeItem = 69,
    /// <summary>There is no named fitting with that number.</summary>
    NoSuchFitting = 70,
    /// <summary>As many named fittings as a pilot may keep (<see cref="SavedFittingRules.MaxFittings"/>).</summary>
    TooManyFittings = 71,
    /// <summary>The fitting is for another model of ship.</summary>
    WrongShip = 72,
    /// <summary>Everything the fitting takes is here.</summary>
    NothingMissing = 73,
    /// <summary>A fitting needs a name.</summary>
    InvalidName = 74,
}
