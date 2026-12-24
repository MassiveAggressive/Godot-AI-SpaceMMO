namespace SpaceMMO.Shared.Industry;

/// <summary>What an <see cref="IndustryJob"/> does. Values are part of the protocol and of saved hangars: never renumber one.</summary>
public enum JobKind : byte
{
    Build = 0,
    /// <summary>Research of an original blueprint: fewer parts, or less time.</summary>
    ResearchMaterial = 1,
    ResearchTime = 2,
    /// <summary>Copies of an original blueprint.</summary>
    Copy = 3,
}
