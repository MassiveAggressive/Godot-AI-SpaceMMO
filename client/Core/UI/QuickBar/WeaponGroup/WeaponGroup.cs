using System.Collections.Generic;
using System.Linq;
using SpaceMMO.Client.Settings;
using SpaceMMO.Shared.Economy;

namespace SpaceMMO.Client.UI;

/// <summary>
/// Weapons the player fires with one slot of the <see cref="QuickBar"/>. It holds either some weapons
/// (<see cref="ShipWeapons"/> keys) or everything of a kind, whatever is fitted (<see cref="Lasers"/>, <see cref="Launchers"/>,
/// <see cref="Everything"/>). Each pilot's groups are kept on this computer (<see cref="ClientSettings.WeaponGroups"/>).
/// </summary>
public sealed record WeaponGroup(int Id, string Content)
{
    public const string Lasers = "lasers";
    public const string Launchers = "launchers";
    public const string Everything = "all";

    /// <summary>Everything of a kind, whatever is fitted: its weapons are not chosen one by one.</summary>
    public bool IsKind => Content is Lasers or Launchers or Everything;

    public string ActionId => $"group:{Id}";

    /// <summary>The keys of its weapons; for one of a kind, of those on the ship now.</summary>
    public IReadOnlyList<string> Keys(ShipWeapons weapons) => Content switch
    {
        Lasers => weapons.All.Where(weapon => weapon.IsLaser).Select(weapon => weapon.Key).ToList(),
        Launchers => weapons.All.Where(weapon => weapon.IsLauncher).Select(weapon => weapon.Key).ToList(),
        Everything => weapons.All.Select(weapon => weapon.Key).ToList(),
        _ => Content.Split(','),
    };

    /// <summary>What is in it: "3 × LZ-1, 2 × RL-1".</summary>
    public string Describe() => Content switch
    {
        Lasers => "bütün lazerler",
        Launchers => "bütün roketatarlar",
        Everything => "bütün silahlar",
        _ => string.Join(", ", Content.Split(',')
            .GroupBy(key => ShipWeapons.Parse(key) is { } weapon ? ItemCatalog.Get(weapon.Type).Name : "dron lazerleri")
            .Select(model => model.Key == "dron lazerleri" ? model.Key : $"{model.Count()} × {model.Key}")),
    };

    public static List<WeaponGroup> Load(string pilot) =>
        ClientSettings.WeaponGroups(pilot).Select(text => text.Split('=', 2))
            .Where(parts => parts.Length == 2 && parts[1].Length > 0 && int.TryParse(parts[0], out _))
            .Select(parts => new WeaponGroup(int.Parse(parts[0]), parts[1])).ToList();

    public static void Save(string pilot, IEnumerable<WeaponGroup> groups) =>
        ClientSettings.SetWeaponGroups(pilot, groups.Select(group => $"{group.Id}={group.Content}").ToArray());
}
