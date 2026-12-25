using System.Collections.Generic;
using Godot;

namespace SpaceMMO.Client.Space;

/// <summary>
/// Paints the surface of a planet or moon: its colours, its relief and, on some, its clouds. The graphics
/// card does it in a single frame when the map is entered (<c>PlanetMap.gdshaderinc</c>), so every planet has its own
/// surface without any files, and drawing it afterwards costs only a few texture reads.
/// </summary>
public static class PlanetMaps
{
    private static readonly Dictionary<(PlanetKind, int), Shader> Painters = [];

    /// <summary>The shader that paints one layer of one kind of body; see <c>PlanetMap.gdshaderinc</c>.</summary>
    private static Shader PainterOf(PlanetKind kind, int layer)
    {
        if (Painters.TryGetValue((kind, layer), out var painter)) return painter;
        return Painters[(kind, layer)] = new Shader
        {
            Code = $"""
                shader_type canvas_item;
                render_mode unshaded, blend_disabled;
                #define KIND {(int)kind}
                #define LAYER {layer}
                #include "res://Core/Space/PlanetMaps/PlanetMap.gdshaderinc"
                """,
        };
    }

    /// <summary>Paints the maps of a body and gives them to the material that draws it. The canvases stay under
    /// <paramref name="owner"/> for as long as they are shown.</summary>
    /// <param name="width">Texels around the equator.</param>
    public static void Paint(Node owner, PlanetLook look, ShaderMaterial material, int width)
    {
        material.SetShaderParameter("colors", Paint(owner, look, 0, width));
        material.SetShaderParameter("relief", Paint(owner, look, 1, width));
        if (look.Kind is PlanetKind.Earthlike or PlanetKind.City) material.SetShaderParameter("clouds", Paint(owner, look, 2, width));
    }

    private static ViewportTexture Paint(Node owner, PlanetLook look, int layer, int width)
    {
        var paint = new ShaderMaterial { Shader = PainterOf(look.Kind, layer) };
        paint.SetShaderParameter("seed", look.Seed);
        paint.SetShaderParameter("low_color", look.Low);
        paint.SetShaderParameter("high_color", look.High);
        paint.SetShaderParameter("accent_color", look.Accent);
        paint.SetShaderParameter("amount", look.Amount);
        paint.SetShaderParameter("chance", look.Chance);
        paint.SetShaderParameter("chance_b", look.ChanceB);
        paint.SetShaderParameter("texel", Mathf.Tau / width);
        var size = new Vector2I(width, width / 2);
        var canvas = new SubViewport
        {
            Size = size, Disable3D = true, TransparentBg = true, RenderTargetUpdateMode = SubViewport.UpdateMode.Once,
        };
        canvas.AddChild(new ColorRect { Size = size, Material = paint });
        owner.AddChild(canvas);
        return canvas.GetTexture();
    }
}
