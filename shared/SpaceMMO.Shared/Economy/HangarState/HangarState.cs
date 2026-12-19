using System.Text.Json.Serialization;
using LiteNetLib.Utils;
using SpaceMMO.Shared.Gameplay;

namespace SpaceMMO.Shared.Economy;

/// <summary>
/// What a pilot owns: credits, Eter, energy, ships (one of them active), drones, items, ammunition, raw materials and ore. There are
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
    /// <summary>Raw materials carried.</summary>
    public Dictionary<MaterialType, int> Materials { get; set; } = new();
    /// <summary>Ore crystals carried (picked up on 5-3, sold for energy at the outpost on 5-2).</summary>
    public Dictionary<OreType, int> Ores { get; set; } = new();
    /// <summary>Play time left (ms) of each generator boost paid for with Aegit or Velox.</summary>
    public Dictionary<MaterialType, int> BoostLeftMs { get; set; } = new();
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
        state.AddItem(ItemType.Laser1).Ships1.Add(ShipType.Starter);
        state.AddItem(ItemType.Laser1).Ships1.Add(ShipType.Starter);
        state.AddItem(ItemType.Shield1).Ships1.Add(ShipType.Starter);
        return state;
    }

    public bool Owns(ShipType ship) => Ships.Contains(ship);

    public OwnedItem? FindItem(int id) => Items.Find(item => item.Id == id);

    public OwnedDrone? FindDrone(int id) => Drones.Find(drone => drone.Id == id);

    /// <summary>Items fitted to <paramref name="ship"/> in any configuration.</summary>
    public IEnumerable<OwnedItem> ItemsOn(ShipType ship) => Items.Where(item => item.IsIn(ship, 1) || item.IsIn(ship, 2));

    /// <summary>Items in configuration <paramref name="config"/> of <paramref name="ship"/>.</summary>
    public IEnumerable<OwnedItem> ItemsIn(ShipType ship, int config) => Items.Where(item => item.IsIn(ship, config));

    /// <summary>Items on drone <paramref name="droneId"/> in configuration <paramref name="config"/>.</summary>
    public IEnumerable<OwnedItem> ItemsOnDrone(int droneId, int config) =>
        Items.Where(item => item.IsOnDrone(droneId, config));

    /// <summary>Items on the pet in configuration <paramref name="config"/>.</summary>
    public IEnumerable<OwnedItem> ItemsOnPet(int config) => Items.Where(item => item.IsOnPet(config));

    /// <summary>Items in configuration <paramref name="config"/> of the active ship and of the drones.</summary>
    public IEnumerable<OwnedItem> ItemsInUse(int config) =>
        Items.Where(item => item.IsIn(ActiveShip, config) || (item.DroneIn(config) is { } drone && FindDrone(drone) is not null));

    /// <summary>The items in use: the active configuration of the active ship and its drones.</summary>
    [JsonIgnore]
    public IEnumerable<OwnedItem> ActiveItems => ItemsInUse(ActiveConfig);

    /// <summary>Whether the pilot can fly <paramref name="type"/> (the default always).</summary>
    public bool OwnsFormation(FormationType type) => type == FormationType.Default || Formations.Contains(type);

    public int MaterialCount(MaterialType type) => Materials.GetValueOrDefault(type);

    public int OreCount(OreType type) => Ores.GetValueOrDefault(type);

    /// <summary>Whether what a material strengthens is strengthened now (some of the boost is left).</summary>
    public bool IsActive(MaterialType type) => MaterialCatalog.Get(type).Use switch
    {
        MaterialUse.LaserAmmo => LaserBoostRounds > 0,
        MaterialUse.Rocket => RocketBoostRounds > 0,
        _ => IsBoosted(type),
    };

    /// <summary>Whether a generator boost (Aegit, Velox) is running.</summary>
    public bool IsBoosted(MaterialType type) => BoostLeftMs.GetValueOrDefault(type) > 0;

    /// <summary>The amount of a currency the pilot has.</summary>
    public long Balance(Currency currency) => currency == Currency.Eter ? Eter : Credits;

    /// <summary>Rounds left.</summary>
    public int AmmoCount(AmmoType type) => Ammo.GetValueOrDefault(type);

    public static bool IsValidConfig(int config) => config is >= 1 and <= ConfigCount;

    /// <summary>Brings a hangar saved by an older version up to date (items fitted before configurations).</summary>
    public void Normalize()
    {
        foreach (var item in Items) item.MigrateLegacy();
        if (!IsValidConfig(ActiveConfig)) ActiveConfig = 1;
        if (!AmmoCatalog.IsRocket(SelectedRocket)) SelectedRocket = AmmoType.Rocket1;
        if (!AmmoCatalog.IsSalvo(SelectedSalvo)) SelectedSalvo = AmmoType.Salvo1;
        if (!AmmoCatalog.IsLaser(SelectedAmmo)) SelectedAmmo = AmmoType.Standard;
        foreach (var type in Materials.Keys.Where(type => !MaterialCatalog.IsKnown(type) || Materials[type] <= 0).ToList())
            Materials.Remove(type);
        foreach (var type in Ores.Keys.Where(type => !OreCatalog.IsKnown(type) || Ores[type] <= 0).ToList())
            Ores.Remove(type);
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
            PutShips(writer, item.Ships1);
            PutShips(writer, item.Ships2);
            writer.Put(item.Drone1 ?? 0);
            writer.Put(item.Drone2 ?? 0);
            writer.Put((byte)((item.Pet1 ? 1 : 0) | (item.Pet2 ? 2 : 0)));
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
        writer.Put(SavedLayout is not null);
        if (SavedLayout is null) return;
        writer.Put(SavedLayout.Count);
        foreach (var place in SavedLayout)
        {
            writer.Put(place.Id);
            PutShips(writer, place.Ships1);
            PutShips(writer, place.Ships2);
            writer.Put(place.Drone1 ?? 0);
            writer.Put(place.Drone2 ?? 0);
        }
    }

    /// <summary>The materials part, ores included (also sent alone in a <c>MaterialsPacket</c>).</summary>
    public void SerializeMaterials(NetDataWriter writer)
    {
        writer.Put((byte)Materials.Count);
        foreach (var (type, count) in Materials)
        {
            writer.Put((byte)type);
            writer.Put(count);
        }
        writer.Put((byte)BoostLeftMs.Count);
        foreach (var (type, left) in BoostLeftMs)
        {
            writer.Put((byte)type);
            writer.Put(left);
        }
        writer.Put(LaserBoostRounds);
        writer.Put(RocketBoostRounds);
        writer.Put((byte)Ores.Count);
        foreach (var (type, count) in Ores)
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
        BoostLeftMs.Clear();
        count = reader.GetByte();
        for (var i = 0; i < count; i++) BoostLeftMs[(MaterialType)reader.GetByte()] = reader.GetInt();
        LaserBoostRounds = reader.GetInt();
        RocketBoostRounds = reader.GetInt();
        Ores.Clear();
        count = reader.GetByte();
        for (var i = 0; i < count; i++) Ores[(OreType)reader.GetByte()] = reader.GetInt();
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
                Ships1 = GetShips(reader),
                Ships2 = GetShips(reader),
                Drone1 = Drone(reader.GetInt()),
                Drone2 = Drone(reader.GetInt()),
            };
            var pet = reader.GetByte();
            item.Pet1 = (pet & 1) != 0;
            item.Pet2 = (pet & 2) != 0;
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
        if (!reader.GetBool()) return state;
        var saved = reader.GetInt();
        state.SavedLayout = new List<ItemPlacement>(saved);
        for (var i = 0; i < saved; i++)
            state.SavedLayout.Add(new ItemPlacement
            {
                Id = reader.GetInt(),
                Ships1 = GetShips(reader),
                Ships2 = GetShips(reader),
                Drone1 = Drone(reader.GetInt()),
                Drone2 = Drone(reader.GetInt()),
            });
        return state;
    }

    private static void PutShips(NetDataWriter writer, List<ShipType> ships)
    {
        writer.Put((byte)ships.Count);
        foreach (var ship in ships) writer.Put((byte)ship);
    }

    private static List<ShipType> GetShips(NetDataReader reader)
    {
        int count = reader.GetByte();
        var ships = new List<ShipType>(count);
        for (var i = 0; i < count; i++) ships.Add((ShipType)reader.GetByte());
        return ships;
    }

    private static int? Drone(int id) => id == 0 ? null : id;
}
