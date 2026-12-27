using System.Text.Json.Serialization;
using LiteNetLib.Utils;
using SpaceMMO.Shared.Gameplay;
using SpaceMMO.Shared.Industry;
using SpaceMMO.Shared.Progression;
using SpaceMMO.Shared.World;

namespace SpaceMMO.Shared.Economy;

/// <summary>
/// What a pilot owns: credits, Eter, energy, ships (one of them active), drones, items, ammunition and raw materials.
/// Everything is in one place (<see cref="Place"/>): fitted to a ship, in a ship's or a pet's hold, or at a station, and can be used only where the
/// pilot is (<see cref="Station"/>, <see cref="IsHere(Place)"/>). The drones and the pet put with the active ship fly with it. Changed only through <see cref="HangarRules"/>, on the server; the client gets a copy in every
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
    public const int CurrentSchemaVersion = 19;

    /// <summary>The first save format in which everything has a place; older hangars are put at one station (<see cref="Normalize"/>).</summary>
    public const int PlacesVersion = 17;

    /// <summary>The first save format in which ammunition is kept in holds and at stations; before, it was the pilot's.</summary>
    public const int AmmoPlacesVersion = 18;

    /// <summary>
    /// The first save format in which parts, blueprints and jobs are at a station too (before, they were the pilot's), and with named fittings
    /// (<see cref="Fittings"/>) instead of one saved layout.
    /// </summary>
    public const int IndustryPlacesVersion = 19;

    /// <summary>
    /// The oldest save format still loaded. Hangars saved before it start over with the starter kit (the old one is kept in
    /// the history): format 2 did away with configurations, generators and extras, format 5 brought
    /// skills that rise by use and what they open (6 did away with upgrades: only the levels are dropped).
    /// </summary>
    public const int OldestKeptVersion = 5;

    /// <summary>
    /// The station the pilot is at now, by its map (0: none, out in space). Not part of what is owned: the server sets it from
    /// the ship's position before every command, the client for what it shows.
    /// </summary>
    [JsonIgnore]
    public int Station { get; set; }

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
    public AmmoType SelectedAmmo { get; set; } = AmmoType.Standard;
    /// <summary>The rockets the launchers fire.</summary>
    public AmmoType SelectedRocket { get; set; } = AmmoType.Rocket1;
    /// <summary>The next id for an item, a drone, a pet...</summary>
    public int NextItemId { get; set; } = 1;
    /// <summary>Named fittings, to put on any ship of their model (<see cref="SavedFittingRules"/>).</summary>
    public List<SavedFitting> Fittings { get; set; } = [];
    /// <summary>Only in hangars saved before <see cref="IndustryPlacesVersion"/>: where every item was when the pilot saved the layout of all ships.</summary>
    [JsonPropertyName("SavedLayout"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public List<ItemPlacement>? OldLayout { get; set; }
    /// <summary>The goods the pilot keeps at each station (by its map; no limit). Safe when a ship is lost.</summary>
    public Dictionary<int, Store> Stations { get; set; } = new();
    /// <summary>What a pilot is told once after its hangar was put at stations (null: nothing).</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public MoveNotice? Notice { get; set; }
    /// <summary>Only in hangars saved before things had a place: the hold of the ship flown, the depot, the pet modules in no pet (<see cref="Normalize"/>).</summary>
    [JsonPropertyName("Materials"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Dictionary<MaterialType, int>? OldMaterials { get; set; }
    [JsonPropertyName("Depot"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Dictionary<MaterialType, int>? OldDepot { get; set; }
    /// <summary>Only in hangars saved before <see cref="AmmoPlacesVersion"/>: all the pilot's ammunition.</summary>
    [JsonPropertyName("Ammo"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Dictionary<AmmoType, int>? OldAmmo { get; set; }
    [JsonPropertyName("PetModules"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Dictionary<PetModule, int>? OldPetModules { get; set; }
    /// <summary>Only in hangars saved before <see cref="IndustryPlacesVersion"/>: all the pilot's parts.</summary>
    [JsonPropertyName("Parts"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Dictionary<PartType, int>? OldParts { get; set; }
    /// <summary>Blueprints: originals bought, copies made or found; and the jobs running with them now, each at its base.</summary>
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
    /// <summary>Only in hangars saved when a pilot had one pet: <see cref="Normalize"/> moves it to <see cref="Pets"/>.</summary>
    [JsonPropertyName("Pet"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public OwnedPet? OnlyPet { get; set; }
    /// <summary>The last ships lost with all that was on them, newest last (at most <see cref="MaxLosses"/>), to buy again.</summary>
    public List<ShipLoss> Losses { get; set; } = [];
    public const int MaxLosses = 3;
    /// <summary>How the drones fly around the ship.</summary>
    public FormationType ActiveFormation { get; set; } = FormationType.Default;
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
            Station = DefaultHome,
        };
        state.GiveStarterShip().Ship.Hold.Add(AmmoType.Standard, StarterAmmo);
        return state;
    }

    /// <summary>
    /// Makes sure the pilot can fly and fight where it is (<see cref="Station"/>): a starter ship if none is here, and when nothing is
    /// fitted to it, lasers kept here in its slots, as strong as leave power and CPU for the others
    /// (<see cref="Fitting.PickFor"/>), or free LZ-1 (<see cref="OwnedItem.Free"/>) up to <see cref="StarterLasers"/>. Returns the ship and
    /// whether it is a new one.
    /// </summary>
    internal (OwnedShip Ship, bool New) GiveStarterShip()
    {
        var starters = Ships.Where(owned => owned.Type == ShipType.Starter && ShipHere(owned.Id)).ToList();
        if (starters.Find(owned => ItemsOn(owned.Id).Any()) is { } armed) return (armed, false);
        var parked = starters.FirstOrDefault();
        var ship = parked ?? AddShip(ShipType.Starter);
        var own = StarterPicks(Items.Where(item => item.IsStored && IsHere(item.At)));
        foreach (var item in own) Fit(item, ship.Id);
        for (var i = own.Count; i < StarterLasers; i++)
        {
            var given = AddItem(ItemType.Laser1);
            given.Free = true;
            Fit(given, ship.Id);
        }
        return (ship, parked is null);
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
        item.FitTo(ship, drone, pet, order);
    }

    /// <summary>Takes an item off what it is fitted to; it is kept where the ship is (<see cref="StorageFor"/>).</summary>
    internal void TakeOff(OwnedItem item)
    {
        if (item.Fit is { } fit) item.KeepAt(StorageFor(fit.Ship));
    }

    // ---- Places ----

    /// <summary>Whether the pilot is at a station with a hangar (a base, not the outpost).</summary>
    [JsonIgnore]
    public bool AtBase => IsBase(Station);

    private static bool IsStation(int map) => MapCatalog.Find(map) is { HasStation: true };
    private static bool IsBase(int map) => MapCatalog.Find(map) is { HasStation: true, Outpost: false };

    /// <summary>Whether the pilot can reach a ship now: the one flown, or one parked at this station.</summary>
    public bool ShipHere(ShipId ship) => ship == ActiveShip || (Station != 0 && FindShip(ship)?.Station == Station);

    /// <summary>Whether the pilot can reach a place now: this station's inventory, the hold of a ship here, or of a pet here.</summary>
    public bool IsHere(Place place) => place.Kind switch
    {
        PlaceKind.Station => Station != 0 && place.Id == Station,
        PlaceKind.Ship => Owns(new ShipId(place.Id)) && ShipHere(new ShipId(place.Id)),
        PlaceKind.Pet => FindPet(place.Id) is { } pet && IsHere(pet),
        _ => false,
    };

    public bool IsHere(OwnedItem item) => item.Fit is { } fit ? ShipHere(fit.Ship) : IsHere(item.At);
    public bool IsHere(OwnedDrone drone) => ShipWith(drone) is { } ship ? ShipHere(ship.Id) : IsHere(drone.At);
    public bool IsHere(OwnedPet pet) => ShipWith(pet) is { } ship ? ShipHere(ship.Id) : pet.At.Kind != PlaceKind.Pet && IsHere(pet.At);

    /// <summary>The ship a drone or a pet is put with (null: none).</summary>
    public OwnedShip? ShipWith(OwnedDrone drone) => Ships.Find(ship => ship.Drones.Contains(drone.Id));
    public OwnedShip? ShipWith(OwnedPet pet) => Ships.Find(ship => ship.Pet == pet.Id);

    /// <summary>Where what comes off a ship goes: the station it is at, or in space its own hold.</summary>
    public Place StorageFor(ShipId ship) => ship != ActiveShip && FindShip(ship) is { Station: > 0 } parked ? Place.AtStation(parked.Station)
        : Station != 0 ? Place.AtStation(Station) : Place.InShip(ship);

    /// <summary>Where new things go: this station's inventory, or in space the hold of the ship flown.</summary>
    [JsonIgnore]
    public Place Storage => StorageFor(ActiveShip);

    /// <summary>The goods kept at a station (an empty store the first time) or in a ship's hold; null for a place that has none.</summary>
    public Store? StoreAt(Place place)
    {
        if (place.Kind == PlaceKind.Ship) return FindShip(new ShipId(place.Id))?.Hold;
        if (place.Kind != PlaceKind.Station || !IsStation(place.Id)) return null;
        if (!Stations.TryGetValue(place.Id, out var store)) Stations[place.Id] = store = new Store();
        return store;
    }

    /// <summary>The raw materials in a place; null for one that has none.</summary>
    public Dictionary<MaterialType, int>? MaterialsAt(Place place) =>
        place.Kind == PlaceKind.Pet ? FindPet(place.Id)?.Materials : StoreAt(place)?.Materials;

    /// <summary>Every store of goods the pilot can reach: this station's first, then the hold of the ship flown and of those parked here.</summary>
    public IEnumerable<Store> StoresHere() =>
        new[] { Place.AtStation(Station) }.Concat(Ships.Where(ship => ShipHere(ship.Id)).OrderBy(ship => ship.Station).Select(ship => Place.InShip(ship.Id)))
            .Select(StoreAt).OfType<Store>();

    /// <summary>Pet modules of a kind in no pet, within reach.</summary>
    public int SpareModules(PetModule module) => StoresHere().Sum(store => store.Count(module));

    /// <summary>The units a place takes (<see cref="long.MaxValue"/>: no limit) and those in it.</summary>
    public long CapacityOf(Place place) => place.Kind switch
    {
        PlaceKind.Station => long.MaxValue,
        PlaceKind.Ship when FindShip(new ShipId(place.Id)) is { } ship => ShipCatalog.Get(ship.Type).Cargo,
        PlaceKind.Pet when FindPet(place.Id) is not null => PetCatalog.Cargo(PetLevel),
        _ => 0,
    };

    public long UsedAt(Place place)
    {
        if (place.Kind == PlaceKind.Pet) return MaterialsAt(place)?.Values.Sum() ?? 0;
        return (StoreAt(place)?.Volume ?? 0)
               + Items.Where(item => item.IsStored && item.At == place).Sum(item => (long)ItemCatalog.Get(item.Type).Volume)
               + Drones.Where(drone => drone.At == place).Sum(drone => (long)DroneCatalog.Get(drone.Type).Volume)
               + Pets.Where(pet => pet.At == place).Sum(VolumeOf)
               + Blueprints.Count(blueprint => blueprint.At == place) * (long)OwnedBlueprint.Volume;
    }

    /// <summary>What a pet takes in a hold, with what it carries itself.</summary>
    public static long VolumeOf(OwnedPet pet) => PetCatalog.Volume + pet.Materials.Values.Sum();

    /// <summary>Units of room left in a place (none when it holds more than it takes).</summary>
    public long RoomAt(Place place) => place.Kind == PlaceKind.Station ? long.MaxValue : Math.Max(0, CapacityOf(place) - UsedAt(place));

    /// <summary>The hold of the ship flown.</summary>
    [JsonIgnore]
    public Store Hold => FindShip(ActiveShip)?.Hold ?? _noHold;
    private readonly Store _noHold = new();

    /// <summary>Raw materials in the hold of the ship flown.</summary>
    [JsonIgnore]
    public Dictionary<MaterialType, int> Materials => Hold.Materials;

    /// <summary>Laser ammunition and rockets in the hold of the ship flown: what it fires.</summary>
    [JsonIgnore]
    public Dictionary<AmmoType, int> Ammo => Hold.Ammo;

    /// <summary>
    /// A new ship at this station, without drones or the pet. It gets its model's number if no ship has it (one to be bought again counts
    /// too, <see cref="Losses"/>), else the next one.
    /// </summary>
    internal OwnedShip AddShip(ShipType type)
    {
        ShipId id = type;
        if (Owns(id) || Losses.Exists(loss => loss.Ship == id)) id = new ShipId(NextShipId++);
        var ship = new OwnedShip { Id = id, Type = type, Station = Station };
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

    /// <summary>Items on drone <paramref name="droneId"/> of <paramref name="ship"/>.</summary>
    public IEnumerable<OwnedItem> ItemsOnDrone(int droneId, ShipId ship) => Items.Where(item => item.IsOnDrone(droneId, ship));

    /// <summary>Items on the pet of <paramref name="ship"/>.</summary>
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

    /// <summary>Units of a material in this station's inventory.</summary>
    public int DepotCount(MaterialType type) => Depot.GetValueOrDefault(type);
    /// <summary>The raw materials in this station's inventory, which the refinery works with (none out in space).</summary>
    [JsonIgnore]
    public IReadOnlyDictionary<MaterialType, int> Depot => StoreAt(Place.AtStation(Station))?.Materials ?? [];
    /// <summary>The parts in this station's inventory, which jobs started here take (none out in space).</summary>
    [JsonIgnore]
    public IReadOnlyDictionary<PartType, int> Parts => StoreAt(Place.AtStation(Station))?.Parts ?? [];
    public int PartCount(PartType type) => Parts.GetValueOrDefault(type);

    public OwnedBlueprint? FindBlueprint(int id) => Blueprints.Find(blueprint => blueprint.Id == id);

    /// <summary>The original blueprint of a product within reach (null: none here).</summary>
    public OwnedBlueprint? BlueprintFor(Product product) => Blueprints.Find(owned => owned.Product == product && !owned.IsCopy && IsHere(owned.At));

    /// <summary>Whether a job runs with a blueprint (a finished one too, until it is collected).</summary>
    public bool IsInUse(OwnedBlueprint blueprint) => Jobs.Exists(job => job.Blueprint == blueprint.Id);

    /// <summary>Units in the hold of the ship flown: goods, items, drones and pets.</summary>
    [JsonIgnore]
    public int CargoUsed => (int)UsedAt(Place.InShip(ActiveShip));

    /// <summary>How many units the active ship's hold takes.</summary>
    [JsonIgnore]
    public int CargoCapacity => ShipCatalog.IsPlayerShip(ActiveType) ? ShipCatalog.Get(ActiveType).Cargo : 0;

    /// <summary>Units of room left in the hold (none when it holds more than it takes).</summary>
    [JsonIgnore]
    public int CargoRoom => Math.Max(0, CargoCapacity - CargoUsed);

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

    /// <summary>Rounds left in the hold of the ship flown.</summary>
    public int AmmoCount(AmmoType type) => Ammo.GetValueOrDefault(type);

    /// <summary>The station of a hangar whose pilot is not known: Helion's first base.</summary>
    public const int DefaultHome = 101; // MapCatalog.IdOf(1, 1)

    /// <summary>
    /// Drops what does not fit the catalogs (any more) and fills in what is missing after loading. What has no place (all but what is
    /// on the ship flown, in hangars saved before <see cref="PlacesVersion"/>) goes to the station of map <paramref name="home"/>.
    /// </summary>
    public void Normalize(int home = DefaultHome)
    {
        Items.RemoveAll(item => !ItemCatalog.IsKnown(item.Type)); // kinds the game no longer has
        if (!AmmoCatalog.IsRocket(SelectedRocket)) SelectedRocket = AmmoType.Rocket1;
        if (!AmmoCatalog.IsLaser(SelectedAmmo)) SelectedAmmo = AmmoType.Standard;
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
        NormalizePlaces(home);
        TrimPetModules();
        NormalizeOrder();
        foreach (var loss in Losses)
        {
            loss.Items.RemoveAll(item => !ItemCatalog.IsKnown(item.Type));
            loss.Drones.RemoveAll(drone => !DroneCatalog.IsKnown(drone.Type));
            foreach (var item in loss.Items.Where(item => item.Fits is not null))
            {
                item.Fit = item.Fits!.Find(fit => fit.Ship == loss.Ship);
                item.Fits = null;
            }
        }
        NormalizeAmmo(home);
        NormalizeIndustry(home);
        NormalizeFittings();
        PickRocketInStock();
        Quests ??= new QuestState();
        Quests.Normalize();
    }

    /// <summary>
    /// Brings the one pet of older hangars, and the pets among the losses, up to date: each has an id, and modules in no
    /// slot are the pilot's.
    /// </summary>
    private void NormalizePets()
    {
        Pets ??= [];
        foreach (var id in Pets.Select(pet => pet.Id).Concat(Losses.Select(loss => loss.Pet?.Id ?? 0))) NextItemId = Math.Max(NextItemId, id + 1);
        if (OnlyPet is { } only)
        {
            only.Id = NextItemId++;
            foreach (var module in only.Modules?.Distinct().Except(only.Fitted).Where(PetCatalog.IsKnown) ?? []) Store.Add(OldPetModules ??= new(), module, 1);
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
            Store.Clean(pet.Materials, MaterialCatalog.IsKnown);
        }
    }

    /// <summary>Puts pet modules there is no slot for (any more) back with those in no pet, where the pet is.</summary>
    internal void TrimPetModules()
    {
        foreach (var pet in Pets)
        {
            var kept = pet.Fitted.Where(PetCatalog.IsKnown).Distinct().Take(PetCatalog.ModuleSlots(PetLevel)).ToList();
            foreach (var kind in pet.Fitted.Where(PetCatalog.IsKnown).GroupBy(module => module))
                if (kind.Count() - (kept.Contains(kind.Key) ? 1 : 0) is > 0 and var over) StoreFor(pet).Add(kind.Key, over);
            pet.Fitted = kept;
            if (pet.ActiveModule != PetModule.None && !kept.Contains(pet.ActiveModule)) pet.ActiveModule = PetModule.None;
        }
    }

    /// <summary>The goods kept where a pet is.</summary>
    internal Store StoreFor(OwnedPet pet) =>
        StoreAt(ShipWith(pet) is { } ship ? StorageFor(ship.Id) : pet.At) ?? Hold;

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
        if (Ships.Count == 0) AddShip(ShipType.Starter);
        if (!Owns(ActiveShip)) ActiveShip = Ships[0].Id;
        foreach (var id in Ships.Select(ship => ship.Id).Concat(Losses.Select(loss => loss.Ship)))
            NextShipId = Math.Max(NextShipId, id.Value + 1);
        NextShipId = Math.Max(NextShipId, FirstShipId);
    }

    /// <summary>
    /// Gives everything its one place. What several ships shared (hangars saved before <see cref="PlacesVersion"/>) stays on the ship flown,
    /// else on the most expensive of them; what is in no known place goes to the station of map <paramref name="home"/>. Nothing is lost,
    /// only slots end up empty, which the <see cref="Notice"/> tells the pilot.
    /// </summary>
    private void NormalizePlaces(int home)
    {
        if (!IsBase(home)) home = DefaultHome;
        foreach (var ship in Ships)
        {
            ship.Station = ship.Id == ActiveShip ? 0 : IsBase(ship.Station) ? ship.Station : home;
            ship.Hold.Normalize();
        }
        foreach (var map in Stations.Keys.Where(map => !IsStation(map)).ToList()) // no station there (any more)
            if (Stations.Remove(map, out var goods)) StoreAt(Place.AtStation(home))!.AddAll(goods);
        foreach (var store in Stations.Values) store.Normalize();
        foreach (var (type, units) in OldMaterials ?? []) Hold.Add(type, units);
        foreach (var (type, units) in OldDepot ?? []) StoreAt(Place.AtStation(home))!.Add(type, units);
        foreach (var (module, count) in OldPetModules ?? []) StoreAt(Place.AtStation(home))!.Add(module, count);
        (OldMaterials, OldDepot, OldPetModules) = (null, null, null);
        Hold.Normalize();
        if (Stations.TryGetValue(home, out var atHome)) atHome.Normalize();

        var emptied = new Dictionary<ShipId, int>();
        void Lost(ShipId ship, int things) => emptied[ship] = emptied.GetValueOrDefault(ship) + things;
        var first = Ships.OrderBy(ship => ship.Id != ActiveShip).ThenByDescending(ship => ShipCatalog.Get(ship.Type).Price).ToList();
        var (drones, pets) = (new HashSet<int>(), new HashSet<int>());
        foreach (var ship in first)
        {
            if (ship.Drones.RemoveAll(id => !drones.Add(id)) is > 0 and var gone) Lost(ship.Id, gone);
            if (ship.Pet == 0 || pets.Add(ship.Pet)) continue;
            ship.Pet = 0;
            Lost(ship.Id, 1);
        }

        bool Holds(ItemFit fit) => FindShip(fit.Ship) is { } ship && (fit.OnShip || (fit.Pet ? ship.Pet != 0 : ship.Drones.Contains(fit.Drone)));
        foreach (var item in Items)
        {
            if (item.Fits is { } fits)
            {
                item.Fit = first.Select(ship => fits.Find(fit => fit.Ship == ship.Id && Holds(fit))).FirstOrDefault(fit => fit is not null);
                foreach (var fit in fits.Where(fit => fit.Ship != item.Fit?.Ship && Owns(fit.Ship))) Lost(fit.Ship, 1);
                item.Fits = null;
            }
            else if (item.Fit is { } fit && !Holds(fit)) item.KeepAt(Owns(fit.Ship) ? StorageFor(fit.Ship) : default);
            if (item.Fit is not null) item.At = default;
            else if (!Keeps(item.At)) item.At = Place.AtStation(home);
        }
        foreach (var drone in Drones) drone.At = drones.Contains(drone.Id) ? default : Keeps(drone.At) ? drone.At : Place.AtStation(home);
        foreach (var pet in Pets) pet.At = pets.Contains(pet.Id) ? default : Keeps(pet.At) ? pet.At : Place.AtStation(home);
        if (SchemaVersion is > 0 and < PlacesVersion)
            Notice = new MoveNotice { Station = home, Ships = first.Where(ship => emptied.ContainsKey(ship.Id)).Select(ship => new EmptiedShip(ship.Id, emptied[ship.Id])).ToList() };
    }

    /// <summary>Whether something can be kept in a place: a station there is, or the hold of a ship the pilot has.</summary>
    private bool Keeps(Place place) => place.Kind switch
    {
        PlaceKind.Station => IsStation(place.Id),
        PlaceKind.Ship => Owns(new ShipId(place.Id)),
        _ => false,
    };

    /// <summary>
    /// Parts, blueprints and jobs of hangars saved when they were in no place go to the base of map <paramref name="home"/>; a blueprint a job
    /// runs with is where the job is.
    /// </summary>
    private void NormalizeIndustry(int home)
    {
        if (!IsBase(home)) home = DefaultHome;
        Store.Clean(OldParts ??= new(), RefineCatalog.IsKnown);
        if (SchemaVersion is >= PlacesVersion and < IndustryPlacesVersion && (OldParts.Count > 0 || Blueprints.Count > 0 || Jobs.Count > 0))
            Notice ??= new MoveNotice { Station = home, OnlyIndustry = true };
        foreach (var (type, count) in OldParts) StoreAt(Place.AtStation(home))!.Add(type, count);
        OldParts = null;
        foreach (var job in Jobs.Where(job => !IsBase(job.Station))) job.Station = home;
        foreach (var blueprint in Blueprints)
            if (Jobs.Find(job => job.Blueprint == blueprint.Id) is { } job) blueprint.At = Place.AtStation(job.Station);
            else if (!Keeps(blueprint.At)) blueprint.At = Place.AtStation(home);
    }

    /// <summary>
    /// The layout saved for all ships at once, of older hangars, becomes a named fitting for each ship it had something on; fittings lose what
    /// the game no longer has.
    /// </summary>
    private void NormalizeFittings()
    {
        Fittings ??= [];
        foreach (var fitting in Fittings) NextItemId = Math.Max(NextItemId, fitting.Id + 1);
        Fittings.RemoveAll(fitting => !SavedFittingRules.Trim(fitting));
        if (OldLayout is not { } layout) return;
        OldLayout = null;
        foreach (var ship in Ships)
            if (SavedFittingRules.FromLayout(this, ship, layout) is { } fitting && Fittings.Count < SavedFittingRules.MaxFittings) Fittings.Add(fitting);
    }

    /// <summary>
    /// Ammunition of hangars saved when it was in no place: the ship flown takes what it would be filled up with at a station
    /// (<see cref="AmmoRules.TargetsOf"/>, however full its hold is, so that nobody is left without in space), the rest goes to the station of
    /// map <paramref name="home"/>.
    /// </summary>
    private void NormalizeAmmo(int home)
    {
        foreach (var ship in Ships)
            foreach (var type in ship.Refill?.Keys.Where(type => !AmmoCatalog.IsKnown(type)).ToList() ?? []) ship.Refill!.Remove(type);
        if (OldAmmo is not { } old) return;
        OldAmmo = null;
        Store.Clean(old, AmmoCatalog.IsKnown);
        var flown = FindShip(ActiveShip)!;
        foreach (var (type, rounds) in AmmoRules.TargetsOf(this, flown)) flown.Hold.Add(type, Store.Take(old, type, rounds));
        if (!AmmoCatalog.Lasers.Any(type => flown.Hold.Count(type) > 0 && CanUse(type)))
            foreach (var type in AmmoCatalog.Lasers.Where(type => old.ContainsKey(type) && CanUse(type)).Take(1).ToList())
                flown.Hold.Add(type, Store.Take(old, type, AmmoRules.DefaultRounds));
        foreach (var (type, rounds) in old) StoreAt(Place.AtStation(IsBase(home) ? home : DefaultHome))!.Add(type, rounds);
    }

    /// <summary>Items on a drone or a pet that is not with that ship (any more) come off it.</summary>
    internal void TakeOffWhatIsGone()
    {
        foreach (var ship in Ships)
            foreach (var item in Items.Where(item => item.FitOn(ship.Id) is { } fit
                         && ((fit.Drone > 0 && !ship.Drones.Contains(fit.Drone)) || (fit.Pet && ship.Pet == 0))))
                TakeOff(item);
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

    internal OwnedItem AddItem(ItemType type, Place? at = null)
    {
        var item = new OwnedItem { Id = NextItemId++, Type = type, At = at ?? Storage };
        Items.Add(item);
        return item;
    }

    internal OwnedDrone AddDrone(DroneType type, Place? at = null)
    {
        var drone = new OwnedDrone { Id = NextItemId++, Type = type, At = at ?? Storage };
        Drones.Add(drone);
        return drone;
    }

    internal OwnedPet AddPet(Place? at = null)
    {
        var pet = new OwnedPet { Id = NextItemId++, At = at ?? Storage };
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
            writer.Put(ship.Station);
            ship.Hold.Serialize(writer);
            writer.Put(ship.Refill is not null);
            if (ship.Refill is not { } refill) continue;
            writer.Put((byte)refill.Count);
            foreach (var (type, rounds) in refill)
            {
                writer.Put((byte)type);
                writer.Put(rounds);
            }
        }
        PutDrones(writer, Drones);
        writer.Put(Items.Count);
        foreach (var item in Items) PutItem(writer, item);
        writer.Put((byte)Formations.Count);
        foreach (var formation in Formations) writer.Put((byte)formation);
        writer.Put((byte)ActiveFormation);
        writer.Put((ushort)Pets.Count);
        foreach (var pet in Pets) PutPet(writer, pet);
        writer.Put((byte)Losses.Count);
        foreach (var loss in Losses) loss.Serialize(writer);
        SerializeMaterials(writer);
        writer.Put((byte)Stations.Count);
        foreach (var (map, store) in Stations)
        {
            writer.Put(map);
            store.Serialize(writer);
        }
        writer.Put(Notice is not null);
        Notice?.Serialize(writer);
        writer.Put(JobSpeed);
        writer.Put((ushort)Blueprints.Count);
        foreach (var blueprint in Blueprints)
        {
            writer.Put(blueprint.Id);
            writer.Put(blueprint.Product.ToId());
            writer.Put(blueprint.RunsLeft ?? -1);
            writer.Put((byte)blueprint.MaterialLevel);
            writer.Put((byte)blueprint.TimeLevel);
            blueprint.At.Serialize(writer);
        }
        writer.Put((byte)Jobs.Count);
        foreach (var job in Jobs) job.Serialize(writer);
        Skills.Serialize(writer);
        Quests.Serialize(writer);
        writer.Put((byte)Fittings.Count);
        foreach (var fitting in Fittings) fitting.Serialize(writer);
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
            ship.Station = reader.GetInt();
            ship.Hold = Store.Read(reader);
            if (reader.GetBool())
            {
                ship.Refill = new();
                int kinds = reader.GetByte();
                for (var n = 0; n < kinds; n++) ship.Refill[(AmmoType)reader.GetByte()] = reader.GetInt();
            }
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
        int formations = reader.GetByte();
        for (var i = 0; i < formations; i++) state.Formations.Add((FormationType)reader.GetByte());
        state.ActiveFormation = (FormationType)reader.GetByte();
        int pets = reader.GetUShort();
        for (var i = 0; i < pets; i++) state.Pets.Add(GetPet(reader));
        foreach (var pet in state.Pets) state.NextItemId = Math.Max(state.NextItemId, pet.Id + 1);
        int losses = reader.GetByte();
        for (var i = 0; i < losses; i++) state.Losses.Add(ShipLoss.Read(reader));
        state.ReadMaterials(reader);
        int stations = reader.GetByte();
        for (var i = 0; i < stations; i++) state.Stations[reader.GetInt()] = Store.Read(reader);
        if (reader.GetBool()) state.Notice = MoveNotice.Read(reader);
        state.JobSpeed = reader.GetDouble();
        int blueprints = reader.GetUShort();
        for (var i = 0; i < blueprints; i++)
            state.Blueprints.Add(new OwnedBlueprint
            {
                Id = reader.GetInt(), Product = Product.FromId(reader.GetInt()),
                RunsLeft = reader.GetInt() is >= 0 and var runs ? runs : null,
                MaterialLevel = reader.GetByte(), TimeLevel = reader.GetByte(), At = Place.Read(reader),
            });
        int jobs = reader.GetByte();
        for (var i = 0; i < jobs; i++) state.Jobs.Add(IndustryJob.Read(reader));
        state.Skills = SkillState.Read(reader);
        state.Quests = QuestState.Read(reader);
        int fittings = reader.GetByte();
        for (var i = 0; i < fittings; i++) state.Fittings.Add(SavedFitting.Read(reader));
        foreach (var fitting in state.Fittings) state.NextItemId = Math.Max(state.NextItemId, fitting.Id + 1);
        return state;
    }

    internal static void PutDrones(NetDataWriter writer, List<OwnedDrone> drones)
    {
        writer.Put((ushort)drones.Count);
        foreach (var drone in drones)
        {
            writer.Put(drone.Id);
            writer.Put((byte)drone.Type);
            drone.At.Serialize(writer);
        }
    }

    internal static List<OwnedDrone> GetDrones(NetDataReader reader)
    {
        int count = reader.GetUShort();
        var drones = new List<OwnedDrone>(count);
        for (var i = 0; i < count; i++) drones.Add(new OwnedDrone { Id = reader.GetInt(), Type = (DroneType)reader.GetByte(), At = Place.Read(reader) });
        return drones;
    }

    internal static void PutItem(NetDataWriter writer, OwnedItem item)
    {
        writer.Put(item.Id);
        writer.Put((byte)item.Type);
        writer.Put(item.Free);
        writer.Put(item.Fit is not null);
        if (item.Fit is { } fit) PutFit(writer, fit);
        else item.At.Serialize(writer);
    }

    internal static OwnedItem GetItem(NetDataReader reader)
    {
        var item = new OwnedItem { Id = reader.GetInt(), Type = (ItemType)reader.GetByte(), Free = reader.GetBool() };
        if (reader.GetBool()) item.Fit = GetFit(reader);
        else item.At = Place.Read(reader);
        return item;
    }

    internal static void PutPet(NetDataWriter writer, OwnedPet pet)
    {
        writer.Put(pet.Id);
        pet.At.Serialize(writer);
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
            At = Place.Read(reader),
            ActiveModule = (PetModule)reader.GetByte(),
            CollectGroups = (PetCollectGroup)reader.GetByte(),
            Out = reader.GetBool(),
        };
        int fitted = reader.GetByte();
        for (var i = 0; i < fitted; i++) pet.Fitted.Add((PetModule)reader.GetByte());
        GetMaterials(reader, pet.Materials);
        return pet;
    }

    private static void PutFit(NetDataWriter writer, ItemFit fit)
    {
        writer.Put(fit.Ship.Value);
        writer.Put(fit.Drone);
        writer.Put(fit.Pet);
        writer.Put(fit.Order);
    }

    private static ItemFit GetFit(NetDataReader reader) =>
        new() { Ship = new ShipId(reader.GetInt()), Drone = reader.GetInt(), Pet = reader.GetBool(), Order = reader.GetInt() };
}
