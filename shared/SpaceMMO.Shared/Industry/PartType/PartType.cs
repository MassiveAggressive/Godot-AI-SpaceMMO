namespace SpaceMMO.Shared.Industry;

/// <summary>
/// The parts the refinery makes from raw materials; everything built is made of them. Values are part of the protocol,
/// and names are the keys of saved hangars: never renumber or rename one (the names players see are in
/// <see cref="RefineCatalog"/>).
/// </summary>
public enum PartType : byte
{
    HullPlate = 1,
    CableLoom = 2,
    PowerCell = 3,
    FocusLens = 4,
    ControlCircuit = 5,
    ReactorCore = 6,
}
