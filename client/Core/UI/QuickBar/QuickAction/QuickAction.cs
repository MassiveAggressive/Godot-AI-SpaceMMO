using System.Collections.Generic;
using System.Linq;
using Godot;
using SpaceMMO.Shared.Economy;

namespace SpaceMMO.Client.UI;

/// <summary>
/// Something a slot of the <see cref="QuickBar"/> can hold: the laser ammunition types, the rockets, the mining
/// tools, the switch for firing rockets, the ship's weapons one by one or in groups, ammunition purchases added from the shop, the pet and the drone formations. <see cref="Id"/> is
/// what the player's bar is saved with, so it never changes for an action.
/// </summary>
public sealed class QuickAction
{
    public string Id { get; }
    public QuickCategory Category { get; }
    public string Name { get; }
    public string IconName { get; }
    public Color Tint { get; }
    /// <summary>A short mark drawn in the corner ("x2").</summary>
    public string Badge { get; }
    /// <summary>The laser ammunition or the rockets this action loads, if it is one.</summary>
    public AmmoType? Ammo { get; }
    /// <summary>The drone formation this action chooses, if it is one.</summary>
    public FormationType? Formation { get; }
    /// <summary>Turns firing rockets on or off.</summary>
    public bool RocketSwitch { get; private init; }
    /// <summary>Turns the mining tools on the locked ore, or off.</summary>
    public bool Mining { get; private init; }
    /// <summary>How many rounds this action buys (of <see cref="Ammo"/>), if it is a purchase.</summary>
    public int? BuyCount { get; private init; }
    /// <summary>Launches or calls back the pet.</summary>
    public bool PetLaunch { get; private init; }
    /// <summary>The pet module this action chooses, if it is one.</summary>
    public PetModule? PetModule { get; private init; }

    /// <summary>The weapons this action turns on and off together (<see cref="ShipWeapons"/> keys); empty for anything else.</summary>
    public IReadOnlyList<string> Weapons { get; private init; } = [];

    /// <summary>What the slot shows: the named icon, or the formation's own drawing.</summary>
    public Texture2D? Icon => Formation is { } formation ? FormationIcon.Of(formation) : UiStyle.Icon(IconName);

    private QuickAction(string id, QuickCategory category, string name, string iconName, Color tint, string badge,
        AmmoType? ammo, FormationType? formation = null)
    {
        Formation = formation;
        Id = id;
        Category = category;
        Name = name;
        IconName = iconName;
        Tint = tint;
        Badge = badge;
        Ammo = ammo;
    }

    /// <summary>Every fixed action, by category in palette order (purchases are made from their ids, <see cref="Find"/>).</summary>
    public static readonly IReadOnlyList<QuickAction> All =
        AmmoCatalog.Lasers.Select(AmmoAction).Concat(AmmoCatalog.Rockets.Select(RocketAction))
            .Concat([MiningAction(), RocketSwitchAction(), PetLaunchAction()]).Concat(PetCatalog.Modules.Select(PetModuleAction))
            .Concat(FormationCatalog.All.Select(FormationAction)).ToList();

    public static IReadOnlyList<QuickCategory> Categories { get; } =
        [QuickCategory.LaserAmmo, QuickCategory.Rockets, QuickCategory.Weapons, QuickCategory.Mining, QuickCategory.Automation, QuickCategory.QuickBuy,
            QuickCategory.Pet, QuickCategory.Formations];

    /// <summary>
    /// The action with <paramref name="id"/>: a fixed one, weapons ("weapons:Laser1#1,Laser1#2") or a purchase
    /// ("buy:Dense:500").
    /// </summary>
    public static QuickAction? Find(string id) =>
        All.FirstOrDefault(a => a.Id == id) ?? (id.StartsWith(WeaponsPrefix) ? OfWeapons(id[WeaponsPrefix.Length..].Split(',')) : ParsePurchase(id));

    private const string WeaponsPrefix = "weapons:";

    /// <summary>The weapon with this key (<see cref="ShipWeapons"/>), or several fired together: a group. Null if none of them is a weapon.</summary>
    public static QuickAction? OfWeapons(IReadOnlyList<string> keys)
    {
        var weapons = keys.Where(key => key == ShipWeapons.DronesKey || ShipWeapons.Parse(key) is not null)
            .Select(key => (Key: key, Model: ShipWeapons.Parse(key)?.Type, Look: LookOf(key))).ToList();
        if (weapons.Count == 0) return null;
        var first = weapons[0];
        var mixed = weapons.Exists(weapon => weapon.Model != first.Model);
        var name = weapons.Count == 1
            ? first.Model is null ? "Dronların lazerleri" : $"{ShipWeapons.Parse(first.Key)!.Value.Number}. {first.Look.Name}"
            : "Grup: " + string.Join(", ", weapons.GroupBy(weapon => weapon.Look.Name)
                .Select(model => model.Count() > 1 ? $"{model.Count()} × {model.Key}" : model.Key));
        var tools = weapons.TrueForAll(weapon => weapon.Model is { } type && ItemCatalog.Get(type).IsMiningTool);
        return new QuickAction(WeaponsPrefix + string.Join(',', weapons.Select(weapon => weapon.Key)), QuickCategory.Weapons,
            $"{name}. {(tools ? "Hedefteki madeni kazar" : "Hedefe ateş eder")}, yeniden basınca durur",
            weapons.TrueForAll(weapon => weapon.Look.Icon == first.Look.Icon) ? first.Look.Icon : "Weapon",
            mixed ? UiStyle.Text : first.Look.Tint, mixed ? "GRUP" : first.Look.Badge, null)
        { Weapons = weapons.Select(weapon => weapon.Key).ToList() };
    }

    private static (string Name, string Icon, Color Tint, string Badge) LookOf(string key)
    {
        if (ShipWeapons.Parse(key) is not { } weapon) return ("dronların lazerleri", "Drone", UiStyle.Accent, "DRON");
        var item = ItemCatalog.Get(weapon.Type);
        return (item.Name, UiStyle.IconName(item.Category), UiStyle.TierColor(weapon.Type), item.Name.Split(' ')[0]);
    }

    /// <summary>The purchase of <paramref name="count"/> rounds of <paramref name="type"/>.</summary>
    public static QuickAction Purchase(AmmoType type, int count)
    {
        var ammo = AmmoCatalog.Get(type);
        var look = ammo.IsRocket ? RocketAction(type) : AmmoAction(type);
        return new QuickAction($"buy:{type}:{count}", QuickCategory.QuickBuy,
            $"{count:N0} {ammo.Name} satın al ({ammo.PricePerRound * count:N0} kredi)", look.IconName, look.Tint,
            $"+{ShortCount(count)}", type) { BuyCount = count };
    }

    private static QuickAction? ParsePurchase(string id)
    {
        var parts = id.Split(':');
        if (parts.Length != 3 || parts[0] != "buy" || !System.Enum.TryParse<AmmoType>(parts[1], out var type)
            || !AmmoCatalog.IsKnown(type) || !int.TryParse(parts[2], out var count)
            || count is < 1 or > HangarRules.MaxAmmoPerPurchase)
            return null;
        return Purchase(type, count);
    }

    /// <summary>
    /// Quick purchases in a fixed order wherever they were added: the shop's ammunition order (lasers,
    /// then rockets), then the amount, smallest first.
    /// </summary>
    public static IEnumerable<QuickAction> InShopOrder(IEnumerable<QuickAction> purchases)
    {
        var order = AmmoCatalog.Lasers.Concat(AmmoCatalog.Rockets).ToList();
        return purchases.OrderBy(a => a.Ammo is { } type ? order.IndexOf(type) : int.MaxValue).ThenBy(a => a.BuyCount ?? 0);
    }

    /// <summary>A count short enough for a slot's corner (500, 10k, 1,5M).</summary>
    public static string ShortCount(int count) => count switch
    {
        >= 1_000_000 => $"{count / 1_000_000f:0.#}M",
        >= 10_000 => $"{count / 1000}k",
        >= 1000 => $"{count / 1000f:0.#}k",
        _ => count.ToString(),
    };

    public static IEnumerable<QuickAction> In(QuickCategory category) => All.Where(a => a.Category == category);

    public static string CategoryName(QuickCategory category) => category switch
    {
        QuickCategory.LaserAmmo => "Lazer cephanesi",
        QuickCategory.Rockets => "Roketler",
        QuickCategory.Weapons => "Silahlar (çubuğa sürükle; bir silahın üstüne bırakınca birlikte ateş ederler)",
        QuickCategory.Mining => "Maden silahları",
        QuickCategory.Automation => "Otomasyon",
        QuickCategory.Pet => "Pet",
        QuickCategory.QuickBuy => "Hızlı cephane satın alma (mağazadan eklenir; sağ tıkla silinir)",
        QuickCategory.Formations => "Dron formasyonları",
        _ => category.ToString(),
    };

    public static string CategoryIcon(QuickCategory category) => category switch
    {
        QuickCategory.LaserAmmo => "Ammo",
        QuickCategory.Rockets => "RocketLauncher",
        QuickCategory.Weapons => "Weapon",
        QuickCategory.Mining => "MiningLaser",
        QuickCategory.Automation => "Settings",
        QuickCategory.Pet => "Pet",
        QuickCategory.QuickBuy => "Shop",
        QuickCategory.Formations => "Drone",
        _ => "Ammo",
    };

    /// <summary>The bar a pilot starts with: the laser ammunition and the rockets in the first slots.</summary>
    public static string[] DefaultBar(int slots)
    {
        var ammo = All.Where(a => a.Category is QuickCategory.LaserAmmo or QuickCategory.Rockets).ToList();
        var bar = new string[slots];
        for (var i = 0; i < slots; i++) bar[i] = i < ammo.Count ? ammo[i].Id : "";
        return bar;
    }

    private static QuickAction MiningAction() =>
        new("mine:all", QuickCategory.Mining, "Maden silahları: hedefteki madeni kazar, yeniden basınca durur",
            "MiningLaser", new Color(1f, 0.8f, 0.4f), "", null) { Mining = true };

    private static QuickAction RocketSwitchAction() =>
        new("auto:1", QuickCategory.Automation,
            "Otomatik roket (açıkken lazerle saldırınca roketler de atılır; kapalıyken yalnızca roket slotuyla atılır)",
            "RocketLauncher", new Color(1f, 0.85f, 0.5f), "OTO", null) { RocketSwitch = true };

    private static QuickAction PetLaunchAction() =>
        new("pet:launch", QuickCategory.Pet, "Peti çıkar / geri çağır", "Pet", new Color(0.45f, 1f, 0.85f), "", null)
        { PetLaunch = true };

    private static QuickAction PetModuleAction(PetModule module) =>
        new($"pet:{module}", QuickCategory.Pet, $"Pet: {PetCatalog.ModuleName(module)}", "Pet", module switch
        {
            Shared.Economy.PetModule.Defense => UiStyle.Accent,
            Shared.Economy.PetModule.Collect => UiStyle.Good,
            _ => UiStyle.Bad,
        }, module switch
        {
            Shared.Economy.PetModule.Defense => "SAV",
            Shared.Economy.PetModule.Collect => "TOP",
            _ => "KAM",
        }, null) { PetModule = module };

    private static QuickAction FormationAction(FormationType type) =>
        new($"formation:{type}", QuickCategory.Formations, $"{FormationCatalog.Get(type).Name} formasyonu",
            "Drone", new Color(0.55f, 0.9f, 1f), "", null, type);

    private static QuickAction RocketAction(AmmoType type)
    {
        var rocket = AmmoCatalog.Get(type);
        var tint = type switch
        {
            AmmoType.Rocket2 => new Color(0.5f, 1f, 0.6f),
            AmmoType.Rocket3 => new Color(1f, 0.78f, 0.35f),
            _ => new Color(0.75f, 0.85f, 1f),
        };
        return new QuickAction($"rocket:{type}", QuickCategory.Rockets,
            $"{rocket.Name} ({rocket.Damage} hasar; roketatarlar bunu atar)", "Rocket", tint,
            rocket.Key, type);
    }

    private static QuickAction AmmoAction(AmmoType type)
    {
        var ammo = AmmoCatalog.Get(type);
        var tint = type switch
        {
            AmmoType.Dense => new Color(0.45f, 0.9f, 0.5f),
            AmmoType.Plasma => new Color(0.8f, 0.55f, 1f),
            _ => new Color(0.85f, 0.88f, 0.95f),
        };
        return new QuickAction($"ammo:{type}", QuickCategory.LaserAmmo,
            $"{ammo.Name} cephane (x{ammo.DamageMultiplier:0} hasar)", "Ammo", tint, $"x{ammo.DamageMultiplier:0}", type);
    }
}
