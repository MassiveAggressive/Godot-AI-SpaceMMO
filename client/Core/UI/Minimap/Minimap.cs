using Godot;
using SpaceMMO.Client.Combat;
using SpaceMMO.Client.Net;
using SpaceMMO.Client.Settings;
using SpaceMMO.Client.Space;
using SpaceMMO.Shared.Gameplay;
using SpaceMMO.Shared.Protocol;
using SpaceMMO.Shared.World;
using GameVector = System.Numerics.Vector2;

namespace SpaceMMO.Client.UI;

/// <summary>
/// The whole current map in a corner of the HUD:
/// <list type="bullet">
/// <item>the player's ship, its course and the area it can see;</item>
/// <item>the station and the jump gates (with the map they lead to);</item>
/// <item>the ships in view: NPCs, pilots of other factions and of one's own;</item>
/// <item>the locked target with a ring, wherever it is. The server keeps the locked target in view at any
/// distance, so it is always among the known ships.</item>
/// </list>
/// Pressing (or dragging) on it flies the ship there, like a press in the space view. The X in its corner, the
/// HUD's map button and M hide and show it (remembered in <see cref="ClientSettings"/>).
/// </summary>
[GlobalClass]
public partial class Minimap : Control
{
    private const float TitleHeight = 20f;
    private const float Padding = 6f;
    private const double RedrawIntervalMs = 100;
    private const double DragResendIntervalMs = 100;
    /// <summary>The server's view radius (<c>InterestSettings.ViewRadius</c>), drawn around the player.</summary>
    private const float ViewRadius = 260f;
    private const float GridStep = 200f;

    private static readonly Color BackgroundColor = new(0.03f, 0.05f, 0.1f, 0.82f);
    private static readonly Color BorderColor = new(0.3f, 0.5f, 0.75f, 0.7f);
    private static readonly Color GridColor = new(0.3f, 0.45f, 0.7f, 0.12f);
    private static readonly Color ViewColor = new(0.4f, 0.8f, 1f, 0.18f);
    private static readonly Color StationColor = new(0.4f, 0.85f, 1f, 0.9f);
    private static readonly Color GateColor = new(0.75f, 0.55f, 1f);
    private static readonly Color PlayerColor = new(0.35f, 0.9f, 1f);
    private static readonly Color CourseColor = new(0.35f, 0.9f, 1f, 0.45f);
    private static readonly Color DrifterColor = new(0.95f, 0.8f, 0.3f);
    private static readonly Color MarauderColor = new(1f, 0.3f, 0.25f);
    private static readonly Color EnemyPilotColor = new(1f, 0.55f, 0.2f);
    private static readonly Color FriendlyPilotColor = new(0.55f, 1f, 0.55f);
    private static readonly Color TargetColor = new(1f, 1f, 1f, 0.95f);
    private static readonly Color AttackColor = new(1f, 0.2f, 0.15f, 0.95f);

    private EntityManager? _entities;
    private PlayerCombat? _combat;
    private double _nextRedrawMs;
    private bool _dragging;
    private double _lastSendMs;

    public void Setup(EntityManager entities, PlayerCombat combat)
    {
        _entities = entities;
        _combat = combat;
    }

    /// <summary>Whether the player wants the minimap; it shows only in game.</summary>
    public bool Shown
    {
        get => ClientSettings.MinimapShown;
        set => ClientSettings.MinimapShown = value;
    }

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Stop;
        var close = new Button
        {
            Text = "X",
            Flat = true,
            FocusMode = FocusModeEnum.None,
            TooltipText = "Mini haritayı kapat (M)",
            CustomMinimumSize = new Vector2(TitleHeight + 4f, TitleHeight + 2f),
        };
        close.AddThemeFontSizeOverride("font_size", 12);
        close.SetAnchorsAndOffsetsPreset(LayoutPreset.TopRight);
        close.GrowHorizontal = GrowDirection.Begin;
        close.Pressed += () => Shown = false;
        AddChild(close);
    }

    public override void _Process(double delta)
    {
        Visible = Shown && NetworkClient.Instance.CurrentState == NetworkClient.State.InGame;
        if (!Visible)
        {
            _dragging = false;
            return;
        }
        if (_dragging && !Input.IsMouseButtonPressed(MouseButton.Left)) _dragging = false;
        if (NetworkClient.LocalNowMs < _nextRedrawMs) return;
        _nextRedrawMs = NetworkClient.LocalNowMs + RedrawIntervalMs;
        QueueRedraw();
    }

    /// <summary>The part of the control the map is drawn in (below the title, 5:3 like the map).</summary>
    private Rect2 MapRect
    {
        get
        {
            var available = new Vector2(Size.X - 2 * Padding, Size.Y - TitleHeight - Padding);
            var scale = Mathf.Min(available.X / WorldConfig.MapWidth, available.Y / WorldConfig.MapHeight);
            var size = new Vector2(WorldConfig.MapWidth * scale, WorldConfig.MapHeight * scale);
            var origin = new Vector2((Size.X - size.X) / 2f, TitleHeight + (available.Y - size.Y) / 2f);
            return new Rect2(origin, size);
        }
    }

    private float Scale => MapRect.Size.X / WorldConfig.MapWidth;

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

    public override void _Draw()
    {
        var font = GetThemeDefaultFont();
        var map = NetworkClient.Instance.CurrentMap ?? MapCatalog.Default;
        var rect = MapRect;
        var scale = Scale;
        var me = _entities?.PlayerShip;

        DrawRect(new Rect2(Vector2.Zero, Size), BackgroundColor);
        DrawRect(new Rect2(Vector2.Zero, Size), BorderColor, filled: false);

        var title = me is null
            ? map.Name
            : $"{map.Name}   {me.GamePosition.X:F0}, {me.GamePosition.Y:F0}";
        DrawString(font, new Vector2(Padding, 15), title, HorizontalAlignment.Left, Size.X - 2 * Padding, 12,
            new Color(0.85f, 0.92f, 1f));

        for (var x = GridStep; x < WorldConfig.MapWidth; x += GridStep)
            DrawLine(ToMinimap(new GameVector(x, 0)), ToMinimap(new GameVector(x, WorldConfig.MapHeight)), GridColor);
        for (var y = GridStep; y < WorldConfig.MapHeight; y += GridStep)
            DrawLine(ToMinimap(new GameVector(0, y)), ToMinimap(new GameVector(WorldConfig.MapWidth, y)), GridColor);
        DrawRect(rect, BorderColor, filled: false);

        if (map.HasStation)
        {
            var station = ToMinimap(WorldConfig.StationPosition);
            DrawArc(station, WorldConfig.StationRadius * scale, 0, Mathf.Tau, 32, StationColor with { A = 0.5f });
            DrawRect(new Rect2(station - new Vector2(3, 3), new Vector2(6, 6)), StationColor);
        }

        foreach (var gate in map.Gates)
        {
            var at = ToMinimap(gate.Position);
            DrawArc(at, Mathf.Max(4f, WorldConfig.GateRange * scale), 0, Mathf.Tau, 24, GateColor, 1.5f);
            DrawCircle(at, 2.5f, GateColor);
            var name = MapCatalog.Get(gate.TargetMapId).Name;
            var width = font.GetStringSize(name, HorizontalAlignment.Left, -1, 10).X;
            var labelX = Mathf.Clamp(at.X - width / 2f, rect.Position.X, rect.End.X - width);
            var labelY = at.Y + 15 > rect.End.Y ? at.Y - 8 : at.Y + 15;
            DrawString(font, new Vector2(labelX, labelY), name, HorizontalAlignment.Left, -1, 10, GateColor);
        }

        if (_entities is null) return;

        if (me is not null)
        {
            DrawArc(ToMinimap(me.GamePosition), ViewRadius * scale, 0, Mathf.Tau, 48, ViewColor);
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
                ? ship.Type == ShipType.Drifter ? DrifterColor : MarauderColor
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
