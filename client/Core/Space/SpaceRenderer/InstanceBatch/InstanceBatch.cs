using System;
using Godot;

namespace SpaceMMO.Client.Space;

/// <summary>
/// Everything drawn with one mesh and one material, drawn in a single draw call through a <see cref="MultiMesh"/>.
/// Immediate mode: whoever shows something calls <see cref="Add"/> every frame it should be seen (from
/// <c>_Process</c>); <see cref="SpaceRenderer"/> calls <see cref="Flush"/> once per frame, just before drawing, which
/// keeps only the instances inside the camera's view and sends them to the GPU in one buffer. Godot culls a
/// MultiMesh only as a whole, so the culling happens here, per instance.
/// <para>
/// One float array serves both: <see cref="Add"/> writes each instance straight into it in the GPU's layout, and
/// <see cref="Flush"/> packs the visible ones to its front in place before sending it.
/// </para>
/// </summary>
public sealed class InstanceBatch
{
    /// <summary>Floats per instance in the GPU buffer: a 3×4 transform (row by row) and a color.</summary>
    private const int Stride = 16;

    private readonly MultiMesh _multiMesh;
    private readonly Vector3 _boundsCenter;
    private readonly float _boundsRadius;
    private float[] _buffer = new float[64 * Stride];
    /// <summary>Instances added this frame.</summary>
    private int _count;
    /// <summary>The instance count the GPU side has room for (always the buffer's length / <see cref="Stride"/>).</summary>
    private int _allocated;
    private int _shown = -1;

    /// <param name="parent">The node the batch draws under (its own transform should be the identity).</param>
    public InstanceBatch(Node3D parent, Mesh mesh, Material? material)
    {
        _multiMesh = new MultiMesh
        {
            TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
            UseColors = true,
            Mesh = mesh,
            // Culled per instance in Flush: never let Godot cull (or measure) the whole batch.
            CustomAabb = new Aabb(new Vector3(-1e6f, -1e6f, -1e6f), new Vector3(2e6f, 2e6f, 2e6f)),
        };
        parent.AddChild(new MultiMeshInstance3D
        {
            Name = $"Batch_{mesh.ResourceName}{mesh.GetInstanceId()}",
            Multimesh = _multiMesh,
            MaterialOverride = material,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        });
        var aabb = mesh.GetAabb();
        _boundsCenter = aabb.GetCenter();
        _boundsRadius = aabb.Size.Length() / 2f;
    }

    /// <summary>Draws one instance this frame. The color multiplies the material's (when it uses vertex colors).</summary>
    public void Add(in Transform3D transform, in Color color)
    {
        var at = _count * Stride;
        if (at == _buffer.Length) Array.Resize(ref _buffer, _buffer.Length * 2);
        var buffer = _buffer;
        ref readonly var b = ref transform.Basis;
        ref readonly var o = ref transform.Origin;
        buffer[at] = b.Column0.X;
        buffer[at + 1] = b.Column1.X;
        buffer[at + 2] = b.Column2.X;
        buffer[at + 3] = o.X;
        buffer[at + 4] = b.Column0.Y;
        buffer[at + 5] = b.Column1.Y;
        buffer[at + 6] = b.Column2.Y;
        buffer[at + 7] = o.Y;
        buffer[at + 8] = b.Column0.Z;
        buffer[at + 9] = b.Column1.Z;
        buffer[at + 10] = b.Column2.Z;
        buffer[at + 11] = o.Z;
        buffer[at + 12] = color.R;
        buffer[at + 13] = color.G;
        buffer[at + 14] = color.B;
        buffer[at + 15] = color.A;
        _count++;
    }

    public void Add(in Transform3D transform) => Add(transform, Colors.White);

    /// <summary>
    /// Sends this frame's instances that are in view (<paramref name="frustum"/>, planes facing out) to the GPU and
    /// starts the next frame empty.
    /// </summary>
    public void Flush(ReadOnlySpan<Plane> frustum)
    {
        var buffer = _buffer;
        var shown = 0;
        for (var i = 0; i < _count; i++)
        {
            var from = i * Stride;
            if (!InView(buffer, from, frustum)) continue;
            if (shown != i) Array.Copy(buffer, from, buffer, shown * Stride, Stride);
            shown++;
        }
        _count = 0;
        if (shown == 0 && _shown == 0) return;
        if (buffer.Length / Stride != _allocated)
        {
            _allocated = buffer.Length / Stride;
            _multiMesh.InstanceCount = _allocated; // also resets the visible count
            _shown = -1;
        }
        if (shown > 0) RenderingServer.MultimeshSetBuffer(_multiMesh.GetRid(), buffer);
        if (shown != _shown) _multiMesh.VisibleInstanceCount = shown;
        _shown = shown;
    }

    /// <summary>Drops this frame's instances and shows none (no camera to cull with).</summary>
    public void Clear()
    {
        _count = 0;
        if (_shown == 0) return;
        _multiMesh.VisibleInstanceCount = 0;
        _shown = 0;
    }

    /// <summary>Whether the mesh's bounding sphere, placed by the instance's transform, touches the view.</summary>
    private bool InView(float[] t, int at, ReadOnlySpan<Plane> frustum)
    {
        var c = _boundsCenter;
        var center = new Vector3(
            t[at] * c.X + t[at + 1] * c.Y + t[at + 2] * c.Z + t[at + 3],
            t[at + 4] * c.X + t[at + 5] * c.Y + t[at + 6] * c.Z + t[at + 7],
            t[at + 8] * c.X + t[at + 9] * c.Y + t[at + 10] * c.Z + t[at + 11]);
        // The largest scale among the basis columns (column j is t[at + j], t[at + 4 + j], t[at + 8 + j]).
        var scale = 0f;
        for (var j = 0; j < 3; j++)
        {
            var x = t[at + j];
            var y = t[at + 4 + j];
            var z = t[at + 8 + j];
            scale = Mathf.Max(scale, x * x + y * y + z * z);
        }
        var radius = _boundsRadius * Mathf.Sqrt(scale);
        foreach (var plane in frustum)
            if (plane.Normal.Dot(center) - plane.D > radius) return false;
        return true;
    }
}
