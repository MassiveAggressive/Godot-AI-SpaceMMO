using System.Collections.Generic;
using Godot;

namespace SpaceMMO.Client.Space;

/// <summary>
/// The meshes an imported model (.glb scene) is made of, for drawing it in batches (<see cref="InstanceBatch"/>)
/// instead of instancing the scene: each mesh with its place relative to the model's root, and the muzzles of the
/// weapons on it. Worked out once per model.
/// </summary>
public static class ModelParts
{
    /// <summary>A weapon model's muzzle is an empty node of this name ("Cikis_001"... where a file holds several).</summary>
    private const string MuzzleName = "Cikis";

    private static readonly Dictionary<PackedScene, (ModelPart[] Parts, Vector3[] Muzzles)> Cache = new();

    public static ModelPart[] Of(PackedScene scene) => Read(scene).Parts;

    /// <summary>Where the weapons on the model fire from, relative to its root; empty when it carries none.</summary>
    public static Vector3[] MuzzlesOf(PackedScene scene) => Read(scene).Muzzles;

    private static (ModelPart[] Parts, Vector3[] Muzzles) Read(PackedScene scene)
    {
        if (Cache.TryGetValue(scene, out var model)) return model;
        var root = scene.Instantiate<Node3D>();
        var parts = new List<ModelPart>();
        var muzzles = new List<Vector3>();
        Collect(root, Transform3D.Identity, parts, muzzles, isRoot: true);
        root.Free();
        return Cache[scene] = (parts.ToArray(), muzzles.ToArray());
    }

    private static void Collect(Node node, Transform3D parent, List<ModelPart> parts, List<Vector3> muzzles, bool isRoot)
    {
        var transform = parent;
        if (node is Node3D spatial)
        {
            if (!spatial.Visible) return;
            if (!isRoot) transform = parent * spatial.Transform; // the root's own place is where the model is put
            if (spatial.Name.ToString().StartsWith(MuzzleName, System.StringComparison.Ordinal)) muzzles.Add(transform.Origin);
        }
        if (node is MeshInstance3D { Mesh: { } mesh } instance)
            parts.Add(new ModelPart(mesh, transform, instance.MaterialOverride ?? instance.GetSurfaceOverrideMaterial(0)));
        foreach (var child in node.GetChildren()) Collect(child, transform, parts, muzzles, isRoot: false);
    }
}
