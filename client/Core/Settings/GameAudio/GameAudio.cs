using Godot;

namespace SpaceMMO.Client.Settings;

/// <summary>
/// The game's sound volumes: the master bus and the music and effects buses under it (made here if the project has
/// none). Volumes are 0..1, kept in <see cref="ClientSettings"/>; muting silences the master bus.
/// </summary>
public static class GameAudio
{
    public const string Master = "Master";
    public const string Music = "Music";
    public const string Effects = "Effects";

    public static readonly string[] Buses = [Master, Music, Effects];

    /// <summary>Makes the buses and applies the saved volumes. Called once at start.</summary>
    public static void ApplySaved()
    {
        foreach (var bus in Buses)
        {
            if (AudioServer.GetBusIndex(bus) >= 0) continue;
            AudioServer.AddBus();
            var index = AudioServer.BusCount - 1;
            AudioServer.SetBusName(index, bus);
            AudioServer.SetBusSend(index, Master);
        }
        foreach (var bus in Buses) Apply(bus);
        AudioServer.SetBusMute(AudioServer.GetBusIndex(Master), ClientSettings.Muted);
    }

    public static float Volume(string bus) => ClientSettings.Volume(bus);

    public static void SetVolume(string bus, float volume)
    {
        ClientSettings.SetVolume(bus, Mathf.Clamp(volume, 0f, 1f));
        Apply(bus);
    }

    public static bool Muted
    {
        get => ClientSettings.Muted;
        set
        {
            ClientSettings.Muted = value;
            AudioServer.SetBusMute(AudioServer.GetBusIndex(Master), value);
        }
    }

    private static void Apply(string bus)
    {
        var index = AudioServer.GetBusIndex(bus);
        if (index < 0) return;
        var volume = ClientSettings.Volume(bus);
        AudioServer.SetBusVolumeDb(index, volume <= 0.001f ? -80f : Mathf.LinearToDb(volume));
    }
}
