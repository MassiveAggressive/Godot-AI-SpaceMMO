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
/// <item>the station, the two warp towers and the portal to other systems;</item>
/// <item>the ships in view: NPCs, pilots of other factions and of one's own;</item>
/// <item>the locked target with a ring, wherever it is. The server keeps the locked target in view at any
/// distance, so it is always among the known ships.</item>
/// </list>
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

    private static readonly Color BackgroundColor = new(0f, 0f, 0f, 0.35f);
    private static readonly Color GridColor = new(0.62f, 0.7f, 0.73f, 0.07f);
    private static readonly Color ViewColor = new(0.8f, 0.9f, 0.94f, 0.35f);
    private static readonly Color StationColor = new(0.4f, 0.85f, 1f, 0.9f);
    private static readonly Color PortalColor = new(0.75f, 0.55f, 1f);
    private static readonly Color TowerColor = new(0.42f, 0.85f, 0.95f);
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

    private static MapDefinition Shown => NetworkClient.Instance.CurrentMap ?? MapCatalog.Default;

    /// <summary>The map's name and the ship's coordinates.</summary>
    public string Caption
    {
        get
        {
            var map = Shown;
            return _entities?.PlayerShip is { } me
                ? $"{map.Name}   {me.GamePosition.X:F0}, {me.GamePosition.Y:F0}"
                : map.Name;
        }
    }

    public override void _Ready() => MouseFilter = MouseFilterEnum.Stop;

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
            var scale = Mathf.Min(available.X / Shown.Width, available.Y / Shown.Height);
            var size = new Vector2(Shown.Width * scale, Shown.Height * scale);
            var origin = new Vector2((Size.X - size.X) / 2f, Padding + (available.Y - size.Y) / 2f);
            return new Rect2(origin, size);
        }
    }

    private float MapScale => MapRect.Size.X / Shown.Width;

    /// <summary>Where a point is drawn; one past the map's edges (ships may fly there) on the edge.</summary>
    private Vector2 ToMinimap(GameVector point)
    {
        point = Shown.Clamp(point);
        var rect = MapRect;
        return rect.Position + new Vector2(point.X, point.Y) * (rect.Size.X / Shown.Width);
    }

    private GameVector ToGame(Vector2 point)
    {
        var rect = MapRect;
        var game = (point - rect.Position) / (rect.Size.X / Shown.Width);
        return Shown.Clamp(new GameVector(game.X, game.Y));
    }

    public override void _Draw()
    {
        var map = Shown;
        var rect = MapRect;
        var scale = MapScale;
        var me = _entities?.PlayerShip;

        DrawRect(rect, BackgroundColor);

        for (var x = GridStep; x < Shown.Width; x += GridStep)
            DrawLine(ToMinimap(new GameVector(x, 0)), ToMinimap(new GameVector(x, Shown.Height)), GridColor);
        for (var y = GridStep; y < Shown.Height; y += GridStep)
            DrawLine(ToMinimap(new GameVector(0, y)), ToMinimap(new GameVector(Shown.Width, y)), GridColor);

        if (map.HasStation)
        {
            var station = ToMinimap(map.StationPosition);
            DrawArc(station, WorldConfig.StationRadius * scale, 0, Mathf.Tau, 32, StationColor with { A = 0.5f });
            DrawRect(new Rect2(station - new Vector2(3, 3), new Vector2(6, 6)), StationColor);
        }

        foreach (var tower in map.Towers) DrawShelter(tower.Position, tower.Side == TowerSide.Left ? "Sol" : "Sağ", TowerColor);
        if (map.Portal is { } portal) DrawShelter(portal.Position, "Portal", PortalColor);

        if (_entities is null) return;

        foreach (var ore in _entities.Ores)
            DrawCircle(ToMinimap(ore.GamePosition), ore.Rock ? 2.2f : 1.4f, MaterialsWindow.ColorOf(ore.Ore) with { A = 0.7f });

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

        if (_combat is not null && (_combat.Target?.GamePosition ?? _combat.Ore?.GamePosition) is { } target)
        {
            var at = ToMinimap(target);
            var color = _combat.Fighting || _combat.Mining ? AttackColor : TargetColor;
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

    /// <summary>A tower or the portal: its safe zone, a dot and its name.</summary>
    private void DrawShelter(GameVector position, string name, Color color)
    {
        var font = GetThemeDefaultFont();
        var rect = MapRect;
        var at = ToMinimap(position);
        var radius = Mathf.Max(4f, WorldConfig.ShelterRadius * MapScale);
        DrawArc(at, radius, 0, Mathf.Tau, 24, color, 1.5f);
        DrawCircle(at, 2.5f, color);
        var width = font.GetStringSize(name, HorizontalAlignment.Left, -1, 10).X;
        var labelX = Mathf.Clamp(at.X - width / 2f, rect.Position.X, rect.End.X - width);
        var labelY = at.Y + radius + 11 > rect.End.Y ? at.Y - radius - 3 : at.Y + radius + 11;
        DrawString(font, new Vector2(labelX, labelY), name, HorizontalAlignment.Left, -1, 10, color);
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
