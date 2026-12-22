using Godot;

namespace SpaceMMO.Client.Space;

/// <summary>
/// The beam between a ship and the asteroid it mines, in the material's colour: lit for each cycle the server
/// announces (<see cref="Renew"/>) and gone when it stops, or when the ship or the asteroid is no longer seen. Only a
/// picture. Drawn in one batch with all other beams (<see cref="SpaceRenderer"/>).
/// </summary>
[GlobalClass]
public partial class MiningBeam : Node3D
{
    private static readonly BoxMesh BeamMesh = new() { Size = Vector3.One };
    private static readonly StandardMaterial3D BeamMaterial = new()
    {
        ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
        VertexColorUseAsAlbedo = true,
        VertexColorIsSrgb = true,
    };

    /// <summary>How long (s) it stays lit past the end of a cycle: the next one is announced a little late.</summary>
    private const float Patience = 1f;
    private const float Width = 0.28f;

    /// <summary>The player's own beam (null: the ship does not mine).</summary>
    public static MiningBeam? Own { get; private set; }

    public ShipView Ship { get; set; } = null!;
    public LootBox Rock { get; private set; } = null!;
    /// <summary>How far the cycle has come (0..1).</summary>
    public float Progress => Mathf.Clamp(_elapsed / _cycle, 0f, 1f);

    private float _cycle = 1f;
    private float _elapsed;
    private float _phase;
    private InstanceBatch? _batch;

    /// <summary>A new cycle starts.</summary>
    public void Renew(LootBox rock, int cycleMs)
    {
        Rock = rock;
        _cycle = Mathf.Max(0.1f, cycleMs / 1000f);
        _elapsed = 0f;
    }

    public override void _Ready()
    {
        _batch = SpaceRenderer.Current?.Batch(BeamMesh, BeamMaterial);
        if (Ship.IsPlayer) Own = this;
    }

    public override void _ExitTree()
    {
        if (Own == this) Own = null;
        LetGo();
    }

    /// <summary>Another's ship no longer faces the ore (the player's own does as long as it is told to mine).</summary>
    private void LetGo()
    {
        if (IsInstanceValid(Ship) && !Ship.IsPlayer) Ship.FaceOre = null;
    }

    public override void _Process(double delta)
    {
        _elapsed += (float)delta;
        _phase += (float)delta;
        if (_elapsed > _cycle + Patience || !IsInstanceValid(Ship) || !IsInstanceValid(Rock)
            || Ship.IsQueuedForDeletion() || Rock.IsQueuedForDeletion())
        {
            LetGo();
            if (Own == this) Own = null; // the overlay must not see the freed nodes
            QueueFree();
            return;
        }
        if (!Ship.IsPlayer) Ship.FaceOre = Rock.GamePosition;
        var from = Ship.GlobalPosition;
        var way = Rock.GlobalPosition - from;
        var length = way.Length();
        if (length < 0.1f) return;
        // It flickers a little, and works its way about on the rock.
        var width = Width * (0.8f + 0.3f * Mathf.Sin(_phase * 23f));
        var end = Rock.GlobalPosition + new Vector3(Mathf.Sin(_phase * 1.9f), 0f, Mathf.Cos(_phase * 2.7f)) * Rock.OreRadius * 0.4f;
        var basis = Basis.LookingAt((end - from).Normalized(), Vector3.Up);
        _batch?.Add(new Transform3D(basis.ScaledLocal(new Vector3(width, width, from.DistanceTo(end))), (from + end) / 2f),
            UI.MaterialsWindow.ColorOf(Rock.Ore).Lerp(Colors.White, 0.25f));
    }
}
