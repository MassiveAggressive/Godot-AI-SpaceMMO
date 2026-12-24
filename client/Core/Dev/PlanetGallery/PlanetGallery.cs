using System.Linq;
using Godot;
using SpaceMMO.Client.Space;
using SpaceMMO.Shared.World;

namespace SpaceMMO.Client.Dev;

/// <summary>
/// Photographs planets and moons one at a time, filling the picture, without ships or windows: saves
/// <c>&lt;map&gt;.png</c> for each map in <c>--maps=101,1011</c> (all that have a look if left out) in the folder given
/// with <c>--out=</c>, then quits.
/// </summary>
[GlobalClass]
public partial class PlanetGallery : Node3D
{
    [Export] public SpaceSky Sky { get; set; } = null!;
    [Export] public Camera3D Camera { get; set; } = null!;

    public override async void _Ready()
    {
        var args = OS.GetCmdlineUserArgs();
        string? Value(string name) => args.FirstOrDefault(arg => arg.StartsWith(name + "="))?[(name.Length + 1)..];
        var folder = Value("--out") ?? "user://planets";
        DirAccess.MakeDirRecursiveAbsolute(folder);
        var wanted = Value("--maps")?.Split(',').Select(int.Parse).ToHashSet();
        foreach (var map in MapCatalog.All.Where(map => wanted?.Contains(map.Id) ?? PlanetLook.Of(map.Id) is not null))
        {
            if (PlanetLook.Of(map.Id) is not { } look) continue;
            Camera.Fov = look.AngularRadius * (look.Ring is null ? 2.5f : 3.6f);
            Camera.RotationDegrees = new Vector3(-SpaceSky.Depression, 0f, 0f);
            Sky.Position = -WorldCoords.ToGodot(map.Center);
            Sky.Show(map);
            // The maps are painted in the first frame and seen in the next.
            for (var frame = 0; frame < 3; frame++) await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            GetViewport().GetTexture().GetImage().SavePng($"{folder}/{map.Name}.png");
            GD.Print($"[Gallery] {map.Name}");
        }
        GetTree().Quit();
    }
}
