using System.Text.Json;
using SpaceMMO.Shared.Economy;

namespace SpaceMMO.ZoneServer;

/// <summary>
/// The hangar as stored in the <c>pilots.hangar</c> column. Credits are left out: they have their own column.
/// </summary>
public static class HangarJson
{
    private static readonly JsonSerializerOptions Options = new() { WriteIndented = false };

    public static string Write(HangarState state)
    {
        var credits = state.Credits;
        state.Credits = 0; // stored in pilots.credits
        try
        {
            return JsonSerializer.Serialize(state, Options);
        }
        finally
        {
            state.Credits = credits;
        }
    }

    /// <summary>The saved hangar with <paramref name="credits"/>, or a new pilot's starter kit if none was saved.</summary>
    public static HangarState Read(string? json, long credits)
    {
        var state = string.IsNullOrEmpty(json)
            ? HangarState.CreateStarter()
            : JsonSerializer.Deserialize<HangarState>(json, Options) ?? HangarState.CreateStarter();
        state.Credits = credits;
        if (state.Ships.Count == 0) state.Ships.Add(state.ActiveShip);
        state.Normalize(); // hangars saved by older versions
        return state;
    }
}
