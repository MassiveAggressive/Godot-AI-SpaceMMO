using System.Numerics;

namespace SpaceMMO.Shared.World;

/// <summary>
/// Values every map shares; the maps themselves are in <see cref="MapCatalog"/>. Ship values are in
/// <c>Gameplay.ShipCatalog</c>. Game units are meters; the game plane (x, y) is Godot's (x, 0, y).
/// </summary>
public static class WorldConfig
{
    /// <summary>A map's size unless its definition says otherwise (<see cref="MapDefinition.Width"/>; the shared maps are wider).</summary>
    public const float DefaultMapWidth = 2000f;
    public const float DefaultMapHeight = 1200f;

    /// <summary>How long a destroyed player waits before coming back at a station.</summary>
    public const int PlayerRespawnDelayMs = 5000;

    public const float SpawnRadius = 40f;

    /// <summary>
    /// Around a map's base station (<see cref="MapDefinition.StationPosition"/>), if it has one: shop and hangar work
    /// this close, which is also a safe zone (no firing in or out, aggressive NPCs leave players there alone).
    /// </summary>
    public const float StationRadius = 70f;

    /// <summary>
    /// Around a warp tower or a portal (<see cref="MapDefinition.Towers"/>, <see cref="MapDefinition.Portal"/>): a safe zone
    /// like the station's; the portal works this close.
    /// </summary>
    public const float ShelterRadius = 60f;
    /// <summary>A ship that has just come onto a map (through a portal, or any other way) may use a portal only this long (ms) later.</summary>
    public const int PortalCooldownMs = 5000;

    /// <summary>
    /// Ships may fly past the map's edges as far as they like, into the radiation zone: a player or a pet there takes <see cref="RadiationDamageShare"/>
    /// of its hull every <see cref="RadiationDamageEveryMs"/>, the first <see cref="RadiationGraceMs"/> after it went in
    /// (see <see cref="MapDefinition.Contains"/>).
    /// </summary>
    public const int RadiationGraceMs = 3000;
    public const int RadiationDamageEveryMs = 1000;
    public const float RadiationDamageShare = 0.05f;
}
