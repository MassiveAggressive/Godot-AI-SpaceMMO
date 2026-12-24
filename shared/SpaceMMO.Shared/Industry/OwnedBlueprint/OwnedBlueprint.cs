namespace SpaceMMO.Shared.Industry;

/// <summary>A blueprint the pilot has. An original: it is never used up. One job at a time is built with it.</summary>
public sealed class OwnedBlueprint
{
    public int Id { get; set; }
    public Product Product { get; set; }
}
