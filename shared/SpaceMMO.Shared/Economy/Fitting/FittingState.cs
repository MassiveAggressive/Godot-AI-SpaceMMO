namespace SpaceMMO.Shared.Economy;

/// <summary>
/// A ship's power grid and CPU (<see cref="Power"/>, <see cref="Cpu"/>), what its online items use of them
/// (<see cref="PowerUsed"/>, <see cref="CpuUsed"/>), what all its fitted items the pilot may use would need
/// (<see cref="PowerFitted"/>, <see cref="CpuFitted"/>) and the ids of the online items (<see cref="Fitting"/>).
/// </summary>
public sealed record FittingState(
    int Power, int Cpu, int PowerUsed, int CpuUsed, int PowerFitted, int CpuFitted, IReadOnlySet<int> Online)
{
    public bool IsOnline(OwnedItem item) => Online.Contains(item.Id);

    /// <summary>Whether some fitted item is offline for want of power or CPU.</summary>
    public bool AnyOffline => PowerFitted > PowerUsed || CpuFitted > CpuUsed;
}
