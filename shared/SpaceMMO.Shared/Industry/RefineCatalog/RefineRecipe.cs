using SpaceMMO.Shared.Economy;

namespace SpaceMMO.Shared.Industry;

/// <summary>A part's name and the units of each material in one of it, if nothing were wasted.</summary>
public sealed record RefineRecipe(string Name, params (MaterialType Material, int Units)[] Inputs);
