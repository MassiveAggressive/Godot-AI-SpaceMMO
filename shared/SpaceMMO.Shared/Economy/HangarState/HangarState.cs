using System.Text.Json.Serialization;
using LiteNetLib.Utils;
using SpaceMMO.Shared.Gameplay;
using SpaceMMO.Shared.Progression;

namespace SpaceMMO.Shared.Economy;

/// <summary>
/// What a pilot owns: credits, Eter, energy, ships (one of them active), drones, items, ammunition and raw materials. There are
/// <see cref="ConfigCount"/> configurations, each its own layout of fitted items on the ships and drones (see
/// <see cref="OwnedItem"/>: items are a shared pool, one item can be fitted to several ships); <see cref="ActiveConfig"/> is the one in use, on whichever ship is active. Drones follow
/// the active ship. Changed only through <see cref="HangarRules"/>, on the server; the client gets a copy in every
/// <c>HangarPacket</c>.
/// <para>
/// Plain properties so the server can store it as JSON. <see cref="Credits"/> is stored in its own column and
/// set again after loading; <see cref="Normalize"/> brings older saved hangars up to date.
/// </para>
/// </summary>
public sealed class HangarState
{
    public const int ConfigCount = 2;

    /// <summary>
    /// The save format this code writes. Raise it whenever a saved hangar may hold something older code does not know
    /// (a new field, a new enum value or catalog entry that can be owned): a server meeting a hangar written by a newer
    /// version than its own refuses the pilot instead of loading it and saving it back with the unknown parts dropped.
    /// </summary>
    public const int CurrentSchemaVersion = 1;

    /// <summary>The save format the hangar was written in (0: before versions were written); stamped on every save.</summary>
    public int SchemaVersion { get; set; }

    public long Credits { get; set; }
    /// <summary>The second currency, from NPCs on maps of tier 5 and beyond; buys the special equipment.</summary>
    public long Eter { get; set; }
    /// <summary>The pirates' currency: paid at the outpost (5-2) for ore picked up on 5-3. Nothing costs it yet.</summary>
    public long Energy { get; set; }
    public ShipType ActiveShip { get; set; } = ShipType.Starter;
    public List<ShipType> Ships { get; set; } = [];
    public List<OwnedItem> Items { get; set; } = [];
    public List<OwnedDrone> Drones { get; set; } = [];
    /// <summary>Rounds of each ammunition type and rockets (none is unlimited).</summary>
    public Dictionary<AmmoType, int> Ammo { get; set; } = new();
    public AmmoType SelectedAmmo { get; set; } = AmmoType.Standard;
    /// <summary>The rockets the rocket launcher fires.</summary>
    public AmmoType SelectedRocket { get; set; } = AmmoType.Rocket1;
    /// <summary>The rockets the multi rocket launcher loads and fires.</summary>
    public AmmoType SelectedSalvo { get; set; } = AmmoType.Salvo1;
    /// <summary>The next id for an item or a drone.</summary>
    public int NextItemId { get; set; } = 1;
    /// <summary>The configuration in use, 1 or 2.</summary>
    public int ActiveConfig { get; set; } = 1;
    /// <summary>Where every item was fitted when the pilot last saved the layout (null: never saved).</summary>
    public List<ItemPlacement>? SavedLayout { get; set; }
    /// <summary>Raw materials in the ship's hold (at most <see cref="CargoCapacity"/> units in all).</summary>
    public Dictionary<MaterialType, int> Materials { get; set; } = new();
    /// <summary>
    /// When (real time, Unix ms UTC) each generator boost paid for with titanium or xenon runs out: it runs in real
    /// time, played or not.
    /// </summary>
    public Dictionary<MaterialType, long> BoostEndsMs { get; set; } = new();
    /// <summary>Older saves: play time left of each boost; <see cref="Normalize"/> turns it into <see cref="BoostEndsMs"/>.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Dictionary<MaterialType, int>? BoostLeftMs { get; set; }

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
    /// <summary>How the drones fly around the ship.</summary>
    public FormationType ActiveFormation { get; set; } = FormationType.Default;
    /// <summary>Whether the rocket launcher fires on its own while the ship attacks (otherwise only with Space).</summary>
    public bool AutoRockets { get; set; } = true;
    /// <summary>Whether the full multi rocket launcher fires on its own while the ship attacks.</summary>
    public bool AutoSalvo { get; set; } = true;
    /// <summary>
    /// Rockets loaded in the multi rocket launcher: kept with the hangar so that a map change (on another server
    /// too) does not empty it. Saved, but not sent to the client (the launcher state carries it).
    /// </summary>
    public int SalvoLoaded { get; set; }
    /// <summary>The kind of rockets <see cref="SalvoLoaded"/> are (null: not known yet); choosing others empties the launcher.</summary>
    public AmmoType? SalvoLoadedType { get; set; }
    /// <summary>
    /// Whether the pilot got its <see cref="StarterAmmo"/> rounds (standard ammunition was once free; older saves get
    /// them once, in <see cref="Normalize"/>).
    /// </summary>
    public bool StarterAmmoGiven { get; set; }
    /// <summary>Skill levels, points to spend and progress towards the next point (<see cref="SkillRules"/>).</summary>
    public SkillState Skills { get; set; } = new();
    /// <summary>Quests taken and finished (<see cref="QuestRules"/>).</summary>
    public QuestState Quests { get; set; } = new();
    /// <summary>Upgrade level of each ship owned (missing: 0; <see cref="HangarRules.UpgradeShip"/>).</summary>
    public Dictionary<ShipType, int> ShipLevels { get; set; } = new();

    public int ShipLevel(ShipType ship) => ShipLevels.GetValueOrDefault(ship);

    /// <summary>Standard rounds a new pilot starts with.</summary>
    public const int StarterAmmo = 10_000;

    /// <summary>
    /// A new pilot's hangar: the starter ship with two LZ-1 lasers and a KJ-1 shield generator (in configuration 1)
    /// and <see cref="StarterAmmo"/> standard rounds.
    /// </summary>
    public static HangarState CreateStarter(long credits = 0)
    {
        var state = new HangarState
        {
            Credits = credits,
            Ships = [ShipType.Starter],
            Ammo = { [AmmoType.Standard] = StarterAmmo },
            StarterAmmoGiven = true,
        };
        state.AddItem(ItemType.Laser1).Place(1, ShipType.Starter);
        state.AddItem(ItemType.Laser1).Place(1, ShipType.Starter);
        state.AddItem(ItemType.Shield1).Place(1, ShipType.Starter);
        return state;
    }

    public bool Owns(ShipType ship) => Ships.Contains(ship);

    public OwnedItem? FindItem(int id) => Items.Find(item => item.Id == id);

    public OwnedDrone? FindDrone(int id) => Drones.Find(drone => drone.Id == id);

    /// <summary>Items fitted to <paramref name="ship"/> in any configuration.</summary>
    public IEnumerable<OwnedItem> ItemsOn(ShipType ship) => Items.Where(item => item.IsIn(ship, 1) || item.IsIn(ship, 2));

    /// <summary>Items in configuration <paramref name="config"/> of <paramref name="ship"/>.</summary>
    public IEnumerable<OwnedItem> ItemsIn(ShipType ship, int config) => Items.Where(item => item.IsIn(ship, config));

    /// <summary>Items on drone <paramref name="droneId"/> while <paramref name="ship"/> flies in configuration <paramref name="config"/>.</summary>
    public IEnumerable<OwnedItem> ItemsOnDrone(int droneId, ShipType ship, int config) =>
        Items.Where(item => item.IsOnDrone(droneId, ship, config));

    /// <summary>Items on the pet while <paramref name="ship"/> flies in configuration <paramref name="config"/>.</summary>
    public IEnumerable<OwnedItem> ItemsOnPet(ShipType ship, int config) => Items.Where(item => item.IsOnPet(ship, config));

    /// <summary>Items in configuration <paramref name="config"/> of the active ship and of its drones.</summary>
    public IEnumerable<OwnedItem> ItemsInUse(int config) =>
        Items.Where(item => item.IsIn(ActiveShip, config)
                            || (item.DroneIn(ActiveShip, config) is { } drone && FindDrone(drone) is not null));

    /// <summary>The items in use: the active configuration of the active ship and its drones.</summary>
    [JsonIgnore]
    public IEnumerable<OwnedItem> ActiveItems => ItemsInUse(ActiveConfig);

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
    public int PetCargoCapacity => Pet is null ? 0 : PetCatalog.Cargo(Pet.Level);
    public int PetMaterialsHeld => Pet?.Materials.Values.Sum() ?? 0;
    public int PetCargoRoom => Math.Max(0, PetCargoCapacity - PetMaterialsHeld);
    public int PetMaterialCount(MaterialType type) => Pet?.Materials.GetValueOrDefault(type) ?? 0;

    /// <summary>Units of a material in the ship's and the pet's holds together (what can be sold).</summary>
    public int AllMaterialCount(MaterialType type) => MaterialCount(type) + PetMaterialCount(type);

    /// <summary>Real time (ms) left of a generator boost (0 when it is not running).</summary>
    public long BoostLeft(MaterialType type) => Math.Max(0, BoostEndsMs.GetValueOrDefault(type) - UtcNowMs());

    /// <summary>Whether what a material strengthens is strengthened now (some of the boost is left).</summary>
    public bool IsActive(MaterialType type) => MaterialCatalog.Get(type).Use switch
    {
        MaterialUse.LaserAmmo => LaserBoostRounds > 0,
        MaterialUse.Rocket => RocketBoostRounds > 0,
        _ => IsBoosted(type),
    };

    /// <summary>Whether a generator boost (Aegit, Velox) is running.</summary>
    public bool IsBoosted(MaterialType type) => BoostLeft(type) > 0;

    /// <summary>The amount of a currency the pilot has.</summary>
    public long Balance(Currency currency) => currency == Currency.Eter ? Eter : Credits;

    /// <summary>Rounds left.</summary>
    public int AmmoCount(AmmoType type) => Ammo.GetValueOrDefault(type);

    public static bool IsValidConfig(int config) => config is >= 1 and <= ConfigCount;

    /// <summary>Brings a hangar saved by an older version up to date (items fitted before configurations).</summary>
    public void Normalize()
    {
        foreach (var item in Items) item.MigrateLegacy(Ships);
        if (SavedLayout is { } layout)
            foreach (var place in layout) place.MigrateLegacy(Ships);
        if (!IsValidConfig(ActiveConfig)) ActiveConfig = 1;
        if (!AmmoCatalog.IsRocket(SelectedRocket)) SelectedRocket = AmmoType.Rocket1;
        if (!AmmoCatalog.IsSalvo(SelectedSalvo)) SelectedSalvo = AmmoType.Salvo1;
        if (!AmmoCatalog.IsLaser(SelectedAmmo)) SelectedAmmo = AmmoType.Standard;
        foreach (var type in Materials.Keys.Where(type => !MaterialCatalog.IsKnown(type) || Materials[type] <= 0).ToList())
            Materials.Remove(type);
        if (Pet is { } petHold)
            foreach (var type in petHold.Materials.Keys.Where(type => !MaterialCatalog.IsKnown(type) || petHold.Materials[type] <= 0).ToList())
                petHold.Materials.Remove(type);
        if (BoostLeftMs is { } playLeft)
        {
            foreach (var (type, left) in playLeft)
                if (left > 0) BoostEndsMs[type] = Math.Max(BoostEndsMs.GetValueOrDefault(type), UtcNowMs() + left);
            BoostLeftMs = null;
        }
        foreach (var type in BoostEndsMs.Keys.Where(type => !MaterialCatalog.IsKnown(type) || !MaterialCatalog.IsTimed(type)).ToList())
            BoostEndsMs.Remove(type);
        foreach (var drone in Drones) drone.Level = Math.Clamp(drone.Level, 0, HangarRules.MaxLevel);
        PickRocketInStock();
        PickSalvoInStock();
        Formations = Formations.Where(type => type != FormationType.Default && FormationCatalog.IsKnown(type)).Distinct().ToList();
        if (!OwnsFormation(ActiveFormation)) ActiveFormation = FormationType.Default;
        foreach (var drone in Drones) NextItemId = Math.Max(NextItemId, drone.Id + 1);
        foreach (var type in Ammo.Keys.Where(type => !AmmoCatalog.IsKnown(type) || Ammo[type] <= 0).ToList())
            Ammo.Remove(type);
        if (Pet is { } pet)
        {
            pet.Level = Math.Clamp(pet.Level, 0, PetCatalog.MaxLevel);
            pet.Modules = pet.Modules.Where(PetCatalog.IsKnown).Distinct().ToList();
            pet.Fitted = pet.Fitted.Where(pet.Modules.Contains).Distinct().Take(PetCatalog.ModuleSlots(pet.Level)).ToList();
            if (pet.ActiveModule != PetModule.None && !pet.Fitted.Contains(pet.ActiveModule)) pet.ActiveModule = PetModule.None;
        }
        Skills ??= new SkillState();
        Skills.Normalize();
        Quests ??= new QuestState();
        Quests.Normalize();
        ShipLevels ??= new Dictionary<ShipType, int>();
        foreach (var ship in ShipLevels.Keys.Where(ship => !Owns(ship) || ShipLevels[ship] <= 0).ToList()) ShipLevels.Remove(ship);
        foreach (var ship in ShipLevels.Keys.ToList()) ShipLevels[ship] = Math.Min(ShipLevels[ship], HangarRules.MaxLevel);
        if (!StarterAmmoGiven)
        {
            Ammo[AmmoType.Standard] = (int)Math.Min(HangarRules.MaxAmmo, (long)AmmoCount(AmmoType.Standard) + StarterAmmo);
            StarterAmmoGiven = true;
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

    /// <summary>The same for the multi rocket launcher's rockets (<see cref="SelectedSalvo"/>).</summary>
    public bool PickSalvoInStock()
    {
        var picked = PickInStock(SelectedSalvo, AmmoCatalog.Salvos);
        if (picked == SelectedSalvo) return false;
        SelectedSalvo = picked;
        return true;
    }

    private AmmoType PickInStock(AmmoType selected, IReadOnlyList<AmmoType> kinds)
    {
        if (AmmoCount(selected) > 0) return selected;
        foreach (var type in kinds)
            if (AmmoCount(type) > 0) return type;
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
        writer.Put((byte)ActiveConfig);
        writer.Put((byte)SelectedRocket);
        writer.Put((byte)SelectedSalvo);
        writer.Put((byte)Ships.Count);
        foreach (var ship in Ships) writer.Put((byte)ship);
        writer.Put((byte)Drones.Count);
        foreach (var drone in Drones)
        {
            writer.Put(drone.Id);
            writer.Put((byte)drone.Type);
            writer.Put((byte)drone.Level);
        }
        writer.Put(Items.Count);
        foreach (var item in Items)
        {
            writer.Put(item.Id);
            writer.Put((byte)item.Type);
            writer.Put((byte)item.Level);
            PutFits(writer, item.Fits1);
            PutFits(writer, item.Fits2);
        }
        writer.Put((byte)Ammo.Count);
        foreach (var (type, count) in Ammo)
        {
            writer.Put((byte)type);
            writer.Put(count);
        }
        writer.Put((byte)Formations.Count);
        foreach (var formation in Formations) writer.Put((byte)formation);
        writer.Put((byte)ActiveFormation);
        writer.Put((byte)((AutoRockets ? 1 : 0) | (AutoSalvo ? 2 : 0)));
        writer.Put(Pet is not null);
        if (Pet is { } pet)
        {
            writer.Put((byte)pet.Level);
            writer.Put((byte)pet.ActiveModule);
            writer.Put((byte)pet.CollectGroups);
            writer.Put(pet.Out);
            writer.Put((byte)pet.Modules.Count);
            foreach (var module in pet.Modules) writer.Put((byte)module);
            writer.Put((byte)pet.Fitted.Count);
            foreach (var module in pet.Fitted) writer.Put((byte)module);
        }
        SerializeMaterials(writer);
        writer.Put((byte)ShipLevels.Count);
        foreach (var (ship, level) in ShipLevels)
        {
            writer.Put((byte)ship);
            writer.Put((byte)level);
        }
        Skills.Serialize(writer);
        Quests.Serialize(writer);
        writer.Put(SavedLayout is not null);
        if (SavedLayout is null) return;
        writer.Put(SavedLayout.Count);
        foreach (var place in SavedLayout)
        {
            writer.Put(place.Id);
            PutFits(writer, place.Fits1);
            PutFits(writer, place.Fits2);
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
            ActiveConfig = reader.GetByte(),
            SelectedRocket = (AmmoType)reader.GetByte(),
            SelectedSalvo = (AmmoType)reader.GetByte(),
        };
        int ships = reader.GetByte();
        for (var i = 0; i < ships; i++) state.Ships.Add((ShipType)reader.GetByte());
        int drones = reader.GetByte();
        for (var i = 0; i < drones; i++)
        {
            var drone = new OwnedDrone { Id = reader.GetInt(), Type = (DroneType)reader.GetByte(), Level = reader.GetByte() };
            state.Drones.Add(drone);
            state.NextItemId = Math.Max(state.NextItemId, drone.Id + 1);
        }
        var items = reader.GetInt();
        for (var i = 0; i < items; i++)
        {
            var item = new OwnedItem
            {
                Id = reader.GetInt(),
                Type = (ItemType)reader.GetByte(),
                Level = reader.GetByte(),
                Fits1 = GetFits(reader),
                Fits2 = GetFits(reader),
            };
            state.Items.Add(item);
            state.NextItemId = Math.Max(state.NextItemId, item.Id + 1);
        }
        int ammo = reader.GetByte();
        for (var i = 0; i < ammo; i++) state.Ammo[(AmmoType)reader.GetByte()] = reader.GetInt();
        int formations = reader.GetByte();
        for (var i = 0; i < formations; i++) state.Formations.Add((FormationType)reader.GetByte());
        state.ActiveFormation = (FormationType)reader.GetByte();
        var automation = reader.GetByte();
        state.AutoRockets = (automation & 1) != 0;
        state.AutoSalvo = (automation & 2) != 0;
        if (reader.GetBool())
        {
            var pet = new OwnedPet
            {
                Level = reader.GetByte(),
                ActiveModule = (PetModule)reader.GetByte(),
                CollectGroups = (PetCollectGroup)reader.GetByte(),
                Out = reader.GetBool(),
            };
            int modules = reader.GetByte();
            for (var i = 0; i < modules; i++) pet.Modules.Add((PetModule)reader.GetByte());
            int fitted = reader.GetByte();
            for (var i = 0; i < fitted; i++) pet.Fitted.Add((PetModule)reader.GetByte());
            state.Pet = pet;
        }
        state.ReadMaterials(reader);
        int shipLevels = reader.GetByte();
        for (var i = 0; i < shipLevels; i++) state.ShipLevels[(ShipType)reader.GetByte()] = reader.GetByte();
        state.Skills = SkillState.Read(reader);
        state.Quests = QuestState.Read(reader);
        if (!reader.GetBool()) return state;
        var saved = reader.GetInt();
        state.SavedLayout = new List<ItemPlacement>(saved);
        for (var i = 0; i < saved; i++)
            state.SavedLayout.Add(new ItemPlacement
            {
                Id = reader.GetInt(),
                Fits1 = GetFits(reader),
                Fits2 = GetFits(reader),
            });
        return state;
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
