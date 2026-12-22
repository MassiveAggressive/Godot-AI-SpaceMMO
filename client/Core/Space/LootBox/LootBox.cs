using Godot;
using SpaceMMO.Shared.Economy;
using GameVector = System.Numerics.Vector2;

namespace SpaceMMO.Client.Space;

/// <summary>
/// A box of materials an NPC left behind for the player (only the killer sees it). It turns and bobs so it stands
/// out; clicking it sends the ship right onto it, where the server lets the player collect it. Built in code: a glowing cube in a faint halo,
/// drawn in two batches shared by all boxes (<see cref="SpaceRenderer"/>).
/// <para>
/// An ore crystal (<see cref="Ore"/> set) is picked up the same way, by anyone: a tall crystal in its
/// material's colour (<c>MaterialsWindow.ColorOf</c>) instead of the cube.
/// </para>
/// <para>
/// An asteroid (<see cref="Rock"/>) is not picked up but mined from a distance (<see cref="MiningBeam"/>): a slowly
/// tumbling rock in its material's colour, shrinking as it is mined.
/// </para>
/// </summary>
[GlobalClass]
public partial class LootBox : Node3D
{
    private const float Size = 1.6f;
    private static readonly Color BoxColor = new(0.35f, 1f, 0.7f);
    private static Mesh? _box;
    private static Mesh? _halo;
    private static Mesh? _crystal;
    private static Mesh? _rock;
    private static StandardMaterial3D? _rockMaterial;
    private static StandardMaterial3D? _crystalMaterial;
    private static StandardMaterial3D? _crystalHaloMaterial;
    private static StandardMaterial3D? _boxMaterial;
    private static StandardMaterial3D? _haloMaterial;

    private InstanceBatch? _cube;
    private InstanceBatch? _glow;
    private float _phase;

    /// <summary>
    /// How far below the ships' plane collectables are shown: the ship goes to the exact point and seems to take the
    /// box from below it.
    /// </summary>
    public const float Depth = 9f;

    public int LootId { get; set; }
    /// <summary>The ore crystal's id (0: a loot box).</summary>
    public int OreId { get; set; }
    /// <summary>What the crystal is (only with <see cref="OreId"/>).</summary>
    public MaterialType Ore { get; set; }
    /// <summary>How many units the crystal holds: a bigger one is drawn bigger and takes longer to gather.</summary>
    public int OreAmount { get; set; } = 1;

    /// <summary>An asteroid, for mining tools.</summary>
    public bool Rock { get; set; }

    /// <summary>The radius (m) it is drawn with and clicked in, if it is an asteroid.</summary>
    public float RockRadius => 1.6f + 0.17f * Mathf.Sqrt(OreAmount);

    /// <summary>Where it lies, in game coordinates.</summary>
    public GameVector GamePosition { get; set; }

    /// <summary>The box or crystal the player's ship was sent to collect (null: none).</summary>
    public static LootBox? Claimed { get; private set; }

    /// <summary>
    /// How far the gathering of the claimed box has come (0..1) while the ship sits on it, or −1. Only a picture of
    /// the server's wait (<see cref="MaterialCatalog.LootGatherMs"/>, <see cref="MaterialCatalog.GatherMs"/>): the
    /// server takes it when its own timer runs out.
    /// </summary>
    public float GatherProgress { get; private set; } = -1f;

    /// <summary>How long the server makes the ship wait on it.</summary>
    public int GatherMs => OreId != 0 ? MaterialCatalog.GatherMs(OreAmount) : MaterialCatalog.LootGatherMs;

    /// <summary>Within this of it the ship gathers (the server's <c>Map.LootPickupRange</c>).</summary>
    private const float PickupRange = 1.5f;
    private double _gathered;

    /// <summary>The player sent the ship to collect this box.</summary>
    public static void Claim(LootBox box)
    {
        if (Claimed is { } old && old != box) old.GatherProgress = -1f;
        if (Claimed != box) box._gathered = 0;
        Claimed = box;
    }

    public override void _ExitTree()
    {
        if (Claimed == this) Claimed = null;
    }

    /// <summary>Follows the player's ship onto the claimed box; another destination gives the claim up.</summary>
    private void TrackGathering(double delta)
    {
        ShipView? me = null;
        foreach (var ship in ShipView.Live)
            if (ship.IsPlayer) { me = ship; break; }
        if (me is null || GameVector.Distance(me.Destination, GamePosition) > 0.5f)
        {
            Claimed = null;
            GatherProgress = -1f;
            return;
        }
        if (GameVector.Distance(me.GamePosition, GamePosition) > PickupRange)
        {
            _gathered = 0;
            GatherProgress = -1f;
            return;
        }
        _gathered += delta;
        GatherProgress = Mathf.Min(1f, (float)(_gathered * 1000.0 / GatherMs));
    }

    public override void _Ready()
    {
        _box ??= new BoxMesh { Size = Vector3.One * Size };
        _halo ??= new SphereMesh { Radius = Size * 1.3f, Height = Size * 2.6f, RadialSegments = 16, Rings = 8 };
        _boxMaterial ??= new StandardMaterial3D
        {
            AlbedoColor = BoxColor,
            Metallic = 0.4f,
            Roughness = 0.3f,
            EmissionEnabled = true,
            Emission = BoxColor,
            EmissionEnergyMultiplier = 1.4f,
        };
        _haloMaterial ??= new StandardMaterial3D
        {
            AlbedoColor = BoxColor with { A = 0.12f },
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            CullMode = BaseMaterial3D.CullModeEnum.Front,
        };
        if (Rock)
        {
            _rock ??= BuildRock();
            _rockMaterial ??= new StandardMaterial3D { VertexColorUseAsAlbedo = true, VertexColorIsSrgb = true, Roughness = 0.9f };
            _cube = SpaceRenderer.Current?.Batch(_rock, _rockMaterial);
        }
        else if (OreId != 0)
        {
            _crystal ??= new PrismMesh { Size = new Vector3(1.1f, 2.6f, 1.1f) };
            _crystalMaterial ??= new StandardMaterial3D
            {
                VertexColorUseAsAlbedo = true,
                Metallic = 0.2f,
                Roughness = 0.15f,
                EmissionEnabled = true,
                Emission = new Color(0.5f, 0.5f, 0.6f),
                EmissionEnergyMultiplier = 1.2f,
            };
            _crystalHaloMaterial ??= new StandardMaterial3D
            {
                VertexColorUseAsAlbedo = true,
                AlbedoColor = Colors.White with { A = 0.12f },
                Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                CullMode = BaseMaterial3D.CullModeEnum.Front,
            };
            _cube = SpaceRenderer.Current?.Batch(_crystal, _crystalMaterial);
            _glow = SpaceRenderer.Current?.Batch(_halo, _crystalHaloMaterial);
        }
        else
        {
            _cube = SpaceRenderer.Current?.Batch(_box, _boxMaterial);
            _glow = SpaceRenderer.Current?.Batch(_halo, _haloMaterial);
        }
        _phase = GD.Randf() * Mathf.Tau;
    }

    /// <summary>A lumpy ball of radius 1 with flat faces.</summary>
    private static Mesh BuildRock()
    {
        var noise = new FastNoiseLite { Seed = 5, Frequency = 0.9f };
        var points = new SphereMesh { Radius = 1f, Height = 2f, RadialSegments = 12, Rings = 6 }.GetFaces();
        var tool = new SurfaceTool();
        tool.Begin(Mesh.PrimitiveType.Triangles);
        tool.SetSmoothGroup(uint.MaxValue); // flat
        foreach (var point in points) tool.AddVertex(point * (0.95f + 0.45f * noise.GetNoise3Dv(point)));
        tool.GenerateNormals();
        return tool.Commit();
    }

    public override void _Process(double delta)
    {
        _phase += (float)delta;
        if (Claimed == this) TrackGathering(delta);
        var at = GlobalTransform;
        if (Rock)
        {
            var tumble = Basis.FromEuler(new Vector3(_phase * 0.11f, _phase * 0.17f, OreId));
            _cube?.Add(at * new Transform3D(tumble.Scaled(Vector3.One * RockRadius), Vector3.Zero), UI.MaterialsWindow.ColorOf(Ore));
            return;
        }
        if (OreId != 0)
        {
            // Upright, turning slowly; its colour comes from the ore.
            var color = UI.MaterialsWindow.ColorOf(Ore);
            // Bigger the more units it holds (1: 0.75, 10: 1.65).
            var size = 0.65f + 0.1f * Mathf.Clamp(OreAmount, 1, 10);
            var crystal = new Transform3D(Basis.FromEuler(new Vector3(0f, _phase * 0.6f, 0f)).Scaled(Vector3.One * size),
                new Vector3(0f, Mathf.Sin(_phase * 1.5f) * 0.15f, 0f));
            _cube?.Add(at * crystal, color);
            _glow?.Add(at * new Transform3D(Basis.Identity.Scaled(Vector3.One * size), Vector3.Zero), color); // the halo material keeps it faint
            return;
        }
        var cube = new Transform3D(Basis.FromEuler(new Vector3(0.6f, _phase * 1.4f, 0.3f)),
            new Vector3(0f, Mathf.Sin(_phase * 2f) * 0.25f, 0f));
        _cube?.Add(at * cube);
        _glow?.Add(at);
    }
}
