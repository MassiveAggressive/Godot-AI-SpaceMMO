using System.Collections.Generic;
using Godot;

namespace SpaceMMO.Client.Space;

/// <summary>
/// Draws the many look-alike things in space (ships, drones, lasers, rockets, explosions, loot) in a few draw calls:
/// one <see cref="InstanceBatch"/> per mesh and material. The game objects keep their logic as nodes but no longer
/// draw themselves: each frame they <see cref="InstanceBatch.Add"/> their transforms to their batches, and just
/// before the frame is drawn (<see cref="RenderingServer.FramePreDraw"/>, after the camera has moved) every batch
/// keeps what is in view and goes to the GPU. One per space scene (<see cref="Current"/>); without one nothing of
/// this is drawn.
/// </summary>
[GlobalClass]
public partial class SpaceRenderer : Node3D
{
    /// <summary>The renderer of the space scene that is running, or null.</summary>
    public static SpaceRenderer? Current { get; private set; }

    private readonly Dictionary<(Mesh, Material?), InstanceBatch> _batches = new();
    private readonly List<InstanceBatch> _list = [];
    private readonly Plane[] _frustum = new Plane[6];

    public override void _EnterTree()
    {
        Current = this;
        RenderingServer.FramePreDraw += Flush;
    }

    public override void _ExitTree()
    {
        RenderingServer.FramePreDraw -= Flush;
        if (Current == this) Current = null;
    }

    /// <summary>The batch for this mesh and material (the mesh's own materials when null), made on first use.</summary>
    public InstanceBatch Batch(Mesh mesh, Material? material = null)
    {
        if (_batches.TryGetValue((mesh, material), out var batch)) return batch;
        batch = new InstanceBatch(this, mesh, material);
        _batches[(mesh, material)] = batch;
        _list.Add(batch);
        return batch;
    }

    private void Flush()
    {
        if (GetViewport()?.GetCamera3D() is not { } camera)
        {
            foreach (var batch in _list) batch.Clear();
            return;
        }
        var planes = camera.GetFrustum();
        // Godot's frustum planes face outward; check rather than assume (a point ahead of the camera is inside).
        var ahead = camera.GlobalPosition - camera.GlobalBasis.Z * (camera.Near + 1f);
        for (var i = 0; i < 6; i++)
        {
            var plane = planes[i];
            _frustum[i] = plane.DistanceTo(ahead) > 0f ? -plane : plane;
        }
        foreach (var batch in _list) batch.Flush(_frustum);
    }
}
