using Godot;
using SpaceMMO.Shared.World;

namespace SpaceMMO.Client.Space;

/// <summary>
/// A station's trade post, where materials are sold (<see cref="MapDefinition.IsAtTradePost"/>): an amber hexagonal
/// platform with a crate on it at <see cref="WorldConfig.TradePostPosition"/>, a glowing ring round it and, on the
/// ground, a faint ring as wide as <see cref="WorldConfig.TradePostRange"/>. Built in code as a child of the
/// <see cref="Station"/>; like the station it lies below the ships' plane, its top about 3 m under it, so ships fly
/// over it.
/// </summary>
[GlobalClass]
public partial class TradePost : Node3D
{
    public static readonly Color Amber = new(1f, 0.72f, 0.3f);
    /// <summary>How far below the ships' plane its base is.</summary>
    private const float Depth = 7f;

    public override void _Ready()
    {
        var offset = WorldConfig.TradePostPosition - WorldConfig.StationPosition;
        Position = new Vector3(offset.X, Station.Depth - Depth, offset.Y); // the station sits at -Station.Depth

        var hull = new StandardMaterial3D
        {
            AlbedoColor = new Color(0.5f, 0.45f, 0.38f),
            Metallic = 0.6f,
            Roughness = 0.4f,
            EmissionEnabled = true,
            Emission = Amber,
            EmissionEnergyMultiplier = 0.15f,
        };
        var glow = new StandardMaterial3D { ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, AlbedoColor = Amber };
        var zone = new StandardMaterial3D
        {
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            AlbedoColor = Amber with { A = 0.3f },
        };

        Add(new CylinderMesh { TopRadius = 4.5f, BottomRadius = 5.5f, Height = 1.2f, RadialSegments = 6, Material = hull }, 0.6f);
        Add(new BoxMesh { Size = new Vector3(2.4f, 2.2f, 2.4f), Material = hull }, 2.3f);
        Add(new TorusMesh { InnerRadius = 5.9f, OuterRadius = 6.5f, Rings = 36, Material = glow }, 0.8f);
        var range = Add(new TorusMesh
        {
            InnerRadius = WorldConfig.TradePostRange - 0.4f,
            OuterRadius = WorldConfig.TradePostRange + 0.4f,
            Rings = 72,
            RingSegments = 4,
            Material = zone,
        }, 0.05f);
        range.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;

        AddChild(new Label3D
        {
            Text = "Ticaret Noktası",
            Position = new Vector3(0f, 2f, -10f), // beyond the platform, so it is not over the ship on it
            PixelSize = 0.04f,
            Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
            NoDepthTest = true,
            Modulate = Amber,
            OutlineModulate = new Color(0f, 0f, 0f, 0.8f),
            FontSize = 44,
            OutlineSize = 12,
        });
    }

    private MeshInstance3D Add(Mesh mesh, float height)
    {
        var part = new MeshInstance3D { Mesh = mesh, Position = new Vector3(0f, height, 0f) };
        AddChild(part);
        return part;
    }
}
