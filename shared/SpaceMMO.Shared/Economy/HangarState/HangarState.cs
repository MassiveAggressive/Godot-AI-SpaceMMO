using System.Text.Json.Serialization;
using LiteNetLib.Utils;
using SpaceMMO.Shared.Gameplay;
using SpaceMMO.Shared.Progression;

namespace SpaceMMO.Shared.Economy;

/// <summary>
/// What a pilot owns: credits, Eter, energy, ships (one of them active), drones, items, ammunition and raw materials.
/// Every ship has one layout of fitted items, on itself, its drones and its pet (see <see cref="OwnedItem"/>: items are
/// a shared pool, one item can be fitted to several ships). Drones and the pet follow the active ship. Changed only through <see cref="HangarRules"/>, on the server; the client gets a copy in every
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
    public const int CurrentSchemaVersion = 10;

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
    public ShipType ActiveShip { get; set; } = ShipType.Starter;
    public List<ShipType> Ships { get; set; } = [];
    public List<OwnedItem> Items { get; set; } = [];
    public List<OwnedDrone> Drones { get; set; } = [];
    /// <summary>Rounds of each ammunition type and rockets (none is unlimited).</summary>
    public Dictionary<AmmoType, int> Ammo { get; set; } = new();
    public AmmoType SelectedAmmo { get; set; } = AmmoType.Standard;
    /// <summary>The rockets the launchers fire.</summary>
    public AmmoType SelectedRocket { get; set; } = AmmoType.Rocket1;
    /// <summary>The next id for an item or a drone.</summary>
    public int NextItemId { get; set; } = 1;
    /// <summary>Where every item was fitted when the pilot last saved the layout (null: never saved).</summary>
    public List<ItemPlacement>? SavedLayout { get; set; }
    /// <summary>Raw materials in the ship's hold (at most <see cref="CargoCapacity"/> units in all).</summary>
    public Dictionary<MaterialType, int> Materials { get; set; } = new();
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
    /// <summary>The pet, once bought (null before).</summary>
    public OwnedPet? Pet { get; set; }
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
    /// lasers from the inventory in its slots, or new LZ-1 up to <see cref="StarterLasers"/>. Returns how many LZ-1 were given.
    /// </summary>
    internal int GiveStarterShip()
    {
        if (!Owns(ShipType.Starter)) Ships.Add(ShipType.Starter);
        if (ItemsOn(ShipType.Starter).Any()) return 0;
        var fitted = 0;
        foreach (var item in Items.Where(item => ItemCatalog.Get(item.Type).IsLaser && CanUse(item.Type) && !item.IsTakenIn(ShipType.Starter))
                     .OrderByDescending(item => ItemCatalog.Get(item.Type).DamageMax).Take(StarterLasers).ToList())
        {
            item.Place(ShipType.Starter);
            fitted++;
        }
        for (var i = fitted; i < StarterLasers; i++) AddItem(ItemType.Laser1).Place(ShipType.Starter);
        return StarterLasers - fitted;
    }

    public bool Owns(ShipType ship) => Ships.Contains(ship);

    public OwnedItem? FindItem(int id) => Items.Find(item => item.Id == id);

    public OwnedDrone? FindDrone(int id) => Drones.Find(drone => drone.Id == id);

    /// <summary>Items fitted to <paramref name="ship"/> itself.</summary>
    public IEnumerable<OwnedItem> ItemsOn(ShipType ship) => Items.Where(item => item.IsIn(ship));

    /// <summary>Items on drone <paramref name="droneId"/> while <paramref name="ship"/> flies.</summary>
    public IEnumerable<OwnedItem> ItemsOnDrone(int droneId, ShipType ship) => Items.Where(item => item.IsOnDrone(droneId, ship));

    /// <summary>Items on the pet while <paramref name="ship"/> flies.</summary>
    public IEnumerable<OwnedItem> ItemsOnPet(ShipType ship) => Items.Where(item => item.IsOnPet(ship));

    /// <summary>
    /// The items that work while <paramref name="ship"/> flies: on it and on the drones that fly
    /// (<see cref="FlyingDrones"/>), as far as the pilot's skills allow them; the others do nothing.
    /// </summary>
    public IEnumerable<OwnedItem> WorkingItems(ShipType ship)
    {
        var flying = FlyingDrones.Select(drone => drone.Id).ToHashSet();
        return Items.Where(item => (item.IsIn(ship) || (item.DroneIn(ship) is { } drone && flying.Contains(drone)))
                                   && CanUse(item.Type));
    }

    /// <summary>The items in use: those that work on the active ship and its drones.</summary>
    [JsonIgnore]
    public IEnumerable<OwnedItem> ActiveItems => WorkingItems(ActiveShip);

    /// <summary>
    /// The drones that fly: as many as drone control allows (<see cref="Requirements.DroneLimit"/>), those with the most
    /// slots first.
    /// </summary>
    [JsonIgnore]
    public IEnumerable<OwnedDrone> FlyingDrones =>
        Drones.Where(drone => Requirements.Meets(Skills, Requirements.For(drone.Type)))
            .OrderByDescending(drone => DroneCatalog.Get(drone.Type).Slots)
            .Take(Requirements.DroneLimit(Skills));

    /// <summary>Whether the pilot's skills allow an item, or a kind of ammunition.</summary>
    public bool CanUse(ItemType type) => Requirements.Meets(Skills, Requirements.For(type));
    public bool CanUse(AmmoType type) => Requirements.Meets(Skills, Requirements.For(type));

    /// <summary>Whether the pilot has a pet and may use it.</summary>
    [JsonIgnore]
    public bool CanUsePet => Pet is not null && Requirements.Meets(Skills, Requirements.Pet);

    /// <summary>The pet's level: it follows from pet control (<see cref="PetCatalog.LevelOf"/>).</summary>
    [JsonIgnore]
    public int PetLevel => PetCatalog.LevelOf(Skills);

    /// <summary>Whether the pilot can fly <paramref name="type"/> (the default always).</summary>
    public bool OwnsFormation(FormationType type) => type == FormationType.Default || Formations.Contains(type);

    public int MaterialCount(MaterialType type) => Materials.GetValueOrDefault(type);

    /// <summary>Units of raw materials in the hold.</summary>
    [JsonIgnore]
    public int MaterialsHeld => Materials.Values.Sum();

    /// <summary>How many units the active ship's hold takes.</summary>
    [JsonIgnore]
    public int CargoCapacity => ShipCatalog.IsPlayerShip(ActiveShip) ? ShipCatalog.Get(ActiveShip).Cargo : 0;

    /// <summary>Units of room left in the hold (none when a smaller ship holds more than it takes).</summary>
    [JsonIgnore]
    public int CargoRoom => Math.Max(0, CargoCapacity - MaterialsHeld);

    /// <summary>The pet's hold: its size, what is in it and the room left (0 without a pet).</summary>
    public int PetCargoCapacity => Pet is null ? 0 : PetCatalog.Cargo(PetLevel);
    public int PetMaterialsHeld => Pet?.Materials.Values.Sum() ?? 0;
    public int PetCargoRoom => Math.Max(0, PetCargoCapacity - PetMaterialsHeld);
    public int PetMaterialCount(MaterialType type) => Pet?.Materials.GetValueOrDefault(type) ?? 0;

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
        if (Pet is { } petHold)
            foreach (var type in petHold.Materials.Keys.Where(type => !MaterialCatalog.IsKnown(type) || petHold.Materials[type] <= 0).ToList())
                petHold.Materials.Remove(type);
        foreach (var type in BoostEndsMs.Keys.Where(type => !MaterialCatalog.IsKnown(type) || !MaterialCatalog.IsTimed(type)).ToList())
            BoostEndsMs.Remove(type);
        Formations = Formations.Where(type => type != FormationType.Default && FormationCatalog.IsKnown(type)).Distinct().ToList();
        if (!OwnsFormation(ActiveFormation)) ActiveFormation = FormationType.Default;
        Losses ??= [];
        Losses.RemoveAll(loss => !ShipCatalog.IsPlayerShip(loss.Ship));
        foreach (var loss in Losses)
        {
            loss.Items.RemoveAll(item => !ItemCatalog.IsKnown(item.Type));
            loss.Drones.RemoveAll(drone => !DroneCatalog.IsKnown(drone.Type));
            loss.Pet?.Modules.RemoveAll(module => !PetCatalog.IsKnown(module));
        }
        foreach (var drone in Drones) NextItemId = Math.Max(NextItemId, drone.Id + 1);
        foreach (var type in Ammo.Keys.Where(type => !AmmoCatalog.IsKnown(type) || Ammo[type] <= 0).ToList())
            Ammo.Remove(type);
        Skills ??= new SkillState();
        Skills.Normalize(); // the pet and the rockets need them
        if (Pet is { } pet)
        {
            pet.CollectGroups &= PetCollectGroup.All;
            pet.Modules = pet.Modules.Where(PetCatalog.IsKnown).Distinct().ToList();
            pet.TrimModules(PetLevel);
        }
        PickRocketInStock();
        Quests ??= new QuestState();
        Quests.Normalize();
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

    // ---- Protocol ----

    public void Serialize(NetDataWriter writer)
    {
        writer.Put(Credits);
        writer.Put(Eter);
        writer.Put(Energy);
        writer.Put((byte)ActiveShip);
        writer.Put((byte)SelectedAmmo);
        writer.Put((byte)SelectedRocket);
        writer.Put((byte)Ships.Count);
        foreach (var ship in Ships) writer.Put((byte)ship);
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
        PutPet(writer, Pet);
        writer.Put((byte)Losses.Count);
        foreach (var loss in Losses) loss.Serialize(writer);
        SerializeMaterials(writer);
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
        writer.Put((byte)Materials.Count);
        foreach (var (type, count) in Materials)
        {
            writer.Put((byte)type);
            writer.Put(count);
        }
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
        var pet = Pet?.Materials ?? [];
        writer.Put((byte)pet.Count);
        foreach (var (type, count) in pet)
        {
            writer.Put((byte)type);
            writer.Put(count);
        }
    }

    /// <summary>Replaces the materials part with what <see cref="SerializeMaterials"/> wrote.</summary>
    public void ReadMaterials(NetDataReader reader)
    {
        Materials.Clear();
        int count = reader.GetByte();
        for (var i = 0; i < count; i++) Materials[(MaterialType)reader.GetByte()] = reader.GetInt();
        BoostEndsMs.Clear();
        count = reader.GetByte();
        for (var i = 0; i < count; i++) BoostEndsMs[(MaterialType)reader.GetByte()] = UtcNowMs() + reader.GetInt();
        LaserBoostRounds = reader.GetInt();
        RocketBoostRounds = reader.GetInt();
        var pet = Pet?.Materials ?? new Dictionary<MaterialType, int>();
        pet.Clear();
        count = reader.GetByte();
        for (var i = 0; i < count; i++) pet[(MaterialType)reader.GetByte()] = reader.GetInt();
    }

    public static HangarState Read(NetDataReader reader)
    {
        var state = new HangarState
        {
            Credits = reader.GetLong(),
            Eter = reader.GetLong(),
            Energy = reader.GetLong(),
            ActiveShip = (ShipType)reader.GetByte(),
            SelectedAmmo = (AmmoType)reader.GetByte(),
            SelectedRocket = (AmmoType)reader.GetByte(),
        };
        int ships = reader.GetByte();
        for (var i = 0; i < ships; i++) state.Ships.Add((ShipType)reader.GetByte());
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
        state.Pet = GetPet(reader);
        int losses = reader.GetByte();
        for (var i = 0; i < losses; i++) state.Losses.Add(ShipLoss.Read(reader));
        state.ReadMaterials(reader);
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
        writer.Put((byte)drones.Count);
        foreach (var drone in drones)
        {
            writer.Put(drone.Id);
            writer.Put((byte)drone.Type);
        }
    }

    internal static List<OwnedDrone> GetDrones(NetDataReader reader)
    {
        int count = reader.GetByte();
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

    /// <summary>The pet without its hold (<see cref="SerializeMaterials"/>), or that there is none.</summary>
    internal static void PutPet(NetDataWriter writer, OwnedPet? owned)
    {
        writer.Put(owned is not null);
        if (owned is not { } pet) return;
        writer.Put((byte)pet.ActiveModule);
        writer.Put((byte)pet.CollectGroups);
        writer.Put(pet.Out);
        writer.Put((byte)pet.Modules.Count);
        foreach (var module in pet.Modules) writer.Put((byte)module);
        writer.Put((byte)pet.Fitted.Count);
        foreach (var module in pet.Fitted) writer.Put((byte)module);
    }

    internal static OwnedPet? GetPet(NetDataReader reader)
    {
        if (!reader.GetBool()) return null;
        var pet = new OwnedPet
        {
            ActiveModule = (PetModule)reader.GetByte(),
            CollectGroups = (PetCollectGroup)reader.GetByte(),
            Out = reader.GetBool(),
        };
        int modules = reader.GetByte();
        for (var i = 0; i < modules; i++) pet.Modules.Add((PetModule)reader.GetByte());
        int fitted = reader.GetByte();
        for (var i = 0; i < fitted; i++) pet.Fitted.Add((PetModule)reader.GetByte());
        return pet;
    }

    private static void PutFits(NetDataWriter writer, List<ItemFit> fits)
    {
        writer.Put((byte)fits.Count);
        foreach (var fit in fits)
        {
            writer.Put((byte)fit.Ship);
            writer.Put(fit.Drone);
            writer.Put(fit.Pet);
        }
    }

    private static List<ItemFit> GetFits(NetDataReader reader)
    {
        int count = reader.GetByte();
        var fits = new List<ItemFit>(count);
        for (var i = 0; i < count; i++)
            fits.Add(new ItemFit { Ship = (ShipType)reader.GetByte(), Drone = reader.GetInt(), Pet = reader.GetBool() });
        return fits;
    }
}
