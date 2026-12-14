using System.Collections.Generic;
using System.Linq;
using Godot;
using SpaceMMO.Shared.Economy;

namespace SpaceMMO.Client.UI;

/// <summary>
/// Something a slot of the <see cref="QuickBar"/> can hold: the laser ammunition types, the rockets and the drone
/// formations. <see cref="Id"/> is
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

    /// <summary>Every action, by category in palette order.</summary>
    public static readonly IReadOnlyList<QuickAction> All =
        AmmoCatalog.Lasers.Select(AmmoAction).Concat(AmmoCatalog.Rockets.Select(RocketAction))
            .Concat(FormationCatalog.All.Select(FormationAction)).ToList();

    public static IReadOnlyList<QuickCategory> Categories { get; } =
        [QuickCategory.LaserAmmo, QuickCategory.Rockets, QuickCategory.Formations];

    public static QuickAction? Find(string id) => All.FirstOrDefault(a => a.Id == id);

    public static IEnumerable<QuickAction> In(QuickCategory category) => All.Where(a => a.Category == category);

    public static string CategoryName(QuickCategory category) => category switch
    {
        QuickCategory.LaserAmmo => "Lazer cephanesi",
        QuickCategory.Rockets => "Roketler",
        QuickCategory.Formations => "Dron formasyonları",
        _ => category.ToString(),
    };

    public static string CategoryIcon(QuickCategory category) => category switch
    {
        QuickCategory.LaserAmmo => "Ammo",
        QuickCategory.Rockets => "Rocket",
        QuickCategory.Formations => "Drone",
        _ => "Ammo",
    };

    /// <summary>The bar a pilot starts with: the ammunition types in the first slots.</summary>
    public static string[] DefaultBar(int slots)
    {
        var ammo = All.Where(a => a.Ammo is not null).ToList();
        var bar = new string[slots];
        for (var i = 0; i < slots; i++) bar[i] = i < ammo.Count ? ammo[i].Id : "";
        return bar;
    }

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
            $"{rocket.Name} ({rocket.Damage} hasar; roketatarlar bunu atar)", "Rocket", tint, rocket.Key, type);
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
