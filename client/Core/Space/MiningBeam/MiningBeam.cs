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
    /// <summary>Where on the ore the beam points this cycle, from its middle and in shares of its radius.</summary>
    private Vector3 _spot;
    /// <summary>How far from the middle it points at most (the stones are uneven: farther out it could miss them)...</summary>
    private const float SpotReach = 0.55f;
    /// <summary>...and how far from the last cycle's place at least, so that the change shows.</summary>
    private const float SpotStep = 0.35f;
    private InstanceBatch? _batch;

    /// <summary>A new cycle starts: the beam settles on another place of the ore, at random.</summary>
    public void Renew(LootBox rock, int cycleMs)
    {
        Rock = rock;
        _cycle = Mathf.Max(0.1f, cycleMs / 1000f);
        _elapsed = 0f;
        _spot = NewSpot();
    }

    /// <summary>A place on a disc through the ore's middle that faces the ship, so the beam meets the side it is seen from.</summary>
    private Vector3 NewSpot()
    {
        var way = Rock.GlobalPosition - Ship.GlobalPosition;
        if (way.LengthSquared() < 0.01f) return Vector3.Zero;
        var facing = Basis.LookingAt(way.Normalized(), Mathf.Abs(way.Normalized().Y) > 0.99f ? Vector3.Right : Vector3.Up);
        Vector3 spot;
        do
        {
            var angle = GD.Randf() * Mathf.Tau;
            var reach = SpotReach * Mathf.Sqrt(GD.Randf());
            spot = (facing.X * Mathf.Cos(angle) + facing.Y * Mathf.Sin(angle)) * reach;
        } while (spot.DistanceTo(_spot) < SpotStep);
        return spot;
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
        // It flickers a little but stays on its place for the whole cycle.
        var width = Width * (0.8f + 0.3f * Mathf.Sin(_phase * 23f));
        var end = Rock.GlobalPosition + _spot * Rock.OreRadius;
        var basis = Basis.LookingAt((end - from).Normalized(), Vector3.Up);
        _batch?.Add(new Transform3D(basis.ScaledLocal(new Vector3(width, width, from.DistanceTo(end))), (from + end) / 2f),
            UI.MaterialsWindow.ColorOf(Rock.Ore).Lerp(Colors.White, 0.25f));
    }
}
