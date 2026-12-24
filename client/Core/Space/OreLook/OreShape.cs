using System;
using System.Collections.Generic;
using Godot;

namespace SpaceMMO.Client.Space;

/// <summary>
/// One clump of stones of about radius 1 (<see cref="OreLook"/>): a boulder with smaller stones grown into its sides, and
/// the two things that can be in it, metal nuggets half sunk into the surface and clusters of crystals in the gaps. A
/// stone is a ball cut flat by random planes, so it has the broken faces and edges of real rock.
/// </summary>
public sealed class OreShape
{
    public required Mesh Stones { get; init; }
    /// <summary>The same stones with a quarter of the triangles, for when they are small on screen.</summary>
    public required Mesh FarStones { get; init; }
    public required Mesh Nuggets { get; init; }
    public required Mesh Crystals { get; init; }

    private readonly record struct Stone(Vector3 Center, float Size, Vector3[] Cuts, float[] Depths, float Bright);

    /// <summary>A place on the outside of the clump: how close it is to a gap between two stones (0 in it).</summary>
    private readonly record struct Spot(Vector3 At, Vector3 Normal, float ToGap);

    private const int NuggetCount = 44;
    private const int CrystalClusters = 15;

    public static OreShape Build(int seed)
    {
        var random = new Random(1000 + seed * 77);
        var stones = new List<Stone> { Cut(random, Vector3.Zero, 0.74f, 1f) };
        var around = 5 + seed % 2;
        for (var i = 0; i < around; i++)
        {
            // Spread round the boulder (a spiral over the ball), not at random, so no side stays bare.
            var y = 1f - 2f * (i + 0.5f) / around;
            var turn = i * 2.4f + (float)random.NextDouble() * 0.6f;
            var side = Mathf.Sqrt(1f - y * y);
            var way = new Vector3(side * Mathf.Cos(turn), y, side * Mathf.Sin(turn));
            stones.Add(Cut(random, way * Range(random, 0.5f, 0.66f), Range(random, 0.3f, 0.48f), Range(random, 0.8f, 1.15f)));
        }

        var spots = new List<Spot>();
        var mesh = StoneMesh(stones, 4, spots);
        return new OreShape { Stones = mesh, FarStones = StoneMesh(stones, 3), Nuggets = NuggetMesh(random, spots), Crystals = CrystalMesh(random, spots) };
    }

    private static float Range(Random random, float from, float to) => from + (float)random.NextDouble() * (to - from);

    private static Vector3 Direction(Random random)
    {
        var y = Range(random, -1f, 1f);
        var turn = Range(random, 0f, Mathf.Tau);
        var side = Mathf.Sqrt(1f - y * y);
        return new Vector3(side * Mathf.Cos(turn), y, side * Mathf.Sin(turn));
    }

    private static Stone Cut(Random random, Vector3 center, float size, float bright)
    {
        var cuts = new Vector3[13];
        var depths = new float[cuts.Length];
        for (var i = 0; i < cuts.Length; i++)
        {
            cuts[i] = Direction(random);
            depths[i] = Range(random, 0.66f, 0.86f);
        }
        return new Stone(center, size, cuts, depths, bright);
    }

    /// <summary>How far the stone reaches from its middle this way.</summary>
    private static float Reach(in Stone stone, Vector3 way, FastNoiseLite noise)
    {
        var reach = 1.05f;
        for (var i = 0; i < stone.Cuts.Length; i++)
        {
            var toward = way.Dot(stone.Cuts[i]);
            if (toward > 0.05f) reach = Mathf.Min(reach, stone.Depths[i] / toward);
        }
        // Uneven all over, and split along ragged edges.
        var at = way + stone.Center * 9f;
        var split = 1f - 2.5f * Mathf.Abs(noise.GetNoise3Dv(at * 3.1f));
        return stone.Size * (reach + 0.08f * noise.GetNoise3Dv(at * 1.7f) + 0.05f * split + 0.05f * noise.GetNoise3Dv(at * 6.5f));
    }

    /// <summary>All stones in one smooth-shaded mesh, darker where they meet; the outside vertices go to <paramref name="spots"/>.</summary>
    /// <param name="splits">How finely the boulder is cut (<see cref="Ball"/>); the smaller stones one step less.</param>
    private static ArrayMesh StoneMesh(List<Stone> stones, int splits, List<Spot>? spots = null)
    {
        using var noise = new FastNoiseLite { Seed = 5, Frequency = 1f };
        var tool = new SurfaceTool();
        tool.Begin(Mesh.PrimitiveType.Triangles);
        var first = 0;
        for (var s = 0; s < stones.Count; s++)
        {
            var stone = stones[s];
            var (ball, faces) = Ball(s == 0 ? splits : splits - 1);
            var points = new Vector3[ball.Count];
            var normals = new Vector3[ball.Count];
            for (var i = 0; i < points.Length; i++) points[i] = ball[i] * Reach(stone, ball[i], noise);
            foreach (var (a, b, c) in faces)
            {
                var normal = (points[c] - points[a]).Cross(points[b] - points[a]); // clockwise from outside
                normals[a] += normal;
                normals[b] += normal;
                normals[c] += normal;
            }
            for (var i = 0; i < points.Length; i++)
            {
                var normal = normals[i].Normalized();
                var at = stone.Center + points[i];
                var gap = float.MaxValue;
                for (var o = 0; o < stones.Count; o++)
                {
                    if (o == s) continue;
                    var from = at - stones[o].Center;
                    gap = Mathf.Min(gap, from.Length() - Reach(stones[o], from.Normalized(), noise));
                }
                if (gap > 0f) spots?.Add(new Spot(at, normal, gap));
                var open = Mathf.Lerp(0.35f, 1f, Mathf.SmoothStep(-0.02f, 0.2f, gap)) * stone.Bright;
                tool.SetColor(new Color(open, open, open));
                tool.SetNormal(normal);
                tool.AddVertex(at);
            }
            foreach (var (a, b, c) in faces)
            {
                tool.AddIndex(first + a);
                tool.AddIndex(first + b);
                tool.AddIndex(first + c);
            }
            first += points.Length;
        }
        return tool.Commit();
    }

    /// <summary>Lumps of metal half sunk into the stones, in loose groups of different sizes.</summary>
    private static ArrayMesh NuggetMesh(Random random, List<Spot> spots)
    {
        var tool = new SurfaceTool();
        tool.Begin(Mesh.PrimitiveType.Triangles);
        var (ball, faces) = Ball(1);
        var points = new Vector3[ball.Count];
        var home = spots[0];
        for (var n = 0; n < NuggetCount; n++)
        {
            if (n % 4 == 0) home = spots[random.Next(spots.Count)]; // the next group
            var spot = home;
            for (var tries = 0; tries < 60; tries++)
            {
                spot = spots[random.Next(spots.Count)];
                if (spot.At.DistanceTo(home.At) < 0.32f) break;
                spot = home;
            }
            var size = Range(random, 0.03f, 0.095f) * (n % 4 == 0 ? 1.25f : 0.85f);
            var basis = Upright(spot.Normal, Range(random, 0f, Mathf.Tau)).ScaledLocal(new Vector3(Range(random, 0.8f, 1.4f), 0.7f, 1f) * size);
            for (var i = 0; i < points.Length; i++) points[i] = spot.At + basis * (ball[i] * Range(random, 0.75f, 1.1f));
            foreach (var (a, b, c) in faces) Flat(tool, points[a], points[b], points[c], Colors.White, Colors.White, Colors.White);
        }
        return tool.Commit();
    }

    /// <summary>Clusters of six-sided pointed crystals, most of them out of the gaps between the stones.</summary>
    private static ArrayMesh CrystalMesh(Random random, List<Spot> spots)
    {
        var tool = new SurfaceTool();
        tool.Begin(Mesh.PrimitiveType.Triangles);
        var gaps = spots.FindAll(spot => spot.ToGap < 0.05f);
        var homes = new List<Vector3>();
        for (var cluster = 0; cluster < CrystalClusters; cluster++)
        {
            var from = cluster % 4 == 3 || gaps.Count == 0 ? spots : gaps;
            var home = from[random.Next(from.Count)];
            for (var tries = 0; tries < 40 && homes.Exists(other => other.DistanceTo(home.At) < 0.36f); tries++) home = from[random.Next(from.Count)];
            homes.Add(home.At);
            // Out of a gap they grow away from the clump's middle, whichever stone's side the spot is on.
            var outward = (home.Normal * 0.4f + home.At.Normalized()).Normalized();
            var count = random.Next(3, 8);
            var big = (cluster % 3) switch { 0 => 1.2f, 1 => 0.8f, _ => 0.5f };
            for (var i = 0; i < count; i++)
            {
                var way = i == 0 ? outward : (outward + Direction(random) * 0.6f).Normalized();
                var length = big * (i == 0 ? Range(random, 0.38f, 0.5f) : Range(random, 0.16f, 0.36f));
                var root = home.At + (Direction(random) * 0.07f) - way * 0.08f;
                Crystal(tool, root, Upright(way, Range(random, 0f, Mathf.Tau)), length, length * Range(random, 0.13f, 0.2f));
            }
        }
        return tool.Commit();
    }

    /// <summary>A six-sided column widening a little to its shoulder, then a point.</summary>
    private static void Crystal(SurfaceTool tool, Vector3 root, Basis basis, float length, float radius)
    {
        var tip = root + basis.Y * length;
        var shoulder = length * 0.72f;
        Color low = new(0f, 0f, 0f), high = new(0.7f, 0.7f, 0.7f), top = Colors.White;
        for (var i = 0; i < 6; i++)
        {
            Vector3 Corner(int at, float up, float wide)
            {
                var turn = at * Mathf.Tau / 6f;
                return root + basis * new Vector3(Mathf.Cos(turn) * wide, up, Mathf.Sin(turn) * wide);
            }
            var a = Corner(i, 0f, radius * 0.8f);
            var b = Corner(i + 1, 0f, radius * 0.8f);
            var c = Corner(i, shoulder, radius);
            var d = Corner(i + 1, shoulder, radius);
            Flat(tool, a, b, d, low, low, high);
            Flat(tool, a, d, c, low, high, high);
            Flat(tool, c, d, tip, high, high, top);
        }
    }

    /// <summary>A triangle with its own flat normal (clockwise from the side it is seen from).</summary>
    private static void Flat(SurfaceTool tool, Vector3 a, Vector3 b, Vector3 c, Color ca, Color cb, Color cc)
    {
        var normal = (c - a).Cross(b - a).Normalized();
        tool.SetNormal(normal);
        tool.SetColor(ca);
        tool.AddVertex(a);
        tool.SetColor(cb);
        tool.AddVertex(b);
        tool.SetColor(cc);
        tool.AddVertex(c);
    }

    /// <summary>A basis with Y along <paramref name="up"/>, turned round it.</summary>
    private static Basis Upright(Vector3 up, float turn)
    {
        var side = up.Cross(Mathf.Abs(up.Y) < 0.9f ? Vector3.Up : Vector3.Right).Normalized();
        return new Basis(side, up, side.Cross(up)).Rotated(up, turn);
    }

    /// <summary>A ball of radius 1 out of an icosahedron split <paramref name="splits"/> times: shared vertices, clockwise faces.</summary>
    private static (List<Vector3> Points, List<(int A, int B, int C)> Faces) Ball(int splits)
    {
        var t = (1f + Mathf.Sqrt(5f)) / 2f;
        List<Vector3> points =
        [
            new(-1, t, 0), new(1, t, 0), new(-1, -t, 0), new(1, -t, 0), new(0, -1, t), new(0, 1, t),
            new(0, -1, -t), new(0, 1, -t), new(t, 0, -1), new(t, 0, 1), new(-t, 0, -1), new(-t, 0, 1),
        ];
        for (var i = 0; i < points.Count; i++) points[i] = points[i].Normalized();
        List<(int A, int B, int C)> faces =
        [
            (0, 5, 11), (0, 1, 5), (0, 7, 1), (0, 10, 7), (0, 11, 10), (1, 9, 5), (5, 4, 11), (11, 2, 10), (10, 6, 7), (7, 8, 1),
            (3, 4, 9), (3, 2, 4), (3, 6, 2), (3, 8, 6), (3, 9, 8), (4, 5, 9), (2, 11, 4), (6, 10, 2), (8, 7, 6), (9, 1, 8),
        ];
        for (var split = 0; split < splits; split++)
        {
            var middles = new Dictionary<(int, int), int>();
            int Middle(int a, int b)
            {
                var key = a < b ? (a, b) : (b, a);
                if (middles.TryGetValue(key, out var known)) return known;
                points.Add(((points[a] + points[b]) / 2f).Normalized());
                return middles[key] = points.Count - 1;
            }
            var next = new List<(int, int, int)>(faces.Count * 4);
            foreach (var (a, b, c) in faces)
            {
                int ab = Middle(a, b), bc = Middle(b, c), ca = Middle(c, a);
                next.Add((a, ab, ca));
                next.Add((b, bc, ab));
                next.Add((c, ca, bc));
                next.Add((ab, bc, ca));
            }
            faces = next;
        }
        return (points, faces);
    }
}
