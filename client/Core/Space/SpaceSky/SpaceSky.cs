using System.Linq;
using Godot;
using SpaceMMO.Client.Net;
using SpaceMMO.Shared.Protocol;
using SpaceMMO.Shared.World;

namespace SpaceMMO.Client.Space;

/// <summary>
/// What lies far below the ships of the current map (the camera never sees the horizon, so the sky is down there):
/// its planet with its moons, or its moon with the planet behind it, and a nebula and stars that never move. The
/// system's own star is not shown: it shines from behind the camera, on the ships and the planets alike. Purely visual. Bodies stand at real places, about twice the map's width away, so they drift slowly as
/// the ship crosses the map. Also tints the scene's sun with the star's light.
/// </summary>
[GlobalClass]
public partial class SpaceSky : Node3D
{
    /// <summary>How far below the horizon the map's planet or moon stands, seen from the map's centre, in degrees: in
    /// view from anywhere on the map at every zoom.</summary>
    public const float Depression = 40f;
    /// <summary>Share of the star's colour in the light on the ships: their own colours must stay recognisable.</summary>
    private const float SunTint = 0.4f;
    private const int StarCount = 3200;
    private static readonly Vector2I NebulaSize = new(2048, 1280);
    /// <summary>Nothing here is culled by its place: the shaders move it.</summary>
    private static readonly Aabb Everywhere = new(Vector3.One * -100_000f, Vector3.One * 200_000f);

    [Export] public DirectionalLight3D? Sun { get; set; }
    [Export] public Shader PlanetShader { get; set; } = null!;
    [Export] public Shader NebulaShader { get; set; } = null!;
    [Export] public Shader BackdropShader { get; set; } = null!;
    [Export] public Shader FarStarsShader { get; set; } = null!;
    /// <summary>Follows the map the server puts the player on; off in the FPS test, which calls <see cref="Show"/>.</summary>
    [Export] public bool FollowPlayer { get; set; } = true;
    /// <summary>Only the map's own planet or moon, without the others around it (the planet gallery).</summary>
    [Export] public bool Alone { get; set; }

    private Color _plainSun;
    private int _shown;

    public override void _Ready()
    {
        if (Sun is not null) _plainSun = Sun.LightColor;
        if (!FollowPlayer) return;
        NetworkClient.Instance.Joined += OnJoined;
        Show(NetworkClient.Instance.CurrentMap ?? MapCatalog.Default);
    }

    public override void _ExitTree()
    {
        if (FollowPlayer) NetworkClient.Instance.Joined -= OnJoined;
    }

    private void OnJoined(WelcomePacket welcome) => Show(NetworkClient.Instance.CurrentMap ?? MapCatalog.Default);

    /// <summary>Shows a map's sky; null shows plain space.</summary>
    public void Show(MapDefinition? map)
    {
        if (_shown == (map?.Id ?? 0)) return;
        _shown = map?.Id ?? 0;
        foreach (var child in GetChildren()) child.QueueFree();
        if (Sun is not null) Sun.LightColor = _plainSun;
        if (map is null || PlanetLook.Of(map.Id) is not { } look) return;

        var system = StarSystemCatalog.Of(map.Id);
        var star = StarLook.Of(system);
        if (Sun is not null) Sun.LightColor = _plainSun.Lerp(star.Light, SunTint);
        AddBackdrop(star, map.Planet ?? map.Id);
        AddFarStars(map.Planet ?? map.Id);

        // Seen from the map's centre: degrees right of straight ahead and below the horizon, and the size in degrees.
        if (Alone)
        {
            AddBody(map, look, star, 0f, Depression, look.AngularRadius, distance: 2f);
            return;
        }
        if (map.Planet is { } planet)
        {
            AddBody(map, look, star, -9f, Depression, look.AngularRadius, distance: 2f);
            if (PlanetLook.Of(planet) is { } parent) AddBody(map, parent, star, 14f, 27f, parent.AngularRadius * 0.5f, distance: 3f);
            return;
        }
        AddBody(map, look, star, -9f, Depression, look.AngularRadius, distance: 2f);
        var moons = MapCatalog.All.Where(other => other.Planet == map.Id).Select(moon => PlanetLook.Of(moon.Id)).OfType<PlanetLook>().ToList();
        (float Right, float Down, float Radius, float Distance)[] places = [(10f, 32f, 1.9f, 1.8f), (-27f, 47f, 1.3f, 2.3f), (5f, 53f, 1.1f, 2.2f)];
        foreach (var (moon, place) in moons.Zip(places)) AddBody(map, moon, star, place.Right, place.Down, place.Radius, place.Distance);
    }

    /// <summary>A place seen from the map's centre in this direction, this many map widths away.</summary>
    private static Vector3 At(MapDefinition map, float right, float down, float distance) =>
        WorldCoords.ToGodot(map.Center) + Direction(right, down) * distance * map.Width;

    /// <summary>The camera looks along -Z.</summary>
    private static Vector3 Direction(float right, float down)
    {
        var (r, d) = (Mathf.DegToRad(right), Mathf.DegToRad(down));
        return new Vector3(Mathf.Sin(r) * Mathf.Cos(d), -Mathf.Sin(d), -Mathf.Cos(r) * Mathf.Cos(d));
    }

    private void AddBody(MapDefinition map, PlanetLook look, StarLook star, float right, float down, float radius, float distance)
    {
        // Lit from the same side as the ships, a little more from the side: straight from behind the camera a planet
        // would have no night at all and look flat.
        var toCamera = -Direction(right, down);
        var side = Vector3.Up.Cross(toCamera).Normalized();
        var material = new ShaderMaterial { Shader = PlanetShader, RenderPriority = -10 };
        // At least a texel to each of the screen's real pixels where the body faces the camera.
        var pixels = GetWindow().Size.Y / (GetViewport().GetCamera3D()?.Fov ?? 50f) * radius * Mathf.Tau;
        PlanetMaps.Paint(this, look, material, Mathf.Clamp(Mathf.NearestPo2((int)pixels), 256, 4096));
        material.SetShaderParameter("kind", (int)look.Kind);
        // A giant's bands are seen from the side, a little tilted, not from above its pole.
        if (look.Kind == PlanetKind.GasGiant || look.Ring is not null)
            material.SetShaderParameter("axis", (toCamera.Cross(side) + side * look.Tilt.X + toCamera * look.Tilt.Y).Normalized());
        else material.SetShaderParameter("axis", new Vector3(look.Tilt.X, 0.9f, look.Tilt.Y).Normalized());
        material.SetShaderParameter("air", look.Air.A);
        material.SetShaderParameter("air_color", look.Air with { A = 1f });
        material.SetShaderParameter("sun_direction", ((Sun?.GlobalBasis.Z ?? toCamera) + side * 0.5f).Normalized());
        material.SetShaderParameter("sun_color", star.Light);
        if (look.Kind == PlanetKind.Crystal) material.SetShaderParameter("light_color", look.Accent);
        if (look.Ring is { } ring)
        {
            material.SetShaderParameter("ring", ring.A);
            material.SetShaderParameter("ring_in", look.RingEdges.X);
            material.SetShaderParameter("ring_out", look.RingEdges.Y);
            material.SetShaderParameter("ring_seed", look.Seed);
            material.SetShaderParameter("ring_color", ring with { A = 1f });
            material.SetShaderParameter("margin", 2.4f);
        }
        AddDisc(material, At(map, right, down, distance), radius, distance * map.Width);
    }

    private void AddDisc(ShaderMaterial material, Vector3 place, float angularRadius, float distance)
    {
        material.SetShaderParameter("radius", Mathf.Sin(Mathf.DegToRad(angularRadius)) * distance);
        AddMesh(new MeshInstance3D { Mesh = new QuadMesh(), MaterialOverride = material, Position = place });
    }

    private void AddBackdrop(StarLook star, int planet)
    {
        var paint = new ShaderMaterial { Shader = NebulaShader };
        paint.SetShaderParameter("color_a", star.Nebula);
        paint.SetShaderParameter("color_b", star.NebulaAccent);
        paint.SetShaderParameter("seed", planet * 0.137f % 1f);
        var canvas = new SubViewport
        {
            Size = NebulaSize, Disable3D = true, UseHdr2D = true, // 16 bits a channel: dark gradients without bands
            RenderTargetUpdateMode = SubViewport.UpdateMode.Once,
        };
        canvas.AddChild(new ColorRect { Size = NebulaSize, Material = paint });
        AddChild(canvas);

        var material = new ShaderMaterial { Shader = BackdropShader, RenderPriority = -20 };
        material.SetShaderParameter("nebula", canvas.GetTexture());
        var ahead = Direction(0f, Depression);
        // Wide enough for an ultrawide screen at every tilt of the camera.
        AddMesh(new MeshInstance3D
        {
            Mesh = new QuadMesh { Size = new Vector2(3.2f, 2f), CenterOffset = Vector3.Forward },
            MaterialOverride = material,
            Basis = Basis.LookingAt(ahead, Vector3.Up),
        });
    }

    private void AddFarStars(int planet)
    {
        var random = new RandomNumberGenerator { Seed = (ulong)planet };
        var stars = new MultiMesh
        {
            TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseCustomData = true,
            Mesh = new QuadMesh(), InstanceCount = StarCount,
        };
        for (var i = 0; i < StarCount; i++)
        {
            stars.SetInstanceTransform(i, new Transform3D(Basis.Identity, Direction(random.RandfRange(-62f, 62f), random.RandfRange(2f, 78f))));
            // Few bright ones among many faint, some warm and some cold.
            var bright = Mathf.Pow(random.Randf(), 6f);
            var color = new Color(1f, 0.82f, 0.62f).Lerp(new Color(0.68f, 0.82f, 1f), random.Randf()) * (0.10f + 0.8f * bright);
            stars.SetInstanceCustomData(i, new Color(color.R, color.G, color.B, 1.5f + 2.2f * bright));
        }
        AddMesh(new MultiMeshInstance3D { Multimesh = stars, MaterialOverride = new ShaderMaterial { Shader = FarStarsShader, RenderPriority = -19 } });
    }

    private void AddMesh(GeometryInstance3D mesh)
    {
        mesh.CustomAabb = Everywhere;
        mesh.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
        AddChild(mesh);
    }
}
