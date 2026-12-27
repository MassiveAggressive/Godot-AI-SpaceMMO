using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using SpaceMMO.Shared.Economy;
using SpaceMMO.Shared.Industry;
using SpaceMMO.Shared.Progression;

namespace SpaceMMO.ZoneServer;

/// <summary>
/// The hangar as stored in the <c>pilots.hangar</c> column. Credits are left out: they have their own column. Every
/// save is stamped with <see cref="HangarState.CurrentSchemaVersion"/>; loading guards against what this server
/// cannot keep (<see cref="Load"/>).
/// </summary>
public static class HangarJson
{
    private static readonly JsonSerializerOptions Options = new() { WriteIndented = false };

    /// <summary>The same, but a property the hangar classes do not have is an error (to notice unknown data).</summary>
    private static readonly JsonSerializerOptions Strict = new()
    {
        WriteIndented = false,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
    };

    /// <summary>Settings older saves have that no longer exist: dropped without counting as a loss.</summary>
    private static readonly string[] Retired = ["AutoRockets"];

    /// <summary>
    /// Parts of a hangar that change all the time in play (ammunition, materials, currencies earned by kills,
    /// selections, progress counters): a save that changes only these takes no history copy (<see cref="SameOwnership"/>).
    /// Anything not listed counts as owned, so a field added later is guarded by default.
    /// </summary>
    private static readonly string[] Volatile =
    [
        nameof(HangarState.Credits), nameof(HangarState.Eter), nameof(HangarState.Energy),
        nameof(HangarState.ActiveShip), nameof(HangarState.Ammo), nameof(HangarState.SelectedAmmo),
        nameof(HangarState.SelectedRocket),
        "Materials", "Depot", "Parts", // of hangars saved before things had a place
        nameof(HangarState.Stations), nameof(HangarState.Notice), nameof(HangarState.BoostEndsMs),
        nameof(HangarState.LaserBoostRounds), nameof(HangarState.RocketBoostRounds),
        nameof(HangarState.ActiveFormation),
        .. Retired,
        // Worked out from the rest, but written too.
        nameof(HangarState.PetCargoCapacity), nameof(HangarState.PetMaterialsHeld), nameof(HangarState.PetCargoRoom),
    ];

    private static readonly string[] VolatilePet =
        [nameof(OwnedPet.Out), nameof(OwnedPet.Materials), nameof(OwnedPet.ActiveModule), nameof(OwnedPet.CollectGroups), nameof(OwnedPet.At)];

    public static string Write(HangarState state)
    {
        var credits = state.Credits;
        state.Credits = 0; // stored in pilots.credits
        state.SchemaVersion = HangarState.CurrentSchemaVersion;
        try
        {
            return JsonSerializer.Serialize(state, Options);
        }
        finally
        {
            state.Credits = credits;
        }
    }

    /// <summary>The saved hangar with <paramref name="credits"/>, or a new pilot's starter kit if none was saved.</summary>
    public static HangarState Read(string? json, long credits) =>
        Load(json, credits).State ?? throw new InvalidOperationException("The hangar was saved by a newer version.");

    /// <summary>
    /// Reads a saved hangar (or gives a new pilot's starter kit) and tells what this server could not keep: a newer
    /// save format refuses it (<see cref="HangarLoad.TooNew"/>); unknown fields and entries that normalizing drops
    /// are listed in <see cref="HangarLoad.Losses"/>. One older than <see cref="HangarState.OldestKeptVersion"/> starts over
    /// (<see cref="HangarLoad.Reset"/>). A hangar that cannot be read at all throws.
    /// </summary>
    /// <param name="home">The map of the station things without a place are put at (all of an older hangar's).</param>
    public static HangarLoad Load(string? json, long credits, int home = HangarState.DefaultHome)
    {
        if (string.IsNullOrEmpty(json))
        {
            var starter = HangarState.CreateStarter();
            starter.Credits = credits + HangarState.StarterCredits;
            starter.Normalize(home);
            return new HangarLoad(starter, HangarState.CurrentSchemaVersion, []);
        }

        var savedVersion = VersionOf(json);
        if (savedVersion > HangarState.CurrentSchemaVersion) return new HangarLoad(null, savedVersion, []);
        if (savedVersion < HangarState.OldestKeptVersion)
            return new HangarLoad(HangarState.CreateStarter(HangarState.StarterCredits), savedVersion, [], Reset: true); // credits start over too

        var losses = new List<string>();
        try
        {
            var known = JsonNode.Parse(json);
            if (known is JsonObject saved)
                foreach (var name in Retired) saved.Remove(name);
            known.Deserialize<HangarState>(Strict);
        }
        catch (JsonException e)
        {
            losses.Add($"bilinmeyen veri ({e.Message})");
        }

        var state = JsonSerializer.Deserialize<HangarState>(json, Options) ?? HangarState.CreateStarter();
        state.Credits = credits;
        var before = Census(state);
        state.Normalize(home); // hangars saved by older versions
        var after = Census(state);
        foreach (var (what, count) in before)
            if (after.GetValueOrDefault(what) < count) losses.Add($"{what}: {count} → {after.GetValueOrDefault(what)}");
        return new HangarLoad(state, savedVersion, losses);
    }

    /// <summary>
    /// Whether two saved hangars hold the same things, ignoring what changes all the time in play (<see cref="Volatile"/>)
    /// and how the JSON is written (the database's jsonb reorders keys).
    /// </summary>
    public static bool SameOwnership(string a, string b)
    {
        try
        {
            return JsonNode.DeepEquals(Owned(a), Owned(b));
        }
        catch (JsonException)
        {
            return false;
        }
    }

    private static JsonNode? Owned(string json)
    {
        var node = JsonNode.Parse(json);
        if (node is not JsonObject hangar) return node;
        var stations = hangar[nameof(HangarState.Stations)];
        foreach (var name in Volatile) hangar.Remove(name);
        if (hangar[nameof(HangarState.Pets)] is JsonArray pets)
            foreach (var pet in pets.OfType<JsonObject>())
                foreach (var name in VolatilePet) pet.Remove(name);
        // Moving things changes nothing owned: where they are does not count, and pet modules in no pet only in all.
        var modules = new Dictionary<string, long>();
        void Count(JsonNode? store)
        {
            foreach (var (module, count) in store?[nameof(Store.PetModules)] as JsonObject ?? [])
                modules[module] = modules.GetValueOrDefault(module) + (count?.GetValue<long>() ?? 0);
        }
        foreach (var store in (stations as JsonObject)?.Select(pair => pair.Value) ?? []) Count(store);
        if (hangar[nameof(HangarState.Ships)] is JsonArray ships)
            foreach (var ship in ships.OfType<JsonObject>())
            {
                Count(ship[nameof(OwnedShip.Hold)]);
                ship.Remove(nameof(OwnedShip.Hold));
                ship.Remove(nameof(OwnedShip.Station));
                ship.Remove(nameof(OwnedShip.Refill));
            }
        if (modules.Count > 0) hangar["SpareModules"] = JsonSerializer.SerializeToNode(new SortedDictionary<string, long>(modules));
        foreach (var kind in new[] { nameof(HangarState.Items), nameof(HangarState.Drones) })
            if (hangar[kind] is JsonArray things)
                foreach (var thing in things.OfType<JsonObject>()) thing.Remove(nameof(OwnedItem.At));
        if (hangar[nameof(HangarState.Blueprints)] is JsonArray blueprints)
            foreach (var blueprint in blueprints.OfType<JsonObject>()) blueprint.Remove(nameof(OwnedBlueprint.At));
        if (hangar[nameof(HangarState.Skills)] is JsonObject skills)
        {
            // XP comes in all the time: only a level gained (or lost) counts as a change.
            skills.Remove(nameof(SkillState.FreeXp));
            LevelsOnly<SkillType>(skills[nameof(SkillState.Xp)], SkillCatalog.IsKnown, SkillCatalog.LevelAt);
            LevelsOnly<ItemType>(skills[nameof(SkillState.Mastery)], ItemCatalog.IsKnown, (_, xp) => Mastery.LevelAt(xp));
            if (skills[nameof(SkillState.Mastery)] is null or JsonObject { Count: 0 }) skills.Remove(nameof(SkillState.Mastery)); // older saves have none
        }
        if (hangar[nameof(HangarState.Quests)] is JsonObject quests) quests.Remove("Active");
        return hangar;
    }

    /// <summary>Replaces XP by the level it is enough for (level 0 is as good as none).</summary>
    private static void LevelsOnly<T>(JsonNode? node, Func<T, bool> isKnown, Func<T, double, int> levelAt) where T : struct, Enum
    {
        if (node is not JsonObject xp) return;
        foreach (var name in xp.Select(pair => pair.Key).ToList())
        {
            if (!Enum.TryParse<T>(name, out var what) || !isKnown(what) || xp[name] is not JsonValue value
                || !value.TryGetValue<double>(out var amount)) continue;
            var level = levelAt(what, amount);
            if (level == 0) xp.Remove(name);
            else xp[name] = level;
        }
    }

    /// <summary>The save format a saved hangar was written in (0 before versions were written, or if unreadable).</summary>
    public static int VersionOf(string json)
    {
        using var document = TryParse(json);
        if (document is null) return 0;
        return document.RootElement.ValueKind == JsonValueKind.Object
               && document.RootElement.TryGetProperty(nameof(HangarState.SchemaVersion), out var version)
               && version.TryGetInt32(out var value)
            ? value
            : 0;
    }

    private static JsonDocument? TryParse(string json)
    {
        try
        {
            return JsonDocument.Parse(json);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>The pets, the one of a hangar saved when there was only one too.</summary>
    private static IEnumerable<OwnedPet> AllPets(HangarState state) =>
        (state.Pets ?? []).Concat(state.OnlyPet is { } only ? [only] : []);

    private static IEnumerable<Store> Stores(HangarState state) => state.Stations.Values.Concat(state.Ships.Select(ship => ship.Hold));

    private static int AmmoKinds(HangarState state) => Stores(state).SelectMany(store => store.Ammo).Concat(state.OldAmmo ?? [])
        .Where(held => held.Value > 0).Select(held => held.Key).Distinct().Count();

    private static long Goods<T>(Dictionary<T, int>? goods) where T : notnull => goods?.Values.Where(count => count > 0).Sum(count => (long)count) ?? 0;

    /// <summary>How much of each kind of thing a hangar holds: what loading must not lose.</summary>
    private static Dictionary<string, long> Census(HangarState state) => new()
    {
        ["gemi"] = state.Ships.DistinctBy(ship => ship.Id).Count(),
        ["eşya"] = state.Items.Count,
        ["dron"] = state.Drones.Count,
        ["formasyon"] = state.Formations.Where(type => type != FormationType.Default).Distinct().Count(),
        ["cephane türü"] = AmmoKinds(state),
        ["hammadde"] = Goods(state.OldMaterials) + Goods(state.OldDepot) + Stores(state).Sum(store => Goods(store.Materials))
                       + AllPets(state).Sum(pet => Goods(pet.Materials)),
        ["parça türü"] = Stores(state).SelectMany(store => store.Parts).Concat(state.OldParts ?? [])
            .Where(held => held.Value > 0).Select(held => held.Key).Distinct().Count(),
        ["plan"] = state.Blueprints.Count,
        ["üretim işi"] = state.Jobs.Count,
        ["pet"] = AllPets(state).Count(),
        ["pet modülü"] = Goods(state.OldPetModules) + Stores(state).Sum(store => Goods(store.PetModules)) + AllPets(state).Sum(pet => (pet.Modules ?? pet.Fitted).Distinct().Count()),
        ["yetenek seviyeleri"] = state.Skills?.Xp.Keys.Where(SkillCatalog.IsKnown).Sum(state.Skills.Level) ?? 0,
        ["ustalık seviyeleri"] = state.Skills?.Mastery?.Values.Sum(Mastery.LevelAt) ?? 0,
        ["açılmış hat"] = state.Skills?.Lines.Distinct().Count() ?? 0,
        ["serbest deneyim"] = (long)(state.Skills?.FreeXp ?? 0),
        ["biten görev"] = state.Quests?.Done.Distinct().Count() ?? 0,
        ["Eter"] = state.Eter,
        ["Enerji"] = state.Energy,
    };
}
