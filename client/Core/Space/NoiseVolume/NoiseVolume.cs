using System;
using System.Threading.Tasks;
using Godot;

namespace SpaceMMO.Client.Space;

/// <summary>
/// The noise every planet, moon and nebula is drawn from: one small volume that repeats in all directions, so a
/// shader can read it at any point of a sphere without seams or pinched poles. Red and green are two smooth noises
/// (-1 .. 1), blue is the distance to the nearest of scattered points and alpha how much farther the second nearest is
/// (craters and cracks). Made once, from code, on first use.
/// </summary>
public static class NoiseVolume
{
    private const int Size = 64;
    /// <summary>Noise cells along each side; the volume repeats after this many.</summary>
    private const int Cells = 8;

    private static ImageTexture3D? _texture;

    public static ImageTexture3D Texture => _texture ??= Create();

    private static ImageTexture3D Create()
    {
        var slices = new Image[Size];
        Parallel.For(0, Size, z =>
        {
            var data = new Half[Size * Size * 4];
            for (var y = 0; y < Size; y++)
            for (var x = 0; x < Size; x++)
            {
                var (px, py, pz) = ((float)x * Cells / Size, (float)y * Cells / Size, (float)z * Cells / Size);
                var (nearest, second) = Points(px, py, pz);
                var at = (y * Size + x) * 4;
                data[at] = (Half)Smooth(px, py, pz, 1);
                data[at + 1] = (Half)Smooth(px, py, pz, 2);
                data[at + 2] = (Half)nearest;
                data[at + 3] = (Half)(second - nearest);
            }
            var bytes = new byte[data.Length * 2];
            Buffer.BlockCopy(Array.ConvertAll(data, BitConverter.HalfToUInt16Bits), 0, bytes, 0, bytes.Length);
            slices[z] = Image.CreateFromData(Size, Size, false, Image.Format.Rgbah, bytes);
        });
        var texture = new ImageTexture3D();
        texture.Create(Image.Format.Rgbah, Size, Size, Size, false, new Godot.Collections.Array<Image>(slices));
        return texture;
    }

    /// <summary>Gradient noise, about -1 .. 1.</summary>
    private static float Smooth(float x, float y, float z, int seed)
    {
        var (cx, cy, cz) = ((int)x, (int)y, (int)z);
        var (fx, fy, fz) = (x - cx, y - cy, z - cz);
        var (u, v, w) = (Fade(fx), Fade(fy), Fade(fz));
        float Corner(int dx, int dy, int dz)
        {
            var hash = Hash(cx + dx, cy + dy, cz + dz, seed);
            var (a, b, c) = (fx - dx, fy - dy, fz - dz);
            return (hash % 12) switch // the twelve edges of a cube
            {
                0 => a + b, 1 => a - b, 2 => -a + b, 3 => -a - b,
                4 => a + c, 5 => a - c, 6 => -a + c, 7 => -a - c,
                8 => b + c, 9 => b - c, 10 => -b + c, _ => -b - c,
            };
        }
        var near = Mathf.Lerp(Mathf.Lerp(Corner(0, 0, 0), Corner(1, 0, 0), u), Mathf.Lerp(Corner(0, 1, 0), Corner(1, 1, 0), u), v);
        var far = Mathf.Lerp(Mathf.Lerp(Corner(0, 0, 1), Corner(1, 0, 1), u), Mathf.Lerp(Corner(0, 1, 1), Corner(1, 1, 1), u), v);
        return Mathf.Lerp(near, far, w);
    }

    /// <summary>Distances to the nearest and second nearest of the points, one in every cell.</summary>
    private static (float Nearest, float Second) Points(float x, float y, float z)
    {
        var (cx, cy, cz) = ((int)x, (int)y, (int)z);
        var (nearest, second) = (9f, 9f);
        for (var k = cz - 1; k <= cz + 1; k++)
        for (var j = cy - 1; j <= cy + 1; j++)
        for (var i = cx - 1; i <= cx + 1; i++)
        {
            var hash = Hash(i, j, k, 3);
            var (dx, dy, dz) = (i + (hash & 1023) / 1023f - x, j + (hash >> 10 & 1023) / 1023f - y, k + (hash >> 20 & 1023) / 1023f - z);
            var distance = dx * dx + dy * dy + dz * dz;
            if (distance < nearest) (nearest, second) = (distance, nearest);
            else if (distance < second) second = distance;
        }
        return (MathF.Sqrt(nearest), MathF.Sqrt(second));
    }

    private static float Fade(float t) => t * t * t * (t * (t * 6f - 15f) + 10f);

    private static uint Hash(int x, int y, int z, int seed)
    {
        var hash = (uint)(x & Cells - 1) * 73856093u ^ (uint)(y & Cells - 1) * 19349663u ^ (uint)(z & Cells - 1) * 83492791u ^ (uint)seed * 2654435761u;
        hash = (hash ^ hash >> 15) * 2246822519u;
        hash = (hash ^ hash >> 13) * 3266489917u;
        return hash ^ hash >> 16;
    }
}
