using Godot;

namespace SpaceMMO.Client.Space;

/// <summary>
/// Paints the surface of a planet or moon: its colours, its relief and, on an earthlike one, its clouds. The graphics
/// card does it in a single frame when the map is entered (<c>PlanetMap.gdshader</c>), so every planet has its own
/// surface without any files, and drawing it afterwards costs only a few texture reads.
/// </summary>
public static class PlanetMaps
{
    /// <summary>Paints the maps of a body and gives them to the material that draws it. The canvases stay under
    /// <paramref name="owner"/> for as long as they are shown.</summary>
    /// <param name="width">Texels around the equator.</param>
    public static void Paint(Node owner, Shader painter, PlanetLook look, ShaderMaterial material, int width)
    {
        material.SetShaderParameter("colors", Paint(owner, painter, look, 0, width));
        material.SetShaderParameter("relief", Paint(owner, painter, look, 1, width));
        if (look.Kind == PlanetKind.Earthlike) material.SetShaderParameter("clouds", Paint(owner, painter, look, 2, width));
    }

    private static ViewportTexture Paint(Node owner, Shader painter, PlanetLook look, int layer, int width)
    {
        var paint = new ShaderMaterial { Shader = painter };
        paint.SetShaderParameter("kind", (int)look.Kind);
        paint.SetShaderParameter("layer", layer);
        paint.SetShaderParameter("seed", look.Seed);
        paint.SetShaderParameter("low_color", look.Low);
        paint.SetShaderParameter("high_color", look.High);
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
