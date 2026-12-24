using System.Numerics;
using SpaceMMO.Shared.World;

namespace SpaceMMO.ZoneServer;

/// <summary>
/// Buckets ships into square cells over the map so "who is near this point" looks at a few cells instead of every
/// ship. Positions are refreshed by <see cref="Place"/>; a ship moving between refreshes is still found because
/// queries widen the radius by <see cref="Slack"/>.
/// </summary>
public sealed class SpatialGrid
{
    /// <summary>Extra query distance covering movement since the last refresh.</summary>
    public const float Slack = 10f;

    private readonly float _cellSize;
    private readonly int _columns;
    private readonly int _rows;
    private readonly List<ShipEntity>[] _cells;
    private readonly Dictionary<ShipEntity, int> _cellOf = new();

    public SpatialGrid(float width = WorldConfig.DefaultMapWidth, float height = WorldConfig.DefaultMapHeight, float cellSize = 100f)
    {
        _cellSize = cellSize;
        _columns = (int)MathF.Ceiling(width / cellSize);
        _rows = (int)MathF.Ceiling(height / cellSize);
        _cells = new List<ShipEntity>[_columns * _rows];
        for (var i = 0; i < _cells.Length; i++) _cells[i] = new List<ShipEntity>();
    }

    public int Count => _cellOf.Count;

    public bool Contains(ShipEntity ship) => _cellOf.ContainsKey(ship);

    /// <summary>Adds the ship, or moves it to the cell of <paramref name="position"/>.</summary>
    public void Place(ShipEntity ship, Vector2 position)
    {
        var cell = CellIndex(position);
        if (_cellOf.TryGetValue(ship, out var current))
        {
            if (current == cell) return;
            _cells[current].Remove(ship);
        }
        _cells[cell].Add(ship);
        _cellOf[ship] = cell;
    }

    public void Remove(ShipEntity ship)
    {
        if (_cellOf.Remove(ship, out var cell)) _cells[cell].Remove(ship);
    }

    /// <summary>Adds to <paramref name="results"/> every ship in the cells touching the circle (a superset).</summary>
    public void Query(Vector2 center, float radius, List<ShipEntity> results)
    {
        radius += Slack;
        var minX = Math.Clamp((int)((center.X - radius) / _cellSize), 0, _columns - 1);
        var maxX = Math.Clamp((int)((center.X + radius) / _cellSize), 0, _columns - 1);
        var minY = Math.Clamp((int)((center.Y - radius) / _cellSize), 0, _rows - 1);
        var maxY = Math.Clamp((int)((center.Y + radius) / _cellSize), 0, _rows - 1);
        for (var y = minY; y <= maxY; y++)
        for (var x = minX; x <= maxX; x++)
            results.AddRange(_cells[y * _columns + x]);
    }

    private int CellIndex(Vector2 position)
    {
        var x = Math.Clamp((int)(position.X / _cellSize), 0, _columns - 1);
        var y = Math.Clamp((int)(position.Y / _cellSize), 0, _rows - 1);
        return y * _columns + x;
    }
}
