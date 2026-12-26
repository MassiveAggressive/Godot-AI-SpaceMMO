using System;
using System.Collections.Generic;
using Godot;
using SpaceMMO.Shared.Gameplay;

namespace SpaceMMO.Client.Space;

/// <summary>
/// How a destroyed pilot's ship looks: burnt plates and beams torn apart, drifting slowly round what is left of its body, some
/// edges still glowing. As big as the ship was; its id picks how it is broken. Built in code from two shapes and drawn in
/// batches (<see cref="SpaceRenderer"/>).
/// </summary>
public sealed class WreckLook
{
    private const int Pieces = 11;
    private const int Embers = 5;

    private static Mesh? _plate;
    private static Mesh? _wedge;
    private static StandardMaterial3D? _burnt;
    private static StandardMaterial3D? _ember;

    /// <summary>A piece: where it is, how it is turned, how large it is and how fast it tumbles (rad/s).</summary>
    private readonly record struct Piece(Vector3 At, Vector3 Turn, Vector3 Size, float Spin);

    private readonly List<Piece> _plates = [];
    private readonly List<Piece> _wedges = [];
    private readonly List<Piece> _embers = [];
    private readonly InstanceBatch? _plateBatch;
    private readonly InstanceBatch? _wedgeBatch;
    private readonly InstanceBatch? _emberBatch;

    /// <summary>How far the pieces reach (m).</summary>
    public float Radius { get; }

    public WreckLook(ShipType ship, int id)
    {
        Radius = 3.6f * ShipView.ScaleFor(ship);
        _plate ??= new BoxMesh { Size = Vector3.One };
        _wedge ??= new PrismMesh { Size = Vector3.One, LeftToRight = 0.2f };
        _burnt ??= new StandardMaterial3D { AlbedoColor = new Color(0.3f, 0.29f, 0.3f), Metallic = 0.55f, Roughness = 0.6f };
        _ember ??= new StandardMaterial3D
        {
            AlbedoColor = new Color(0.25f, 0.08f, 0.03f), EmissionEnabled = true, Emission = new Color(1f, 0.38f, 0.08f), EmissionEnergyMultiplier = 1.6f,
        };
        _plateBatch = SpaceRenderer.Current?.Batch(_plate, _burnt);
        _wedgeBatch = SpaceRenderer.Current?.Batch(_wedge, _burnt);
        _emberBatch = SpaceRenderer.Current?.Batch(_plate, _ember);

        var random = new Random(id);
        float Roll(float from, float to) => from + (to - from) * random.NextSingle();
        Vector3 Turned() => new(Roll(0f, Mathf.Tau), Roll(0f, Mathf.Tau), Roll(0f, Mathf.Tau));
        // The body, broken in two, the pieces round it getting smaller outward.
        _wedges.Add(new Piece(new Vector3(-0.18f, 0f, -0.22f), new Vector3(1.45f, Roll(-0.4f, 0.1f), 0.25f), new Vector3(0.62f, 0.75f, 0.22f), 0.03f));
        _plates.Add(new Piece(new Vector3(0.2f, -0.05f, 0.34f), new Vector3(0.2f, Roll(0.2f, 0.7f), -0.3f), new Vector3(0.5f, 0.2f, 0.55f), -0.04f));
        for (var i = 0; i < Pieces; i++)
        {
            var reach = Roll(0.35f, 0.95f);
            var angle = Mathf.Tau * (i + Roll(0f, 0.7f)) / Pieces;
            var at = new Vector3(Mathf.Cos(angle) * reach, Roll(-0.2f, 0.2f), Mathf.Sin(angle) * reach);
            var size = Roll(0.14f, 0.34f) * (1.25f - reach * 0.7f);
            var piece = new Piece(at, Turned(), new Vector3(size * Roll(0.7f, 1.8f), size * Roll(0.08f, 0.3f), size), Roll(-0.35f, 0.35f));
            (i % 3 == 0 ? _wedges : _plates).Add(piece);
        }
        for (var i = 0; i < Embers; i++)
            _embers.Add(new Piece(new Vector3(Roll(-0.35f, 0.35f), Roll(-0.02f, 0.12f), Roll(-0.4f, 0.5f)), Turned(),
                new Vector3(Roll(0.1f, 0.3f), 0.03f, 0.04f), 0.03f));
    }

    /// <summary>Adds its pieces to this frame, <paramref name="time"/> seconds into its drift.</summary>
    public void Draw(in Transform3D at, float time)
    {
        var whole = at * new Transform3D(Basis.FromEuler(new Vector3(0f, time * 0.05f, 0f)).Scaled(Vector3.One * Radius), Vector3.Zero);
        Add(_plateBatch, _plates, whole, time);
        Add(_wedgeBatch, _wedges, whole, time);
        Add(_emberBatch, _embers, whole, time);
    }

    private static void Add(InstanceBatch? batch, List<Piece> pieces, in Transform3D whole, float time)
    {
        if (batch is null) return;
        foreach (var piece in pieces)
        {
            var turn = Basis.FromEuler(piece.Turn + new Vector3(0f, piece.Spin * time, piece.Spin * time * 0.6f));
            batch.Add(whole * new Transform3D(turn * Basis.FromScale(piece.Size), piece.At));
        }
    }
}
