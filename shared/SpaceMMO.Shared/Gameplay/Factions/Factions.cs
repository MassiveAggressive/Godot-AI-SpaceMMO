namespace SpaceMMO.Shared.Gameplay;

/// <summary>Display data of the factions. Each has a home map (<c>World.MapCatalog.HomeOf</c>).</summary>
public static class Factions
{
    public static readonly IReadOnlyList<Faction> All = [Faction.Helion, Faction.Vanta, Faction.Kestrel];

    public static bool IsValid(Faction faction) => faction is Faction.Helion or Faction.Vanta or Faction.Kestrel;

    public static string Name(Faction faction) => faction switch
    {
        Faction.Helion => "Helion Konsorsiyumu",
        Faction.Vanta => "Vanta Birliği",
        Faction.Kestrel => "Kestrel Cumhuriyeti",
        _ => "?",
    };

    public static string Description(Faction faction) => faction switch
    {
        Faction.Helion => "Yıldız enerjisiyle zenginleşmiş tüccar aileleri. Düzen, ticaret ve güçlü kalkanlar.",
        Faction.Vanta => "Karanlık kuşakta doğmuş kaçakçılar ve paralı askerler. Hız ve sürpriz saldırı.",
        Faction.Kestrel => "Göçmen filolardan kurulmuş özgür bir cumhuriyet. Keşif ve dayanıklı gemiler.",
        _ => "",
    };
}
