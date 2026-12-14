using System.Collections.Generic;
using Godot;

namespace SpaceMMO.Client.Space;

/// <summary>
/// The meshes an imported model (.glb scene) is made of, for drawing it in batches (<see cref="InstanceBatch"/>)
/// instead of instancing the scene: each mesh with its place relative to the model's root. Worked out once per model.
/// </summary>
public static class ModelParts
{
    private static readonly Dictionary<PackedScene, ModelPart[]> Cache = new();

    public static ModelPart[] Of(PackedScene scene)
    {
        if (Cache.TryGetValue(scene, out var parts)) return parts;
        var root = scene.Instantiate<Node3D>();
        var list = new List<ModelPart>();
        Collect(root, Transform3D.Identity, list, isRoot: true);
        root.Free();
        return Cache[scene] = list.ToArray();
    }

    private static void Collect(Node node, Transform3D parent, List<ModelPart> parts, bool isRoot)
    {
        var transform = parent;
        if (node is Node3D spatial)
        {
            if (!spatial.Visible) return;
            if (!isRoot) transform = parent * spatial.Transform; // the root's own place is where the model is put
        }
        if (node is MeshInstance3D { Mesh: { } mesh } instance)
            parts.Add(new ModelPart(mesh, transform, instance.MaterialOverride ?? instance.GetSurfaceOverrideMaterial(0)));
        foreach (var child in node.GetChildren()) Collect(child, transform, parts, isRoot: false);
    }
}
