using System.Collections.Generic;
using SpaceMMO.Shared.Economy;

namespace SpaceMMO.Client.UI;

/// <summary>What a drag of <see cref="ItemCell"/>s carries: the things (<see cref="ItemCell.Key"/>), whether they are on a ship, and if not where they are kept, and whether they are only of a fitting tried out.</summary>
public readonly record struct CellDrag(IReadOnlyList<int> Keys, bool Fitted, Place From, bool Trial);
