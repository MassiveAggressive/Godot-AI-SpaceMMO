using System.Collections.Generic;
using System.Linq;
using Godot;
using SpaceMMO.Shared.Economy;

namespace SpaceMMO.Client.UI;

/// <summary>
/// Something a slot of the <see cref="QuickBar"/> can hold: the laser ammunition types, the rockets of the rocket
/// launcher and of the multi rocket launcher, the mines, the launchers' automation switches, ammunition purchases added from the shop and the drone formations. <see cref="Id"/> is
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
    /// <summary>The laser ammunition, the rockets or the mine this action loads (or lays), if it is one.</summary>
    public AmmoType? Ammo { get; }
    /// <summary>The drone formation this action chooses, if it is one.</summary>
    public FormationType? Formation { get; }
    /// <summary>The launcher whose automation this action switches (1 rocket launcher, 2 multi), if it is one.</summary>
    public int? Launcher { get; private init; }
    /// <summary>How many rounds this action buys (of <see cref="Ammo"/>), if it is a purchase.</summary>
    public int? BuyCount { get; private init; }
    /// <summary>Launches or calls back the pet.</summary>
    public bool PetLaunch { get; private init; }
    /// <summary>The extra this action uses, if it is one.</summary>
    public ItemType? Extra { get; private init; }
    /// <summary>The pet module this action chooses, if it is one.</summary>
    public PetModule? PetModule { get; private init; }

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
            .Concat(AmmoCatalog.Salvos.Select(SalvoAction)).Concat(AmmoCatalog.Mines.Select(MineAction))
            .Concat([AutomationAction(1), AutomationAction(2)])
            .Concat(ItemCatalog.In(ItemCategory.Extra).Select(ExtraAction))
            .Concat([PetLaunchAction()]).Concat(PetCatalog.Modules.Select(PetModuleAction))
            .Concat(FormationCatalog.All.Select(FormationAction)).ToList();

    public static IReadOnlyList<QuickCategory> Categories { get; } =
        [QuickCategory.LaserAmmo, QuickCategory.Rockets, QuickCategory.Salvos, QuickCategory.Mines,
            QuickCategory.Automation, QuickCategory.Extras, QuickCategory.QuickBuy,
            QuickCategory.Pet, QuickCategory.Formations];

    /// <summary>The action with <paramref name="id"/>: a fixed one, or a purchase ("buy:Dense:500").</summary>
    public static QuickAction? Find(string id) => All.FirstOrDefault(a => a.Id == id) ?? ParsePurchase(id);

    /// <summary>The purchase of <paramref name="count"/> rounds of <paramref name="type"/>.</summary>
    public static QuickAction Purchase(AmmoType type, int count)
    {
        var ammo = AmmoCatalog.Get(type);
        var look = ammo.Kind switch
        {
            AmmoKind.Rocket => RocketAction(type),
            AmmoKind.Salvo => SalvoAction(type),
            AmmoKind.Mine => MineAction(type),
            _ => AmmoAction(type),
        };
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
    /// Quick purchases in a fixed order wherever they were added: the shop's ammunition order (lasers, rockets,
    /// salvo rockets, mines), then the amount, smallest first.
    /// </summary>
    public static IEnumerable<QuickAction> InShopOrder(IEnumerable<QuickAction> purchases)
    {
        var order = AmmoCatalog.Lasers.Concat(AmmoCatalog.Rockets).Concat(AmmoCatalog.Salvos).Concat(AmmoCatalog.Mines).ToList();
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
        QuickCategory.Rockets => "Roketatar roketleri",
        QuickCategory.Salvos => "Çoklu roketatar roketleri",
        QuickCategory.Mines => "Mayınlar",
        QuickCategory.Automation => "Otomasyon",
        QuickCategory.Extras => "Ekstralar (gemiye takılı olanlar)",
        QuickCategory.Pet => "Pet",
        QuickCategory.QuickBuy => "Hızlı cephane satın alma (mağazadan eklenir; sağ tıkla silinir)",
        QuickCategory.Formations => "Dron formasyonları",
        _ => category.ToString(),
    };

    public static string CategoryIcon(QuickCategory category) => category switch
    {
        QuickCategory.LaserAmmo => "Ammo",
        QuickCategory.Rockets => "RocketLauncher",
        QuickCategory.Salvos => "MultiLauncher",
        QuickCategory.Mines => "Mine",
        QuickCategory.Automation => "Settings",
        QuickCategory.Extras => "Teleport",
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

    private static QuickAction AutomationAction(int launcher) =>
        new($"auto:{launcher}", QuickCategory.Automation,
            launcher == 1
                ? "Roketatar otomatik atış (açıkken saldırırken kendisi atar; kapalıyken yalnızca Space ya da roket slotuyla)"
                : "Çoklu roketatar otomatik atış (açıkken dolunca kendisi atar; kapalıyken yalnızca roket slotuyla)",
            launcher == 1 ? "RocketLauncher" : "MultiLauncher", new Color(1f, 0.85f, 0.5f), "OTO", null)
        { Launcher = launcher };

    /// <summary>The action that uses an extra (its id: "extra:Teleporter").</summary>
    public static QuickAction ExtraAction(ItemType type) =>
        new($"extra:{type}", QuickCategory.Extras, type switch
        {
            ItemType.Teleporter => $"{ItemCatalog.Get(type).Name}: {HangarRules.TeleportDelayMs / 1000} sn sonra en yakın üssüne ışınlar",
            _ => ItemCatalog.Get(type).Name,
        }, "Teleport", new Color(0.6f, 0.8f, 1f), "", null) { Extra = type };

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
            $"{rocket.Name} ({rocket.Damage} hasar; roketatar bunu atar, hedef varken basınca atar)", "Rocket", tint,
            rocket.Key, type);
    }

    private static QuickAction SalvoAction(AmmoType type)
    {
        var rocket = AmmoCatalog.Get(type);
        var tint = type switch
        {
            AmmoType.Salvo2 => new Color(0.5f, 1f, 0.6f),
            AmmoType.Salvo3 => new Color(1f, 0.78f, 0.35f),
            _ => new Color(0.75f, 0.85f, 1f),
        };
        return new QuickAction($"salvo:{type}", QuickCategory.Salvos,
            $"{rocket.Name} ({rocket.Damage} hasar; çoklu roketatar bunu doldurur, hedef varken basınca dolanları atar)",
            "Salvo", tint, rocket.Key, type);
    }

    private static QuickAction MineAction(AmmoType type)
    {
        var mine = AmmoCatalog.Get(type);
        var effect = mine.SlowPercent > 0
            ? $"{mine.Radius:0} m içindekileri {mine.EffectMs / 1000} sn %{mine.SlowPercent} yavaşlatır"
            : $"{mine.Radius:0} m içine {mine.Damage:N0} hasar";
        return new QuickAction($"mine:{type}", QuickCategory.Mines,
            $"{mine.Name} (bırakır; 5 sn sonra üstünden geçen gemiyle patlar, {effect})", "Mine", MineColor(type),
            mine.Key, type);
    }

    /// <summary>A mine's colour: red for the blast, blue for the slowing one (the slot and the mine in space).</summary>
    public static Color MineColor(AmmoType type) =>
        AmmoCatalog.Get(type).SlowPercent > 0 ? new Color(0.45f, 0.75f, 1f) : new Color(1f, 0.45f, 0.35f);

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
