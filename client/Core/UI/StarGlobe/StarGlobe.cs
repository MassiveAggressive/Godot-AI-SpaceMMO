using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace SpaceMMO.Client.UI;

/// <summary>
/// The pictures the star chart (<see cref="StarSystemMap"/>) puts together its bodies from, all made in code: the soft
/// glow of stars and faraway planets, the globes of planets and moons seen up close, and the night that goes over a globe.
/// </summary>
public static class StarGlobe
{
    private const int GlobeSize = 256;
    private const int GlowSize = 128;

    private static readonly Dictionary<int, Texture2D> Globes = [];
    /// <summary>The globes being painted, on other threads.</summary>
    private static readonly Dictionary<int, Task<byte[]>> Painting = [];
    private static Texture2D? _glow;
    private static Texture2D? _night;

    /// <summary>A white spot that fades out towards the edge; tinted when drawn.</summary>
    public static Texture2D Glow => _glow ??= Paint(GlowSize, (x, y) =>
    {
        var far = Mathf.Sqrt(x * x + y * y);
        return Colors.White with { A = Mathf.Pow(Mathf.Max(0f, 1f - far), 2.4f) };
    });

    /// <summary>The unlit part of a globe whose light comes from the left (turned to its star when drawn), with the
    /// darker rim every globe has.</summary>
    public static Texture2D Night => _night ??= Paint(GlobeSize, (x, y) =>
    {
        var flat = x * x + y * y;
        var height = Mathf.Sqrt(Mathf.Max(0f, 1f - flat));
        var light = Mathf.Clamp(-x * 0.86f + height * 0.51f + 0.08f, 0f, 1f);
        return new Color(0.004f, 0.008f, 0.02f, (1f - Mathf.Pow(light, 0.75f)) * 0.96f * (flat <= 1f ? 1f : 0f)); // to the very edge, or a bright rim is left
    });

    /// <summary>The surface of a body, fully lit; null while it is still being painted, which begins the first time it
    /// is asked for and does not hold the game up.</summary>
    /// <param name="id">The map's id, for a star a negative number; also what makes its pattern its own.</param>
    public static Texture2D? Surface(int id, StarSurface kind, Color color)
    {
        if (Globes.TryGetValue(id, out var made)) return made;
        if (!Painting.ContainsKey(id)) Painting[id] = Task.Run(() => Pixels(GlobeSize, (x, y) =>
        {
            var flat = x * x + y * y;
            var z = Mathf.Sqrt(Mathf.Max(0f, 1f - flat));
            return Shade(kind, color, new Vector3(x, y, z), id * 7.31f) with { A = Edge(flat) };
        }));
        return null;
    }

    /// <summary>Takes in the globes that are painted by now; whether there were any.</summary>
    public static bool Collect()
    {
        if (Painting.Count == 0) return false;
        var ready = Painting.Where(pair => pair.Value.IsCompletedSuccessfully).ToList();
        foreach (var (id, pixels) in ready)
        {
            Globes[id] = Texture(GlobeSize, pixels.Result);
            Painting.Remove(id);
        }
        return ready.Count > 0;
    }

    private static Color Shade(StarSurface kind, Color color, Vector3 at, float seed)
    {
        var offset = new Vector3(seed % 97f, seed % 61f, seed % 43f);
        float Rough(float scale) => Cloudy(at * scale + offset);
        switch (kind)
        {
            case StarSurface.Earth:
            {
                var land = Smooth(0.5f, 0.56f, Rough(2.2f));
                var ground = color.Lerp(new Color("4d6b35").Lerp(new Color("9a8558"), Rough(5f)), land);
                var ice = Smooth(0.82f, 0.9f, Mathf.Abs(at.Y) + Rough(6f) * 0.1f);
                var clouds = Smooth(0.52f, 0.72f, Cloudy(new Vector3(at.X * 2.5f, at.Y * 5f, at.Z * 2.5f) + offset * 2f));
                return ground.Lerp(Colors.White, Mathf.Max(ice, clouds * 0.8f));
            }
            case StarSurface.Gas:
            {
                var bands = Cloudy(new Vector3(offset.X, at.Y * 6f + Rough(2.5f) * 0.9f, offset.Z));
                return color.Darkened(0.35f).Lerp(color.Lightened(0.45f), Smooth(0.3f, 0.7f, bands));
            }
            case StarSurface.Lava:
            {
                var crack = 1f - Smooth(0f, 0.07f, Mathf.Abs(Rough(2.6f) - 0.5f));
                return color.Darkened(0.78f).Lerp(color, Rough(5f) * 0.4f).Lerp(new Color("ffb04a"), crack);
            }
            case StarSurface.Ice:
            {
                var crack = 1f - Smooth(0f, 0.03f, Mathf.Abs(Rough(3f) - 0.5f));
                return color.Darkened(0.2f).Lerp(color.Lightened(0.5f), Rough(2.5f)).Lerp(color.Darkened(0.5f), crack * 0.6f);
            }
            case StarSurface.Star:
            {
                // Grains of light, a few dark spots, and dimmer towards the edge.
                var grains = color.Darkened(0.28f).Lerp(color.Lightened(0.55f), Smooth(0.3f, 0.7f, Rough(9f) * 0.6f + Rough(3f) * 0.4f));
                var spots = Smooth(0.68f, 0.76f, Rough(4.5f));
                return grains.Darkened(spots * 0.55f).Lerp(color.Darkened(0.35f), Mathf.Pow(1f - at.Z, 2.2f));
            }
            case StarSurface.City:
            {
                var lights = Smooth(0.6f, 0.72f, Rough(9f)) * Smooth(0.4f, 0.6f, Rough(2f));
                return color.Darkened(0.55f).Lerp(color, Rough(4f)).Lerp(new Color("ffd890"), lights);
            }
            default:
            {
                var ground = color.Darkened(0.45f).Lerp(color.Lightened(0.35f), Smooth(0.25f, 0.75f, Rough(3f)));
                return ground.Darkened(Smooth(0.56f, 0.66f, Rough(7f)) * 0.4f);
            }
        }
    }

    /// <summary>1 inside the disc, fading over its last pixels (<paramref name="flat"/> is the distance squared).</summary>
    private static float Edge(float flat) => Mathf.Clamp((1f - Mathf.Sqrt(flat)) * GlobeSize / 3f, 0f, 1f);

    /// <summary>A square picture from a function of the place in it, -1 to 1 both ways.</summary>
    private static ImageTexture Paint(int size, Func<float, float, Color> paint) => Texture(size, Pixels(size, paint));

    private static byte[] Pixels(int size, Func<float, float, Color> paint)
    {
        var pixels = new byte[size * size * 4];
        for (var y = 0; y < size; y++)
        for (var x = 0; x < size; x++)
        {
            var color = paint((x + 0.5f) / size * 2f - 1f, (y + 0.5f) / size * 2f - 1f);
            var at = (y * size + x) * 4;
            pixels[at] = (byte)color.R8;
            pixels[at + 1] = (byte)color.G8;
            pixels[at + 2] = (byte)color.B8;
            pixels[at + 3] = (byte)color.A8;
        }
        return pixels;
    }

    private static ImageTexture Texture(int size, byte[] pixels)
    {
        var image = Image.CreateFromData(size, size, false, Image.Format.Rgba8, pixels);
        image.GenerateMipmaps();
        return ImageTexture.CreateFromImage(image);
    }

    private static float Smooth(float from, float to, float value)
    {
        var way = Mathf.Clamp((value - from) / (to - from), 0f, 1f);
        return way * way * (3f - 2f * way);
    }

    /// <summary>Four layers of <see cref="Noise"/>, about 0 to 1 around 0.5.</summary>
    private static float Cloudy(Vector3 at)
    {
        var (sum, weight) = (0f, 0.5f);
        for (var i = 0; i < 4; i++)
        {
            sum += Noise(at) * weight;
            at = at * 2.03f + new Vector3(17.1f, 9.2f, 5.7f);
            weight *= 0.5f;
        }
        return sum / 0.9375f;
    }

    /// <summary>Random values at whole numbers, smoothly joined.</summary>
    private static float Noise(Vector3 at)
    {
        var (x, y, z) = (Mathf.FloorToInt(at.X), Mathf.FloorToInt(at.Y), Mathf.FloorToInt(at.Z));
        var (u, v, w) = (Smooth(0f, 1f, at.X - x), Smooth(0f, 1f, at.Y - y), Smooth(0f, 1f, at.Z - z));
        float Row(int dy, int dz) => Mathf.Lerp(Random(x, y + dy, z + dz), Random(x + 1, y + dy, z + dz), u);
        return Mathf.Lerp(Mathf.Lerp(Row(0, 0), Row(1, 0), v), Mathf.Lerp(Row(0, 1), Row(1, 1), v), w);
    }

    private static float Random(int x, int y, int z)
    {
        unchecked
        {
            var hash = (uint)(x * 374761393 + y * 668265263 + z * 1274126177);
            hash = (hash ^ (hash >> 13)) * 1274126177u;
            return ((hash ^ (hash >> 16)) & 0xffff) / 65535f;
        }
    }
}
