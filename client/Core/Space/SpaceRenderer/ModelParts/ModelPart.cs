using Godot;

namespace SpaceMMO.Client.Space;

/// <summary>One mesh of an imported model: where it sits in the model and the material it was given, if any.</summary>
public readonly record struct ModelPart(Mesh Mesh, Transform3D Local, Material? Material);
