using System;
using System.Collections.Generic;
using Godot;
using SpaceMMO.Shared.Economy;

namespace SpaceMMO.Client.Space;

/// <summary>
/// How ore looks: a clump of broken stones with what it holds showing in it. A metal runs through the stone in shiny
/// veins and stands out of it in nuggets, each metal in its own stone (gold in pale quartz, copper with green patina,
/// rusty iron…); a crystal grows in clusters out of the gaps between the stones. Everything is built in code: a few shapes
/// shared by all kinds of ore (<see cref="Shapes"/>), and the stones' surface from noise (<c>OreStone.gdshader</c>). Drawn
/// in batches (<see cref="SpaceRenderer"/>), one per shape and part.
/// </summary>
public sealed class OreLook
{
    /// <summary>Different clumps; an ore's id picks its own.</summary>
    private const int Shapes = 3;

    /// <summary>Farther from the camera than this many times its radius it is drawn with fewer triangles.</summary>
    private const float FarAt = 10f;

    private static readonly Dictionary<MaterialType, OreLook> Looks = [];
    private static readonly OreShape?[] Built = new OreShape?[Shapes];
    private static Shader? _stoneShader;
    private static Shader? _crystalShader;
    private static Shader? _metalShader;

    private readonly Material _stone;
    private readonly Material _inside;
    private readonly bool _crystals;

    /// <summary>What a material's ore looks like (made on first use).</summary>
    public static OreLook Of(MaterialType type)
    {
        if (!Looks.TryGetValue(type, out var look)) Looks[type] = look = new OreLook(type);
        return look;
    }

    private OreLook(MaterialType type)
    {
        var color = UI.MaterialsWindow.ColorOf(type);
        _crystals = MaterialCatalog.Get(type).Pirate;
        _stoneShader ??= GD.Load<Shader>("res://Core/Space/OreLook/OreStone.gdshader");
        var (light, dark, metal, veins, stain, stained) = type switch
        {
            MaterialType.Iron => (new Color(0.5f, 0.42f, 0.38f), new Color(0.2f, 0.16f, 0.15f), new Color(0.66f, 0.6f, 0.6f), 0.5f, new Color(0.52f, 0.2f, 0.08f), 0.9f),
            MaterialType.Copper => (new Color(0.5f, 0.45f, 0.4f), new Color(0.22f, 0.19f, 0.17f), new Color(1f, 0.47f, 0.2f), 0.6f, new Color(0.16f, 0.5f, 0.42f), 0.7f),
            MaterialType.Nickel => (new Color(0.46f, 0.49f, 0.42f), new Color(0.19f, 0.21f, 0.18f), new Color(0.82f, 0.86f, 0.68f), 0.55f, new Color(0.35f, 0.45f, 0.25f), 0.5f),
            MaterialType.Gold => (new Color(0.62f, 0.59f, 0.54f), new Color(0.28f, 0.26f, 0.25f), new Color(1f, 0.7f, 0.1f), 0.65f, new Color(0.42f, 0.3f, 0.16f), 0.45f),
            MaterialType.Platinum => (new Color(0.42f, 0.43f, 0.47f), new Color(0.16f, 0.17f, 0.2f), new Color(0.93f, 0.95f, 1f), 0.6f, new Color(0.2f, 0.22f, 0.28f), 0.4f),
            MaterialType.Rhodium => (new Color(0.36f, 0.33f, 0.4f), new Color(0.13f, 0.11f, 0.16f), new Color(1f, 0.68f, 0.86f), 0.6f, new Color(0.28f, 0.16f, 0.3f), 0.5f),
            _ => (new Color(0.54f, 0.52f, 0.52f), new Color(0.22f, 0.21f, 0.22f), color, _crystals ? 0f : 0.55f, color.Darkened(0.65f), _crystals ? 0.5f : 0f),
        };
        var stone = new ShaderMaterial { Shader = _stoneShader };
        stone.SetShaderParameter("stone_light", light);
        stone.SetShaderParameter("stone_dark", dark);
        stone.SetShaderParameter("metal", metal);
        stone.SetShaderParameter("veins", veins);
        stone.SetShaderParameter("stain", stain);
        stone.SetShaderParameter("stained", stained);
        _stone = stone;
        if (_crystals)
        {
            _crystalShader ??= GD.Load<Shader>("res://Core/Space/OreLook/OreCrystal.gdshader");
            var crystal = new ShaderMaterial { Shader = _crystalShader };
            crystal.SetShaderParameter("tint", color);
            _inside = crystal;
        }
        else
        {
            _metalShader ??= GD.Load<Shader>("res://Core/Space/OreLook/OreMetal.gdshader");
            var nuggets = new ShaderMaterial { Shader = _metalShader };
            nuggets.SetShaderParameter("metal", metal);
            _inside = nuggets;
        }
    }

    /// <summary>Draws one ore this frame; <paramref name="place"/>'s scale is its radius.</summary>
    /// <param name="id">Picks its shape and shade.</param>
    public void Draw(in Transform3D place, int id)
    {
        if (SpaceRenderer.Current is not { } renderer) return;
        var which = id % Shapes;
        var shape = Built[which] ??= OreShape.Build(which);
        var shade = 0.88f + 0.06f * (id * 7 % 5);
        var radius = place.Basis.X.Length();
        var far = renderer.GetViewport().GetCamera3D() is { } camera && camera.GlobalPosition.DistanceTo(place.Origin) > radius * FarAt;
        renderer.Batch(far ? shape.FarStones : shape.Stones, _stone).Add(place, new Color(shade, shade, shade));
        renderer.Batch(_crystals ? shape.Crystals : shape.Nuggets, _inside).Add(place);
    }
}
