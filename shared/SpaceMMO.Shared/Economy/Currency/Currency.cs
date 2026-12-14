namespace SpaceMMO.Shared.Economy;

/// <summary>
/// What a price is paid in. Credits come from every kill and sale; Eter only from NPCs on maps of tier 5 and
/// beyond, and buys the special equipment. Values are part of the protocol.
/// </summary>
public enum Currency : byte
{
    Credits = 0,
    Eter = 1,
}
