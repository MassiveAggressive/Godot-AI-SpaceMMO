using System.Text.Json.Serialization;
using LiteNetLib.Utils;
using SpaceMMO.Shared.Gameplay;
using SpaceMMO.Shared.Industry;
using SpaceMMO.Shared.Progression;

namespace SpaceMMO.Shared.Economy;

/// <summary>
/// What a pilot owns: credits, Eter, energy, ships (one of them active), drones, items, ammunition and raw materials.
/// Every ship has one layout of fitted items, on itself, its drones and its pet (see <see cref="OwnedItem"/>: items are
/// a shared pool, one item can be fitted to several ships). The drones and the pet put with the active ship fly with it. Changed only through <see cref="HangarRules"/>, on the server; the client gets a copy in every
/// <c>HangarPacket</c>.
/// <para>
/// Plain properties so the server can store it as JSON. <see cref="Credits"/> is stored in its own column and
/// set again after loading; <see cref="Normalize"/> brings older saved hangars up to date.
/// </para>
/// </summary>
public sealed class HangarState
{
    /// <summary>
    /// The save format this code writes. Raise it whenever a saved hangar may hold something older code does not know
    /// (a new field, a new enum value or catalog entry that can be owned): a server meeting a hangar written by a newer
    /// version than its own refuses the pilot instead of loading it and saving it back with the unknown parts dropped.
    /// </summary>
    public const int CurrentSchemaVersion = 16;

    /// <summary>
    /// The oldest save format still loaded. Hangars saved before it start over with the starter kit (the old one is kept in
    /// the history): format 2 did away with configurations, generators and extras, format 5 brought
    /// skills that rise by use and what they open (6 did away with upgrades: only the levels are dropped).
    /// </summary>
    public const int OldestKeptVersion = 5;

    /// <summary>The save format the hangar was written in (0: before versions were written); stamped on every save.</summary>
    public int SchemaVersion { get; set; }

    public long Credits { get; set; }
    /// <summary>The second currency, from NPCs on maps of tier 5 and beyond; buys the special equipment.</summary>
    public long Eter { get; set; }
    /// <summary>The pirates' currency: paid at the outpost (5-4) for ore picked up on 5-5. Nothing costs it yet.</summary>
    public long Energy { get; set; }
    /// <summary>The ship flown (one of <see cref="Ships"/>); its model is <see cref="ActiveType"/>.</summary>
    public ShipId ActiveShip { get; set; } = ShipType.Starter;
    /// <summary>The ships owned, also several of the same model.</summary>
    public List<OwnedShip> Ships { get; set; } = [];
    /// <summary>The number the next ship gets that is not the first of its model.</summary>
    public int NextShipId { get; set; } = FirstShipId;
    public const int FirstShipId = 1000;
    public List<OwnedItem> Items { get; set; } = [];
    public List<OwnedDrone> Drones { get; set; } = [];
    /// <summary>Rounds of each ammunition type and rockets (none is unlimited).</summary>
    public Dictionary<AmmoType, int> Ammo { get; set; } = new();
    public AmmoType SelectedAmmo { get; set; } = AmmoType.Standard;
    /// <summary>The rockets the launchers fire.</summary>
    public AmmoType SelectedRocket { get; set; } = AmmoType.Rocket1;
    /// <summary>The next id for an item, a drone, a pet...</summary>
    public int NextItemId { get; set; } = 1;
    /// <summary>Where every item was fitted when the pilot last saved the layout (null: never saved).</summary>
    public List<ItemPlacement>? SavedLayout { get; set; }
    /// <summary>Raw materials in the ship's hold (at most <see cref="CargoCapacity"/> units in all).</summary>
    public Dictionary<MaterialType, int> Materials { get; set; } = new();
    /// <summary>Raw materials in the station depot (no limit, the same at both bases; <see cref="IndustryRules"/>). Safe when a ship is lost.</summary>
    public Dictionary<MaterialType, int> Depot { get; set; } = new();
    /// <summary>Parts made by the refinery; they stay in the depot.</summary>
    public Dictionary<PartType, int> Parts { get; set; } = new();
    /// <summary>Blueprints: originals bought, copies made or found; and the jobs running with them now.</summary>
    public List<OwnedBlueprint> Blueprints { get; set; } = [];
    public List<IndustryJob> Jobs { get; set; } = [];
    /// <summary>Development servers build faster for testing (times this); not saved.</summary>
    [JsonIgnore]
    public double JobSpeed { get; set; } = 1;
    /// <summary>
    /// When (real time, Unix ms UTC) each boost of the shield or the speed paid for with titanium or xenon runs out: it runs in real
    /// time, played or not.
    /// </summary>
    public Dictionary<MaterialType, long> BoostEndsMs { get; set; } = new();

    /// <summary>The real clock (Unix ms UTC) the boosts run by; tests set their own.</summary>
    public static Func<long> UtcNowMs { get; set; } = () => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
    /// <summary>Laser rounds still strengthened by the Lumen put in (one unit covers <see cref="MaterialCatalog.LaserRoundsPerUnit"/>).</summary>
    public int LaserBoostRounds { get; set; }
    /// <summary>Rockets still strengthened by the Pyrox put in (one each).</summary>
    public int RocketBoostRounds { get; set; }
    /// <summary>Drone formations bought (the default one is everyone's and not listed).</summary>
    public List<FormationType> Formations { get; set; } = [];
    /// <summary>The pets owned, as many as the pilot likes; one flies at a time (<see cref="ActivePet"/>).</summary>
    public List<OwnedPet> Pets { get; set; } = [];
    /// <summary>Pet modules that are in no pet, by kind.</summary>
    public Dictionary<PetModule, int> PetModules { get; set; } = new();
    /// <summary>Only in hangars saved when a pilot had one pet: <see cref="Normalize"/> moves it to <see cref="Pets"/>.</summary>
    [JsonPropertyName("Pet"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public OwnedPet? OnlyPet { get; set; }
    /// <summary>The last ships lost with all that was on them, newest last (at most <see cref="MaxLosses"/>), to buy again.</summary>
    public List<ShipLoss> Losses { get; set; } = [];
    public const int MaxLosses = 3;
    /// <summary>How the drones fly around the ship.</summary>
    public FormationType ActiveFormation { get; set; } = FormationType.Default;
    /// <summary>Whether the rocket launchers join in when the lasers attack, or fire only when the pilot attacks with rockets.</summary>
    public bool AutoRockets { get; set; } = true;
    /// <summary>The XP of each skill, free XP and the lines opened (<see cref="SkillRules"/>).</summary>
    public SkillState Skills { get; set; } = new();
    /// <summary>Quests taken and finished (<see cref="QuestRules"/>).</summary>
    public QuestState Quests { get; set; } = new();
    /// <summary>Standard rounds a new pilot starts with.</summary>
    public const int StarterAmmo = 10_000;

    /// <summary>Credits a new pilot starts with.</summary>
    public const long StarterCredits = 5_000;

    /// <summary>LZ-1 lasers a new pilot starts with (all the starter ship's weapon slots).</summary>
    public const int StarterLasers = 3;

    /// <summary>
    /// A new pilot's hangar: the starter ship with <see cref="StarterLasers"/> LZ-1 lasers and
    /// <see cref="StarterAmmo"/> standard rounds.
    /// </summary>
    public static HangarState CreateStarter(long credits = 0)
    {
        var state = new HangarState
        {
            Credits = credits,
            Ammo = { [AmmoType.Standard] = StarterAmmo },
        };
        state.GiveStarterShip();
        return state;
    }

    /// <summary>
    /// Makes sure the pilot can always fly and fight: a starter ship if it has none, and when nothing is fitted to it,
    /// lasers from the inventory in its slots, as strong as leave power and CPU for the others (<see cref="Fitting.PickFor"/>), or
    /// new LZ-1 up to <see cref="StarterLasers"/>. Returns how many LZ-1 were given.
    /// </summary>
    internal int GiveStarterShip()
    {
        var starters = Ships.Where(owned => owned.Type == ShipType.Starter).ToList();
        if (starters.Exists(owned => ItemsOn(owned.Id).Any())) return 0;
        var ship = (starters.FirstOrDefault() ?? AddShip(ShipType.Starter)).Id;
        var own = StarterPicks(Items.Where(item => !item.IsTakenIn(ship)));
        foreach (var item in own) Fit(item, ship);
        for (var i = own.Count; i < StarterLasers; i++) Fit(AddItem(ItemType.Laser1), ship);
        return StarterLasers - own.Count;
    }

    /// <summary>Which of <paramref name="items"/> would arm an empty starter ship.</summary>
    internal List<OwnedItem> StarterPicks(IEnumerable<OwnedItem> items) =>
        Fitting.PickFor(ShipType.Starter, items.Where(item => ItemCatalog.Get(item.Type).IsLaser && CanUse(item.Type)),
            StarterLasers, ItemType.Laser1);

    /// <summary>
    /// Fits <paramref name="item"/> to <paramref name="ship"/>: on the ship itself as the last thing fitted there (it gets
    /// what the others leave of the power and CPU, <see cref="Fitting"/>), on one of its drones or on the pet.
    /// </summary>
    internal void Fit(OwnedItem item, ShipId ship, int drone = 0, bool pet = false)
    {
        var order = drone > 0 || pet ? 0 : ItemsOn(ship).Select(other => other.FitOn(ship)!.Order).DefaultIfEmpty(0).Max() + 1;
        item.Place(ship, drone, pet, order);
    }

    /// <summary>
    /// A new ship, without drones or the pet. It gets its model's number if no ship has it (one to be bought again counts
    /// too, <see cref="Losses"/>), else the next one.
    /// </summary>
    internal OwnedShip AddShip(ShipType type)
    {
        ShipId id = type;
        if (Owns(id) || Losses.Exists(loss => loss.Ship == id)) id = new ShipId(NextShipId++);
        foreach (var item in Items) item.TakeOff(id); // places left from a ship lost for good
        var ship = new OwnedShip { Id = id, Type = type };
        Ships.Add(ship);
        return ship;
    }

    public OwnedShip? FindShip(ShipId ship) => Ships.Find(owned => owned.Id == ship);

    public bool Owns(ShipId ship) => FindShip(ship) is not null;

    /// <summary>How many ships of a model the pilot has.</summary>
    public int CountShips(ShipType type) => Ships.Count(ship => ship.Type == type);

    /// <summary>A ship's model (for one not owned, what its number says).</summary>
    public ShipType TypeOf(ShipId ship) => FindShip(ship)?.Type ?? (ShipType)ship.Value;

    /// <summary>The model of the ship flown.</summary>
    [JsonIgnore]
    public ShipType ActiveType => TypeOf(ActiveShip);

    /// <summary>A ship's name: its model's, numbered from the second of the same model on.</summary>
    public string ShipName(ShipId ship)
    {
        var type = TypeOf(ship);
        var number = Ships.Where(owned => owned.Type == type).TakeWhile(owned => owned.Id != ship).Count() + 1;
        var name = ShipCatalog.Get(type).Name;
        return number > 1 && Owns(ship) ? $"{name} {number}" : name;
    }

    /// <summary>The drones put with a ship.</summary>
    public IEnumerable<OwnedDrone> DronesOf(ShipId ship) =>
        FindShip(ship) is { } owned ? Drones.Where(drone => owned.Drones.Contains(drone.Id)) : [];

    public OwnedPet? FindPet(int id) => Pets.Find(pet => pet.Id == id);

    /// <summary>The pet put with <paramref name="ship"/>, if any.</summary>
    public OwnedPet? PetOf(ShipId ship) => FindShip(ship) is { Pet: > 0 } owned ? FindPet(owned.Pet) : null;

    /// <summary>The pet that goes with the ship flown (the others wait in the hangar, with what they hold).</summary>
    [JsonIgnore]
    public OwnedPet? ActivePet => PetOf(ActiveShip);

    public OwnedItem? FindItem(int id) => Items.Find(item => item.Id == id);

    public OwnedDrone? FindDrone(int id) => Drones.Find(drone => drone.Id == id);

    /// <summary>Items fitted to <paramref name="ship"/> itself.</summary>
    public IEnumerable<OwnedItem> ItemsOn(ShipId ship) => Items.Where(item => item.IsIn(ship));

    /// <summary>Items on drone <paramref name="droneId"/> while <paramref name="ship"/> flies.</summary>
    public IEnumerable<OwnedItem> ItemsOnDrone(int droneId, ShipId ship) => Items.Where(item => item.IsOnDrone(droneId, ship));

    /// <summary>Items on the pet while <paramref name="ship"/> flies.</summary>
    public IEnumerable<OwnedItem> ItemsOnPet(ShipId ship) => Items.Where(item => item.IsOnPet(ship));

    /// <summary>
    /// The items that work while <paramref name="ship"/> flies: on it and on the drones that fly
    /// (<see cref="FlyingDronesOf"/>), as far as the pilot's skills allow them and, on the ship itself, its power and CPU
    /// feed them (<see cref="Fitting"/>); the others do nothing.
    /// </summary>
    public IEnumerable<OwnedItem> WorkingItems(ShipId ship)
    {
        var flying = FlyingDronesOf(ship).Select(drone => drone.Id).ToHashSet();
        var online = Fitting.Of(this, ship).Online;
        return Items.Where(item => online.Contains(item.Id)
                                   || (item.DroneIn(ship) is { } drone && flying.Contains(drone) && CanUse(item.Type)));
    }

    /// <summary>The items in use: those that work on the active ship and its drones.</summary>
    [JsonIgnore]
    public IEnumerable<OwnedItem> ActiveItems => WorkingItems(ActiveShip);

    /// <summary>
    /// The drones that fly with a ship: of those put with it as many as drone control allows
    /// (<see cref="Requirements.DroneLimit"/>), those with the most slots first.
    /// </summary>
    public IEnumerable<OwnedDrone> FlyingDronesOf(ShipId ship) =>
        DronesOf(ship).Where(drone => Requirements.Meets(Skills, Requirements.For(drone.Type)))
            .OrderByDescending(drone => DroneCatalog.Get(drone.Type).Slots)
            .Take(Requirements.DroneLimit(Skills));

    /// <summary>The drones that fly now, with the active ship.</summary>
    [JsonIgnore]
    public IEnumerable<OwnedDrone> FlyingDrones => FlyingDronesOf(ActiveShip);

    /// <summary>Whether the pilot's skills allow an item, or a kind of ammunition.</summary>
    public bool CanUse(ItemType type) => Requirements.Meets(Skills, Requirements.For(type));
    public bool CanUse(AmmoType type) => Requirements.Meets(Skills, Requirements.For(type));

    /// <summary>Whether the pilot has a pet with the active ship and may use it.</summary>
    [JsonIgnore]
    public bool CanUsePet => ActivePet is not null && Requirements.Meets(Skills, Requirements.Pet);

    /// <summary>The level of the pilot's pets: it follows from pet control (<see cref="PetCatalog.LevelOf"/>).</summary>
    [JsonIgnore]
    public int PetLevel => PetCatalog.LevelOf(Skills);

    /// <summary>Whether the pilot can fly <paramref name="type"/> (the default always).</summary>
    public bool OwnsFormation(FormationType type) => type == FormationType.Default || Formations.Contains(type);

    public int MaterialCount(MaterialType type) => Materials.GetValueOrDefault(type);

    public int DepotCount(MaterialType type) => Depot.GetValueOrDefault(type);
    public int PartCount(PartType type) => Parts.GetValueOrDefault(type);
    /// <summary>The original blueprint of a product (null: not bought).</summary>
    public OwnedBlueprint? BlueprintFor(Product product) => Blueprints.Find(owned => owned.Product == product && !owned.IsCopy);

    /// <summary>Units of raw materials in the hold.</summary>
    [JsonIgnore]
    public int MaterialsHeld => Materials.Values.Sum();

    /// <summary>How many units the active ship's hold takes.</summary>
    [JsonIgnore]
    public int CargoCapacity => ShipCatalog.IsPlayerShip(ActiveType) ? ShipCatalog.Get(ActiveType).Cargo : 0;

    /// <summary>Units of room left in the hold (none when a smaller ship holds more than it takes).</summary>
    [JsonIgnore]
    public int CargoRoom => Math.Max(0, CargoCapacity - MaterialsHeld);

    /// <summary>The active pet's hold: its size, what is in it and the room left (0 without one, <see cref="ActivePet"/>).</summary>
    public int PetCargoCapacity => ActivePet is null ? 0 : PetCatalog.Cargo(PetLevel);
    public int PetMaterialsHeld => ActivePet?.Materials.Values.Sum() ?? 0;
    public int PetCargoRoom => Math.Max(0, PetCargoCapacity - PetMaterialsHeld);
    public int PetMaterialCount(MaterialType type) => ActivePet?.Materials.GetValueOrDefault(type) ?? 0;

    /// <summary>Units of a material in the ship's and the pet's holds together (what can be sold).</summary>
    public int AllMaterialCount(MaterialType type) => MaterialCount(type) + PetMaterialCount(type);

    /// <summary>Real time (ms) left of a shield or speed boost (0 when it is not running).</summary>
    public long BoostLeft(MaterialType type) => Math.Max(0, BoostEndsMs.GetValueOrDefault(type) - UtcNowMs());

    /// <summary>Whether what a material strengthens is strengthened now (some of the boost is left).</summary>
    public bool IsActive(MaterialType type) => MaterialCatalog.Get(type).Use switch
    {
        MaterialUse.LaserAmmo => LaserBoostRounds > 0,
        MaterialUse.Rocket => RocketBoostRounds > 0,
        _ => IsBoosted(type),
    };

    /// <summary>Whether a shield or speed boost (Aegit, Velox) is running.</summary>
    public bool IsBoosted(MaterialType type) => BoostLeft(type) > 0;

    /// <summary>The amount of a currency the pilot has.</summary>
    public long Balance(Currency currency) => currency == Currency.Eter ? Eter : Credits;

    /// <summary>Rounds left.</summary>
    public int AmmoCount(AmmoType type) => Ammo.GetValueOrDefault(type);

    /// <summary>Drops what does not fit the catalogs (any more) and fills in what is missing after loading.</summary>
    public void Normalize()
    {
        Items.RemoveAll(item => !ItemCatalog.IsKnown(item.Type)); // kinds the game no longer has
        if (!AmmoCatalog.IsRocket(SelectedRocket)) SelectedRocket = AmmoType.Rocket1;
        if (!AmmoCatalog.IsLaser(SelectedAmmo)) SelectedAmmo = AmmoType.Standard;
        foreach (var type in Materials.Keys.Where(type => !MaterialCatalog.IsKnown(type) || Materials[type] <= 0).ToList())
            Materials.Remove(type);
        foreach (var type in Depot.Keys.Where(type => !MaterialCatalog.IsKnown(type) || Depot[type] <= 0).ToList())
            Depot.Remove(type);
        foreach (var type in Parts.Keys.Where(type => !RefineCatalog.IsKnown(type) || Parts[type] <= 0).ToList())
            Parts.Remove(type);
        Blueprints ??= [];
        Blueprints.RemoveAll(owned => !BlueprintCatalog.IsKnown(owned.Product));
        Jobs ??= [];
        Jobs.RemoveAll(job => !BlueprintCatalog.IsKnown(job.Product) || job.Count <= 0 || !Enum.IsDefined(job.Kind));
        Blueprints.RemoveAll(owned => owned.RunsLeft <= 0 && !Jobs.Exists(job => job.Blueprint == owned.Id)); // used up
        foreach (var blueprint in Blueprints)
        {
            blueprint.MaterialLevel = Math.Clamp(blueprint.MaterialLevel, 0, ResearchCatalog.MaxLevel);
            blueprint.TimeLevel = Math.Clamp(blueprint.TimeLevel, 0, ResearchCatalog.MaxLevel);
        }
        foreach (var job in Jobs)
            foreach (var type in job.Parts.Keys.Where(type => !RefineCatalog.IsKnown(type)).ToList()) job.Parts.Remove(type);
        foreach (var id in Blueprints.Select(owned => owned.Id).Concat(Jobs.Select(job => job.Id))) NextItemId = Math.Max(NextItemId, id + 1);
        foreach (var type in BoostEndsMs.Keys.Where(type => !MaterialCatalog.IsKnown(type) || !MaterialCatalog.IsTimed(type)).ToList())
            BoostEndsMs.Remove(type);
        Formations = Formations.Where(type => type != FormationType.Default && FormationCatalog.IsKnown(type)).Distinct().ToList();
        if (!OwnsFormation(ActiveFormation)) ActiveFormation = FormationType.Default;
        Losses ??= [];
        foreach (var loss in Losses)
        {
            if (loss.Type == 0) loss.Type = (ShipType)loss.Ship.Value; // saved when ships were known by their model
            loss.ShipDrones ??= loss.Drones.Select(drone => drone.Id).ToList();
        }
        Losses.RemoveAll(loss => !ShipCatalog.IsPlayerShip(loss.Type));
        foreach (var id in Items.Select(item => item.Id).Concat(Drones.Select(drone => drone.Id))) NextItemId = Math.Max(NextItemId, id + 1);
        Skills ??= new SkillState();
        Skills.Normalize(); // the pets and the rockets need them
        NormalizePets();
        NormalizeShips();
        NormalizeOrder();
        foreach (var loss in Losses)
        {
            loss.Items.RemoveAll(item => !ItemCatalog.IsKnown(item.Type));
            loss.Drones.RemoveAll(drone => !DroneCatalog.IsKnown(drone.Type));
        }
        foreach (var type in Ammo.Keys.Where(type => !AmmoCatalog.IsKnown(type) || Ammo[type] <= 0).ToList())
            Ammo.Remove(type);
        PickRocketInStock();
        Quests ??= new QuestState();
        Quests.Normalize();
    }

    /// <summary>
    /// Brings the one pet of older hangars, and the pets among the losses, up to date: each has an id, and modules in no
    /// slot are the pilot's (<see cref="PetModules"/>).
    /// </summary>
    private void NormalizePets()
    {
        Pets ??= [];
        PetModules ??= new();
        foreach (var type in PetModules.Keys.Where(type => !PetCatalog.IsKnown(type) || PetModules[type] <= 0).ToList()) PetModules.Remove(type);
        foreach (var id in Pets.Select(pet => pet.Id).Concat(Losses.Select(loss => loss.Pet?.Id ?? 0))) NextItemId = Math.Max(NextItemId, id + 1);
        if (OnlyPet is { } only)
        {
            only.Id = NextItemId++;
            foreach (var module in only.Modules?.Distinct().Except(only.Fitted).Where(PetCatalog.IsKnown) ?? []) StorePetModule(module);
            Pets.Add(only);
            foreach (var ship in Ships.Where(ship => ship.Pet == OwnedShip.TheOnlyPet || ship.Drones is null)) ship.Pet = only.Id;
            OnlyPet = null;
        }
        foreach (var pet in Losses.Select(loss => loss.Pet).OfType<OwnedPet>())
        {
            if (pet.Modules is { } lost) pet.Fitted = lost.Distinct().ToList(); // all of them were lost with it
            if (pet.Id == 0) pet.Id = NextItemId++;
            pet.Modules = null;
            pet.Fitted.RemoveAll(module => !PetCatalog.IsKnown(module));
        }
        foreach (var pet in Pets)
        {
            pet.Modules = null;
            pet.CollectGroups &= PetCollectGroup.All;
            foreach (var type in pet.Materials.Keys.Where(type => !MaterialCatalog.IsKnown(type) || pet.Materials[type] <= 0).ToList())
                pet.Materials.Remove(type);
        }
        TrimPetModules();
    }

    internal void StorePetModule(PetModule module, int count = 1) => PetModules[module] = PetModules.GetValueOrDefault(module) + count;

    /// <summary>Puts pet modules there is no slot for (any more) back with those in no pet.</summary>
    internal void TrimPetModules()
    {
        foreach (var pet in Pets)
        {
            var kept = pet.Fitted.Where(PetCatalog.IsKnown).Distinct().Take(PetCatalog.ModuleSlots(PetLevel)).ToList();
            foreach (var kind in pet.Fitted.Where(PetCatalog.IsKnown).GroupBy(module => module))
                if (kind.Count() - (kept.Contains(kind.Key) ? 1 : 0) is > 0 and var over) StorePetModule(kind.Key, over);
            pet.Fitted = kept;
            if (pet.ActiveModule != PetModule.None && !kept.Contains(pet.ActiveModule)) pet.ActiveModule = PetModule.None;
        }
    }

    private void NormalizeShips()
    {
        Ships = Ships.Where(ship => ShipCatalog.IsPlayerShip(ship.Type)).DistinctBy(ship => ship.Id).ToList();
        foreach (var ship in Ships)
        {
            ship.Drones ??= Drones.Select(drone => drone.Id).ToList(); // drones and the pet went with every ship then
            var stats = ShipCatalog.Get(ship.Type); // what the ship does not take (any more) waits in the hangar
            ship.Drones = ship.Drones.Where(id => FindDrone(id) is not null).Distinct().Take(stats.DroneBays).ToList();
            if (!stats.PetBay || FindPet(ship.Pet) is null) ship.Pet = 0;
        }
        TakeOffWhatIsGone();
        if (Ships.Count == 0) AddShip(ShipType.Starter);
        if (!Owns(ActiveShip)) ActiveShip = Ships[0].Id;
        foreach (var id in Ships.Select(ship => ship.Id).Concat(Losses.Select(loss => loss.Ship)))
            NextShipId = Math.Max(NextShipId, id.Value + 1);
        NextShipId = Math.Max(NextShipId, FirstShipId);
    }

    /// <summary>Items on a drone or a pet that is not with that ship (any more) go back to its inventory.</summary>
    internal void TakeOffWhatIsGone()
    {
        foreach (var ship in Ships)
            foreach (var item in Items.Where(item => item.FitOn(ship.Id) is { } fit
                         && ((fit.Drone > 0 && !ship.Drones.Contains(fit.Drone)) || (fit.Pet && ship.Pet == 0))))
                item.TakeOff(ship.Id);
    }

    /// <summary>
    /// Items fitted before there was power and CPU come after those with an order, the strongest first: if the ship cannot
    /// feed them all, the weakest stay offline.
    /// </summary>
    private void NormalizeOrder()
    {
        foreach (var ship in Ships)
        {
            var next = Fitting.Fitted(this, ship.Id).Max(item => (int?)item.FitOn(ship.Id)!.Order) ?? 0;
            foreach (var item in ItemsOn(ship.Id).Where(item => item.FitOn(ship.Id)!.Order <= 0)
                         .OrderByDescending(item => ItemCatalog.Get(item.Type).Power).ThenBy(item => item.Id).ToList())
                item.FitOn(ship.Id)!.Order = ++next;
        }
    }

    /// <summary>
    /// When none of the selected rocket is left but another kind is, selects that one (the weakest first), so the
    /// launchers keep firing. Returns whether the selection changed.
    /// </summary>
    public bool PickRocketInStock()
    {
        var picked = PickInStock(SelectedRocket, AmmoCatalog.Rockets);
        if (picked == SelectedRocket) return false;
        SelectedRocket = picked;
        return true;
    }

    private AmmoType PickInStock(AmmoType selected, IReadOnlyList<AmmoType> kinds)
    {
        if (AmmoCount(selected) > 0 && CanUse(selected)) return selected;
        foreach (var type in kinds)
            if (AmmoCount(type) > 0 && CanUse(type)) return type;
        return selected;
    }

    internal OwnedItem AddItem(ItemType type)
    {
        var item = new OwnedItem { Id = NextItemId++, Type = type };
        Items.Add(item);
        return item;
    }

    internal OwnedDrone AddDrone(DroneType type)
    {
        var drone = new OwnedDrone { Id = NextItemId++, Type = type };
        Drones.Add(drone);
        return drone;
    }

    internal OwnedPet AddPet()
    {
        var pet = new OwnedPet { Id = NextItemId++ };
        Pets.Add(pet);
        return pet;
    }

    // ---- Protocol ----

    public void Serialize(NetDataWriter writer)
    {
        writer.Put(Credits);
        writer.Put(Eter);
        writer.Put(Energy);
        writer.Put(ActiveShip.Value);
        writer.Put((byte)SelectedAmmo);
        writer.Put((byte)SelectedRocket);
        writer.Put((byte)Ships.Count);
        foreach (var ship in Ships)
        {
            writer.Put(ship.Id.Value);
            writer.Put((byte)ship.Type);
            writer.Put(ship.Pet);
            writer.Put((byte)ship.Drones.Count);
            foreach (var drone in ship.Drones) writer.Put(drone);
        }
        PutDrones(writer, Drones);
        writer.Put(Items.Count);
        foreach (var item in Items) PutItem(writer, item);
        writer.Put((byte)Ammo.Count);
        foreach (var (type, count) in Ammo)
        {
            writer.Put((byte)type);
            writer.Put(count);
        }
        writer.Put((byte)Formations.Count);
        foreach (var formation in Formations) writer.Put((byte)formation);
        writer.Put((byte)ActiveFormation);
        writer.Put(AutoRockets);
        writer.Put((ushort)Pets.Count);
        foreach (var pet in Pets) PutPet(writer, pet);
        writer.Put((byte)PetModules.Count);
        foreach (var (module, count) in PetModules)
        {
            writer.Put((byte)module);
            writer.Put(count);
        }
        writer.Put((byte)Losses.Count);
        foreach (var loss in Losses) loss.Serialize(writer);
        SerializeMaterials(writer);
        writer.Put((byte)Depot.Count);
        foreach (var (type, count) in Depot)
        {
            writer.Put((byte)type);
            writer.Put(count);
        }
        writer.Put((byte)Parts.Count);
        foreach (var (type, count) in Parts)
        {
            writer.Put((byte)type);
            writer.Put(count);
        }
        writer.Put(JobSpeed);
        writer.Put((ushort)Blueprints.Count);
        foreach (var blueprint in Blueprints)
        {
            writer.Put(blueprint.Id);
            writer.Put(blueprint.Product.ToId());
            writer.Put(blueprint.RunsLeft ?? -1);
            writer.Put((byte)blueprint.MaterialLevel);
            writer.Put((byte)blueprint.TimeLevel);
        }
        writer.Put((byte)Jobs.Count);
        foreach (var job in Jobs) job.Serialize(writer);
        Skills.Serialize(writer);
        Quests.Serialize(writer);
        writer.Put(SavedLayout is not null);
        if (SavedLayout is null) return;
        writer.Put(SavedLayout.Count);
        foreach (var place in SavedLayout)
        {
            writer.Put(place.Id);
            PutFits(writer, place.Fits);
        }
    }

    /// <summary>The materials part (also sent alone in a <c>MaterialsPacket</c>).</summary>
    public void SerializeMaterials(NetDataWriter writer)
    {
        PutMaterials(writer, Materials);
        // Boosts go as the time left, so the reader's clock may differ from this one.
        var running = BoostEndsMs.Keys.Where(IsBoosted).ToList();
        writer.Put((byte)running.Count);
        foreach (var type in running)
        {
            writer.Put((byte)type);
            writer.Put((int)Math.Min(int.MaxValue, BoostLeft(type)));
        }
        writer.Put(LaserBoostRounds);
        writer.Put(RocketBoostRounds);
        PutMaterials(writer, ActivePet?.Materials ?? []);
    }

    private static void PutMaterials(NetDataWriter writer, Dictionary<MaterialType, int> materials)
    {
        writer.Put((byte)materials.Count);
        foreach (var (type, count) in materials)
        {
            writer.Put((byte)type);
            writer.Put(count);
        }
    }

    private static void GetMaterials(NetDataReader reader, Dictionary<MaterialType, int> into)
    {
        into.Clear();
        int count = reader.GetByte();
        for (var i = 0; i < count; i++) into[(MaterialType)reader.GetByte()] = reader.GetInt();
    }

    /// <summary>Replaces the materials part with what <see cref="SerializeMaterials"/> wrote.</summary>
    public void ReadMaterials(NetDataReader reader)
    {
        GetMaterials(reader, Materials);
        BoostEndsMs.Clear();
        int count = reader.GetByte();
        for (var i = 0; i < count; i++) BoostEndsMs[(MaterialType)reader.GetByte()] = UtcNowMs() + reader.GetInt();
        LaserBoostRounds = reader.GetInt();
        RocketBoostRounds = reader.GetInt();
        GetMaterials(reader, ActivePet?.Materials ?? new Dictionary<MaterialType, int>());
    }

    public static HangarState Read(NetDataReader reader)
    {
        var state = new HangarState
        {
            Credits = reader.GetLong(),
            Eter = reader.GetLong(),
            Energy = reader.GetLong(),
            ActiveShip = new ShipId(reader.GetInt()),
            SelectedAmmo = (AmmoType)reader.GetByte(),
            SelectedRocket = (AmmoType)reader.GetByte(),
        };
        int ships = reader.GetByte();
        for (var i = 0; i < ships; i++)
        {
            var ship = new OwnedShip { Id = new ShipId(reader.GetInt()), Type = (ShipType)reader.GetByte(), Pet = reader.GetInt() };
            int with = reader.GetByte();
            for (var n = 0; n < with; n++) ship.Drones.Add(reader.GetInt());
            state.Ships.Add(ship);
        }
        state.Drones = GetDrones(reader);
        foreach (var drone in state.Drones) state.NextItemId = Math.Max(state.NextItemId, drone.Id + 1);
        var items = reader.GetInt();
        for (var i = 0; i < items; i++)
        {
            var item = GetItem(reader);
            state.Items.Add(item);
            state.NextItemId = Math.Max(state.NextItemId, item.Id + 1);
        }
        int ammo = reader.GetByte();
        for (var i = 0; i < ammo; i++) state.Ammo[(AmmoType)reader.GetByte()] = reader.GetInt();
        int formations = reader.GetByte();
        for (var i = 0; i < formations; i++) state.Formations.Add((FormationType)reader.GetByte());
        state.ActiveFormation = (FormationType)reader.GetByte();
        state.AutoRockets = reader.GetBool();
        int pets = reader.GetUShort();
        for (var i = 0; i < pets; i++) state.Pets.Add(GetPet(reader));
        int modules = reader.GetByte();
        for (var i = 0; i < modules; i++) state.PetModules[(PetModule)reader.GetByte()] = reader.GetInt();
        foreach (var pet in state.Pets) state.NextItemId = Math.Max(state.NextItemId, pet.Id + 1);
        int losses = reader.GetByte();
        for (var i = 0; i < losses; i++) state.Losses.Add(ShipLoss.Read(reader));
        state.ReadMaterials(reader);
        int depot = reader.GetByte();
        for (var i = 0; i < depot; i++) state.Depot[(MaterialType)reader.GetByte()] = reader.GetInt();
        int parts = reader.GetByte();
        for (var i = 0; i < parts; i++) state.Parts[(PartType)reader.GetByte()] = reader.GetInt();
        state.JobSpeed = reader.GetDouble();
        int blueprints = reader.GetUShort();
        for (var i = 0; i < blueprints; i++)
            state.Blueprints.Add(new OwnedBlueprint
            {
                Id = reader.GetInt(), Product = Product.FromId(reader.GetInt()),
                RunsLeft = reader.GetInt() is >= 0 and var runs ? runs : null,
                MaterialLevel = reader.GetByte(), TimeLevel = reader.GetByte(),
            });
        int jobs = reader.GetByte();
        for (var i = 0; i < jobs; i++) state.Jobs.Add(IndustryJob.Read(reader));
        state.Skills = SkillState.Read(reader);
        state.Quests = QuestState.Read(reader);
        if (!reader.GetBool()) return state;
        var saved = reader.GetInt();
        state.SavedLayout = new List<ItemPlacement>(saved);
        for (var i = 0; i < saved; i++)
            state.SavedLayout.Add(new ItemPlacement
            {
                Id = reader.GetInt(),
                Fits = GetFits(reader),
            });
        return state;
    }

    internal static void PutDrones(NetDataWriter writer, List<OwnedDrone> drones)
    {
        writer.Put((ushort)drones.Count);
        foreach (var drone in drones)
        {
            writer.Put(drone.Id);
            writer.Put((byte)drone.Type);
        }
    }

    internal static List<OwnedDrone> GetDrones(NetDataReader reader)
    {
        int count = reader.GetUShort();
        var drones = new List<OwnedDrone>(count);
        for (var i = 0; i < count; i++) drones.Add(new OwnedDrone { Id = reader.GetInt(), Type = (DroneType)reader.GetByte() });
        return drones;
    }

    internal static void PutItem(NetDataWriter writer, OwnedItem item)
    {
        writer.Put(item.Id);
        writer.Put((byte)item.Type);
        PutFits(writer, item.Fits);
    }

    internal static OwnedItem GetItem(NetDataReader reader) =>
        new() { Id = reader.GetInt(), Type = (ItemType)reader.GetByte(), Fits = GetFits(reader) };

    internal static void PutPet(NetDataWriter writer, OwnedPet pet)
    {
        writer.Put(pet.Id);
        writer.Put((byte)pet.ActiveModule);
        writer.Put((byte)pet.CollectGroups);
        writer.Put(pet.Out);
        writer.Put((byte)pet.Fitted.Count);
        foreach (var module in pet.Fitted) writer.Put((byte)module);
        PutMaterials(writer, pet.Materials);
    }

    internal static OwnedPet GetPet(NetDataReader reader)
    {
        var pet = new OwnedPet
        {
            Id = reader.GetInt(),
            ActiveModule = (PetModule)reader.GetByte(),
            CollectGroups = (PetCollectGroup)reader.GetByte(),
            Out = reader.GetBool(),
        };
        int fitted = reader.GetByte();
        for (var i = 0; i < fitted; i++) pet.Fitted.Add((PetModule)reader.GetByte());
        GetMaterials(reader, pet.Materials);
        return pet;
    }

    private static void PutFits(NetDataWriter writer, List<ItemFit> fits)
    {
        writer.Put((ushort)fits.Count);
        foreach (var fit in fits)
        {
            writer.Put(fit.Ship.Value);
            writer.Put(fit.Drone);
            writer.Put(fit.Pet);
            writer.Put(fit.Order);
        }
    }

    private static List<ItemFit> GetFits(NetDataReader reader)
    {
        int count = reader.GetUShort();
        var fits = new List<ItemFit>(count);
        for (var i = 0; i < count; i++)
            fits.Add(new ItemFit { Ship = new ShipId(reader.GetInt()), Drone = reader.GetInt(), Pet = reader.GetBool(), Order = reader.GetInt() });
        return fits;
    }
}
