using System.Linq;
using Godot;
using SpaceMMO.Client.Combat;
using SpaceMMO.Client.Net;
using SpaceMMO.Client.Space;
using SpaceMMO.Shared.Gameplay;
using SpaceMMO.Shared.Protocol;
using SpaceMMO.Shared.World;
using GameVector = System.Numerics.Vector2;

namespace SpaceMMO.Client.UI;

/// <summary>
/// The whole current map in a corner of the HUD:
/// <list type="bullet">
/// <item>the player's ship, its course and a rectangle of the part of the map on screen (it grows and shrinks with
/// the camera's zoom);</item>
/// <item>the station and the jump gates (with the map they lead to);</item>
/// <item>the ships in view: NPCs, pilots of other factions and of one's own;</item>
/// <item>the locked target with a ring, wherever it is. The server keeps the locked target in view at any
/// distance, so it is always among the known ships.</item>
/// </list>
/// The filters in its corner (<see cref="MinimapFilters"/>) show, under all of it, where the NPC kinds and materials
/// turned on are found: striped areas with a dashed edge in their colour (the whole map, or the ore regions).
/// Pressing (or dragging) on it flies the ship there, like a press in the space view. It lives in the
/// <see cref="MapWindow"/>, whose title shows <see cref="Caption"/> (the map and the ship's coordinates).
/// </summary>
[GlobalClass]
public partial class Minimap : Control
{
    private const float Padding = 0f;
    private const double RedrawIntervalMs = 100;
    private const double DragResendIntervalMs = 100;
    private const float GridStep = 200f;

    private static readonly Color BackgroundColor = new(0.03f, 0.05f, 0.1f, 0.82f);
    private static readonly Color BorderColor = new(0.3f, 0.5f, 0.75f, 0.7f);
    private static readonly Color GridColor = new(0.3f, 0.45f, 0.7f, 0.12f);
    private static readonly Color ViewColor = new(0.4f, 0.8f, 1f, 0.55f);
    private static readonly Color StationColor = new(0.4f, 0.85f, 1f, 0.9f);
    private static readonly Color GateColor = new(0.75f, 0.55f, 1f);
    private static readonly Color PlayerColor = new(0.35f, 0.9f, 1f);
    private static readonly Color CourseColor = new(0.35f, 0.9f, 1f, 0.45f);
    private static readonly Color PassiveColor = new(0.95f, 0.8f, 0.3f);
    private static readonly Color AggressiveColor = new(1f, 0.3f, 0.25f);
    private static readonly Color EnemyPilotColor = new(1f, 0.55f, 0.2f);
    private static readonly Color FriendlyPilotColor = new(0.55f, 1f, 0.55f);
    private static readonly Color TargetColor = new(1f, 1f, 1f, 0.95f);
    private static readonly Color AttackColor = new(1f, 0.2f, 0.15f, 0.95f);

    private EntityManager? _entities;
    private PlayerCombat? _combat;
    private double _nextRedrawMs;
    private bool _dragging;
    private double _lastSendMs;

    /// <summary>
    /// The part of the map on screen, in game metres: as wide as the screen's middle row reaches on the ships' plane,
    /// as deep as its middle column (the far edge reaches farther than the near one, the camera looks at a slant).
    /// </summary>
    private Rect2? OnScreen()
    {
        if (GetViewport().GetCamera3D() is not { } camera) return null;
        var size = GetViewport().GetVisibleRect().Size;
        if (Ground(camera, new Vector2(0f, size.Y / 2f)) is not { } left
            || Ground(camera, new Vector2(size.X, size.Y / 2f)) is not { } right
            || Ground(camera, new Vector2(size.X / 2f, 0f)) is not { } far
            || Ground(camera, new Vector2(size.X / 2f, size.Y)) is not { } near)
            return null;
        var from = new Vector2(Mathf.Min(left.X, right.X), Mathf.Min(far.Y, near.Y));
        var to = new Vector2(Mathf.Max(left.X, right.X), Mathf.Max(far.Y, near.Y));
        return new Rect2(from, to - from);
    }

    /// <summary>Where the screen point's ray meets the ships' plane (Y = 0), in game coordinates.</summary>
    private static Vector2? Ground(Camera3D camera, Vector2 screen)
    {
        var origin = camera.ProjectRayOrigin(screen);
        var direction = camera.ProjectRayNormal(screen);
        if (direction.Y > -0.01f) return null; // at or above the horizon
        var hit = origin + direction * (-origin.Y / direction.Y);
        return new Vector2(hit.X, hit.Z);
    }

    public void Setup(EntityManager entities, PlayerCombat combat)
    {
        _entities = entities;
        _combat = combat;
    }

    /// <summary>The map's name and the ship's coordinates.</summary>
    public string Caption
    {
        get
        {
            var map = NetworkClient.Instance.CurrentMap ?? MapCatalog.Default;
            return _entities?.PlayerShip is { } me
                ? $"{map.Name}   {me.GamePosition.X:F0}, {me.GamePosition.Y:F0}"
                : map.Name;
        }
    }

    private MinimapFilters _filters = null!;

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Stop;
        _filters = new MinimapFilters();
        AddChild(_filters);
        _filters.Changed += QueueRedraw;
    }

    /// <summary>The filter button sits in the map's top right corner.</summary>
    private void PlaceFilters()
    {
        if (_filters is null) return;
        var rect = MapRect;
        _filters.Position = new Vector2(rect.End.X - _filters.Size.X - 3, rect.Position.Y + 3);
    }

    public override void _Process(double delta)
    {
        if (!IsVisibleInTree())
        {
            _dragging = false;
            return;
        }
        if (_dragging && !Input.IsMouseButtonPressed(MouseButton.Left)) _dragging = false;
        if (NetworkClient.LocalNowMs < _nextRedrawMs) return;
        _nextRedrawMs = NetworkClient.LocalNowMs + RedrawIntervalMs;
        QueueRedraw();
    }

    /// <summary>The part of the control the map is drawn in (5:3 like the map; the window keeps that shape, so all of it).</summary>
    private Rect2 MapRect
    {
        get
        {
            var available = new Vector2(Size.X - 2 * Padding, Size.Y - 2 * Padding);
            var scale = Mathf.Min(available.X / WorldConfig.MapWidth, available.Y / WorldConfig.MapHeight);
            var size = new Vector2(WorldConfig.MapWidth * scale, WorldConfig.MapHeight * scale);
            var origin = new Vector2((Size.X - size.X) / 2f, Padding + (available.Y - size.Y) / 2f);
            return new Rect2(origin, size);
        }
    }

    private float MapScale => MapRect.Size.X / WorldConfig.MapWidth;

    private Vector2 ToMinimap(GameVector point)
    {
        var rect = MapRect;
        return rect.Position + new Vector2(point.X, point.Y) * (rect.Size.X / WorldConfig.MapWidth);
    }

    private GameVector ToGame(Vector2 point)
    {
        var rect = MapRect;
        var game = (point - rect.Position) / (rect.Size.X / WorldConfig.MapWidth);
        return WorldConfig.ClampToMap(new GameVector(game.X, game.Y));
    }

    /// <summary>Where the filters turned on are found: the whole map (NPCs, their drops) or the ore regions (crystals).</summary>
    private void DrawAreas(MapDefinition map, Rect2 rect, float scale)
    {
        if (_filters is not { AnyOn: true }) return;
        var layer = 0;
        var kinds = MapContents.Creatures(map).Select(c => c.Type).ToHashSet();
        if (_filters.Creatures.Any(kinds.Contains)) DrawWholeMap(rect, MinimapFilters.CreatureColor, layer++);
        var drops = MapContents.CreatureMaterials(map);
        foreach (var material in _filters.Materials)
        {
            var color = MaterialsWindow.ColorOf(material);
            foreach (var region in MapContents.OreRegions(map).Where(r => r.Crystals.Any(c => c.Type == material)))
                DrawRegion(ToMinimap(region.Center), region.Radius * scale, color, layer);
            if (drops.Contains(material)) DrawWholeMap(rect, color, layer);
            layer++;
        }
    }

    private const float StripeGap = 9f;

    /// <summary>The whole map in a colour: faint stripes and a dashed frame, each layer a little further in.</summary>
    private void DrawWholeMap(Rect2 rect, Color color, int layer)
    {
        var inner = rect.Grow(-(2f + 3f * layer));
        DrawStripes(inner.GetCenter(), point => inner.HasPoint(point), Mathf.Max(inner.Size.X, inner.Size.Y), color with { A = 0.12f }, layer);
        var corners = new[] { inner.Position, new Vector2(inner.End.X, inner.Position.Y), inner.End, new Vector2(inner.Position.X, inner.End.Y) };
        for (var i = 0; i < 4; i++) DrawDashedLine(corners[i], corners[(i + 1) % 4], color with { A = 0.85f }, 1.5f, 5f);
    }

    /// <summary>A round region in a colour: a faint fill, stripes and a dashed edge.</summary>
    private void DrawRegion(Vector2 center, float radius, Color color, int layer)
    {
        DrawCircle(center, radius, color with { A = 0.1f });
        DrawStripes(center, point => point.DistanceTo(center) <= radius, radius, color with { A = 0.4f }, layer);
        const int dashes = 24;
        for (var i = 0; i < dashes; i++)
        {
            var from = Mathf.Tau * i / dashes;
            DrawArc(center, radius, from, from + Mathf.Tau / dashes * 0.55f, 4, color with { A = 0.9f }, 1.5f, true);
        }
    }

    /// <summary>Diagonal stripes within <paramref name="reach"/> of a centre, kept to where <paramref name="inside"/> holds.</summary>
    private void DrawStripes(Vector2 center, System.Func<Vector2, bool> inside, float reach, Color color, int layer)
    {
        var along = new Vector2(1f, 1f).Normalized();
        var across = new Vector2(1f, -1f).Normalized();
        var phase = layer * StripeGap / 3f; // each layer's stripes between the others'
        for (var d = -reach + phase; d <= reach; d += StripeGap)
        {
            // Walk the line and draw the parts inside (fine enough for the map's few shapes).
            Vector2? start = null;
            const float step = 3f;
            for (var s = -reach * 1.5f; s <= reach * 1.5f; s += step)
            {
                var point = center + across * d + along * s;
                if (inside(point)) start ??= point;
                else if (start is { } from)
                {
                    DrawLine(from, point - along * step, color, 1f);
                    start = null;
                }
            }
            if (start is { } open) DrawLine(open, center + across * d + along * reach * 1.5f, color, 1f);
        }
    }

    public override void _Draw()
    {
        var font = GetThemeDefaultFont();
        var map = NetworkClient.Instance.CurrentMap ?? MapCatalog.Default;
        var rect = MapRect;
        var scale = MapScale;
        var me = _entities?.PlayerShip;

        DrawRect(rect, BackgroundColor);

        for (var x = GridStep; x < WorldConfig.MapWidth; x += GridStep)
            DrawLine(ToMinimap(new GameVector(x, 0)), ToMinimap(new GameVector(x, WorldConfig.MapHeight)), GridColor);
        for (var y = GridStep; y < WorldConfig.MapHeight; y += GridStep)
            DrawLine(ToMinimap(new GameVector(0, y)), ToMinimap(new GameVector(WorldConfig.MapWidth, y)), GridColor);
        DrawRect(rect, BorderColor, filled: false);
        PlaceFilters();
        DrawAreas(map, rect, scale);

        if (map.HasStation)
        {
            var station = ToMinimap(WorldConfig.StationPosition);
            DrawArc(station, WorldConfig.StationRadius * scale, 0, Mathf.Tau, 32, StationColor with { A = 0.5f });
            DrawRect(new Rect2(station - new Vector2(3, 3), new Vector2(6, 6)), StationColor);
            var trade = ToMinimap(WorldConfig.TradePostPosition); // where materials are sold
            DrawCircle(trade, 2.5f, SpaceMMO.Client.Space.TradePost.Amber);
        }

        foreach (var gate in map.Gates)
        {
            var at = ToMinimap(gate.Position);
            var color = gate.ExitOnly ? GateColor with { A = 0.45f } : GateColor; // an exit only: no way back
            DrawArc(at, Mathf.Max(4f, WorldConfig.GateRange * scale), 0, Mathf.Tau, 24, color, 1.5f);
            DrawCircle(at, 2.5f, color);
            var name = gate.ExitOnly ? "Çıkış" : MapCatalog.Get(gate.TargetMapId).Name;
            var width = font.GetStringSize(name, HorizontalAlignment.Left, -1, 10).X;
            var labelX = Mathf.Clamp(at.X - width / 2f, rect.Position.X, rect.End.X - width);
            var labelY = at.Y + 15 > rect.End.Y ? at.Y - 8 : at.Y + 15;
            DrawString(font, new Vector2(labelX, labelY), name, HorizontalAlignment.Left, -1, 10, color);
        }

        if (_entities is null) return;

        if (me is not null)
        {
            if (OnScreen() is { } seen)
            {
                var corner = ToMinimap(new GameVector(seen.Position.X, seen.Position.Y));
                var view = new Rect2(corner, seen.Size * scale);
                DrawRect(view, ViewColor with { A = 0.06f });
                DrawRect(view, ViewColor, false, 1f);
            }
            if (GameVector.Distance(me.GamePosition, me.Destination) > 1f)
                DrawLine(ToMinimap(me.GamePosition), ToMinimap(me.Destination), CourseColor);
        }

        var ownFaction = NetworkClient.Instance.Welcome?.Faction;
        foreach (var ship in _entities.Ships)
        {
            if (ship == me) continue;
            if (ship.IsGroupMember)
            {
                DrawCircle(ToMinimap(ship.GamePosition), 3.2f, ShipView.GroupColor);
                continue;
            }
            var color = ship.Kind == EntityKind.Npc
                ? ship.Stats.Aggressive ? AggressiveColor : PassiveColor
                : ship.Faction != ownFaction ? EnemyPilotColor : FriendlyPilotColor;
            DrawCircle(ToMinimap(ship.GamePosition), 2.2f, color);
        }

        if (_combat?.Target is { } target)
        {
            var at = ToMinimap(target.GamePosition);
            var color = _combat.Attacking ? AttackColor : TargetColor;
            if (me is not null) DrawLine(ToMinimap(me.GamePosition), at, color with { A = 0.35f });
            DrawArc(at, 5.5f, 0, Mathf.Tau, 16, color, 1.5f);
        }

        if (me is not null)
        {
            var at = ToMinimap(me.GamePosition);
            DrawCircle(at, 4f, Colors.White);
            DrawCircle(at, 3f, PlayerColor);
        }
    }

    public override void _GuiInput(InputEvent @event)
    {
        switch (@event)
        {
            case InputEventMouseButton { ButtonIndex: MouseButton.Left } button:
                _dragging = button.Pressed && MapRect.HasPoint(button.Position);
                if (_dragging) FlyTo(button.Position, force: true);
                AcceptEvent();
                break;
            case InputEventMouseMotion motion when _dragging:
                FlyTo(motion.Position, force: false);
                AcceptEvent();
                break;
            case InputEventMouseButton { ButtonIndex: MouseButton.WheelUp or MouseButton.WheelDown }:
                AcceptEvent(); // no camera zoom while over the minimap
                break;
        }
    }

    /// <summary>Sends the ship to the map point under <paramref name="point"/> (control coordinates).</summary>
    private void FlyTo(Vector2 point, bool force)
    {
        var net = NetworkClient.Instance;
        if (_entities?.PlayerShip is null || _combat?.IsDead != false || net.CurrentState != NetworkClient.State.InGame)
            return;
        if (!force && NetworkClient.LocalNowMs - _lastSendMs < DragResendIntervalMs) return;
        _lastSendMs = NetworkClient.LocalNowMs;

        var target = ToGame(point);
        net.Send(new MoveToPacket(target.X, target.Y));
        _entities.PredictPlayerMove(target);
        QueueRedraw();
    }
}
