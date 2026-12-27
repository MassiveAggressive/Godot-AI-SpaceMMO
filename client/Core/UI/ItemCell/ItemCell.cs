using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using SpaceMMO.Shared.Economy;
using SpaceMMO.Shared.Industry;
using SpaceMMO.Shared.Progression;

namespace SpaceMMO.Client.UI;

/// <summary>
/// One square of the equipment or the inventory: an item, a drone, a pet, a pet module, a raw material, ammunition, a part or a blueprint (its icon, short
/// name and, for an item, the pilot's mastery of its model), or an empty slot. What it holds is its <see cref="Key"/>
/// (<see cref="LoadoutRules"/>: an id, or a pet module as a negative number; a material as <see cref="MaterialKey"/>, ammunition as <see cref="AmmoKey"/>, a part as <see cref="PartKey"/>), so all kinds are picked, dragged and dropped
/// alike. A press picks it (<see cref="Pressed"/>), a double press puts it on the ship or takes it off
/// (<see cref="DoublePressed"/>). A drag carries what the window says (<see cref="DragKeys"/>: everything picked together);
/// the window that owns the cell decides with <see cref="CanAccept"/> what it takes and does the move in
/// <see cref="Accepted"/>. An item the ship's power or CPU does not feed is <see cref="Offline"/>: faint, in a red frame.
/// While Shift is held no drag starts (Shift and a drag draw a box).
/// </summary>
[GlobalClass]
public partial class ItemCell : Control
{
    public const float CellSize = 52f;

    /// <summary>What the cell holds, 0 when it is empty.</summary>
    public int Key { get; private set; }
    public bool IsFilled => Key != 0;
    /// <summary>On the ship (the equipment window) or not in use (the inventory window).</summary>
    public bool Fitted { get; private set; }
    /// <summary>What is dropped here goes to this place first (<see cref="LoadoutRules.PutOn"/>'s target).</summary>
    public int Place { get; private set; }
    /// <summary>What Shift picks together: the item's or drone's model.</summary>
    public string Kind { get; private set; } = "";
    /// <summary>How many the cell stands for (spare pet modules of a kind, units of a material, rounds); written from 2 on, a material's, ammunition's and parts' always.</summary>
    public int Count { get; set; } = 1;
    /// <summary>Where a drag from this cell says its things are kept.</summary>
    public Place From { get; set; }
    /// <summary>Of a fitting tried out, not a thing the pilot has: it stays in the equipment window.</summary>
    public bool Trial { get; set; }

    private const int FirstMaterialKey = 1000;

    /// <summary>The key of a raw material's cell.</summary>
    public static int MaterialKey(MaterialType type) => -FirstMaterialKey - (int)type;

    public static MaterialType? MaterialOf(int key) =>
        key < -FirstMaterialKey && MaterialCatalog.IsKnown((MaterialType)(-key - FirstMaterialKey)) ? (MaterialType)(-key - FirstMaterialKey) : null;

    private const int FirstAmmoKey = 2000;

    /// <summary>The key of an ammunition's cell.</summary>
    public static int AmmoKey(AmmoType type) => -FirstAmmoKey - (int)type;

    public static AmmoType? AmmoOf(int key) =>
        key < -FirstAmmoKey && AmmoCatalog.IsKnown((AmmoType)(-key - FirstAmmoKey)) ? (AmmoType)(-key - FirstAmmoKey) : null;

    private const int FirstPartKey = 3000;

    /// <summary>The key of a cell of parts made in the refinery.</summary>
    public static int PartKey(PartType type) => -FirstPartKey - (int)type;

    public static PartType? PartOf(int key) =>
        key < -FirstPartKey && RefineCatalog.IsKnown((PartType)(-key - FirstPartKey)) ? (PartType)(-key - FirstPartKey) : null;

    /// <summary>A material, ammunition or parts: only carried, never fitted to a ship.</summary>
    public static bool IsSupply(int key) => key < -FirstMaterialKey;

    public bool Selected
    {
        get => _selected;
        set
        {
            if (_selected == value) return;
            _selected = value;
            QueueRedraw();
        }
    }

    /// <summary>Fitted, but the ship's power or CPU does not feed it (<see cref="Fitting"/>): it does nothing until other items come off.</summary>
    public bool Offline
    {
        get => _offline;
        set
        {
            _offline = value;
            if (value) TooltipText += "\nKapalı: geminin gücü ya da CPU'su yetmiyor. Açmak için başka bir silahı çıkar.";
            QueueRedraw();
        }
    }

    /// <summary>Put with the ship, but it does not fly (drone control allows fewer): faint.</summary>
    public bool Idle
    {
        get => _idle;
        set
        {
            _idle = value;
            QueueRedraw();
        }
    }

    /// <summary>Whether it may be dragged out (the equipment changes only at the station).</summary>
    public bool DragEnabled { get; set; }

    public event Action<ItemCell>? Pressed;
    public event Action<ItemCell>? DoublePressed;
    /// <summary>The mouse button went up on the cell without a drag (a press may wait for it, see <see cref="CellPane"/>).</summary>
    public event Action<ItemCell>? Released;
    /// <summary>Shift and Ctrl as they were at the last press (picking all alike or one more).</summary>
    public bool ShiftHeld { get; private set; }
    public bool CtrlHeld { get; private set; }
    /// <summary>What a drag from this cell carries (by <see cref="Key"/>); just this cell's if not set.</summary>
    public Func<ItemCell, IReadOnlyList<int>>? DragKeys { get; set; }
    /// <summary>Whether this cell takes what is dragged.</summary>
    public Func<ItemCell, CellDrag, bool>? CanAccept { get; set; }
    public Action<ItemCell, CellDrag>? Accepted { get; set; }

    private string _name = "";
    private Texture2D? _icon;
    private Color _tint = Colors.White;
    private int _mastery;
    private bool _locked;
    private bool _hovered;
    private bool _selected;
    private bool _offline;
    private bool _idle;
    /// <summary>A note in the corner (a blueprint: what is left of a copy).</summary>
    private string _corner = "";

    /// <summary>The cell of what <paramref name="key"/> stands for.</summary>
    public static ItemCell Of(HangarState state, int key, bool fitted, int place = LoadoutRules.Anywhere)
    {
        var cell = Empty("", fitted, place);
        cell.Key = key;
        cell.MouseDefaultCursorShape = CursorShape.PointingHand;
        IReadOnlyList<Requirement> needs = [];
        if (MaterialOf(key) is { } material)
        {
            cell.Look("Material", UiStyle.MaterialColor(material), MaterialCatalog.Get(material).Name, $"material:{material}");
            cell.TooltipText = $"{cell._name}\n{MaterialCell.Use(material)}\n{MaterialCell.PriceText(material)}";
        }
        else if (AmmoOf(key) is { } ammo)
        {
            cell.Look(AmmoCatalog.IsRocket(ammo) ? "Rocket" : "Ammo", UiStyle.AmmoColor(ammo), AmmoCatalog.Get(ammo).Name, $"ammo:{ammo}");
            cell.TooltipText = $"{cell._name}\n{AmmoText(ammo)}";
            needs = Requirements.For(ammo);
        }
        else if (PartOf(key) is { } part)
        {
            cell.Look("Industry", UiStyle.PartColor(part), RefineCatalog.Get(part).Name, $"part:{part}");
            cell.TooltipText = $"{cell._name}\n{PartText}";
        }
        else if (state.FindBlueprint(key) is { } plan)
        {
            cell.Look(IndustryBuildPanel.Look(plan.Product).Icon, UiStyle.BlueprintColor, BlueprintCatalog.Name(plan.Product), $"plan:{plan.Product}:{plan.IsCopy}");
            cell._corner = plan.RunsLeft is { } runs ? $"{runs}×" : "ÖZGÜN";
            cell.TooltipText = $"{IndustryPlansPanel.PlanName(plan)}\n{BlueprintText(plan)}";
        }
        else if (LoadoutRules.ModuleOf(key) is not PetModule.None and var module)
        {
            cell.Look("Pet", ModuleTint(module), PetCatalog.ModuleName(module), $"module:{module}");
            cell.TooltipText = $"{cell._name}\n{PetCatalog.ModuleText(module)}";
            needs = Requirements.For(module);
        }
        else if (state.FindItem(key) is { } item)
        {
            var stats = ItemCatalog.Get(item.Type);
            cell.Look(UiStyle.IconName(stats.Category), UiStyle.TierColor(item.Type), stats.Name, $"item:{item.Type}");
            cell.TooltipText = $"{stats.Name}\nGüç {stats.Power}, CPU {stats.Cpu}{(item.Free ? "\nÇaylak'la bedava geldi: satılmaz ve sökülmez." : "")}";
            cell._mastery = Mastery.Level(state.Skills, item.Type);
            needs = Requirements.For(item.Type);
        }
        else if (state.FindDrone(key) is { } drone)
        {
            var stats = DroneCatalog.Get(drone.Type);
            cell.Look("Drone", DroneTint(drone.Type), stats.Name, $"drone:{drone.Type}");
            cell.TooltipText = $"{stats.Name} dronu\n{stats.Slots} lazer slotu";
            needs = Requirements.For(drone.Type);
        }
        else if (state.FindPet(key) is { } pet)
        {
            cell.Look("Pet", PetTint, PetCatalog.Name, "pet");
            cell.TooltipText = $"{PetCatalog.Name}, seviye {state.PetLevel}\n{PetText(pet)}";
            needs = Requirements.Pet;
        }
        if (UiKit.LockText(state.Skills, needs) is { } locked)
        {
            cell._locked = true;
            cell.TooltipText += $"\n{locked}";
        }
        return cell;
    }

    public static ItemCell Empty(string tooltip, bool fitted, int place = LoadoutRules.Anywhere) => new()
    {
        Fitted = fitted,
        Place = place,
        TooltipText = tooltip,
        CustomMinimumSize = new Vector2(CellSize, CellSize),
        MouseFilter = MouseFilterEnum.Stop,
    };

    /// <summary>An empty cell shows faintly what goes into it.</summary>
    public void SetHint(string icon) => _icon = UiStyle.Icon(icon);

    private void Look(string icon, Color tint, string name, string kind)
    {
        _icon = UiStyle.Icon(icon);
        _tint = tint;
        _name = name;
        Kind = kind;
    }

    public static readonly Color PetTint = new(0.45f, 1f, 0.85f);

    public static Color DroneTint(DroneType type) => type switch
    {
        DroneType.Sentinel => UiStyle.Amber,
        DroneType.Guardian => new Color(0.8f, 0.6f, 1f),
        _ => UiStyle.Accent,
    };

    /// <summary>A pet module's color.</summary>
    public static Color ModuleTint(PetModule module) => module switch
    {
        PetModule.Defense => UiStyle.Accent,
        PetModule.Collect => UiStyle.Good,
        _ => UiStyle.Bad,
    };

    /// <summary>What an ammunition does and how much room it takes, in words.</summary>
    public static string AmmoText(AmmoType type)
    {
        var stats = AmmoCatalog.Get(type);
        return $"{(stats.IsRocket ? $"Roket, {stats.Damage} hasar" : $"Lazer cephanesi, x{stats.DamageMultiplier:0} hasar")} · {stats.PerUnit:N0} adedi depoda 1 birim yer tutar";
    }

    public const string PartText = "Üretim parçası: bu istasyondaki işlerde kullanılır. Adedi depoda 1 birim yer tutar.";

    /// <summary>What a blueprint is good for, in words.</summary>
    public static string BlueprintText(OwnedBlueprint plan)
    {
        var research = IndustryPlansPanel.Research(plan);
        return (plan.RunsLeft is { } runs ? $"{runs} üretim kaldı." : "Sınırsız kullanılır; geminin deposundayken gemiyle birlikte kaybedilebilir.")
            + (research.Length > 0 ? $" Araştırılmış: {research}." : "");
    }

    /// <summary>A pet's modules and what is in its hold, in words.</summary>
    public static string PetText(OwnedPet pet)
    {
        var modules = pet.Fitted.Count == 0 ? "Modülü yok" : string.Join(", ", pet.Fitted.Select(PetCatalog.ModuleName));
        return pet.Materials.Values.Sum() is > 0 and var held ? $"{modules} · deposunda {held:N0} birim" : modules;
    }

    public override void _Ready()
    {
        MouseEntered += OnMouseEntered;
        MouseExited += OnMouseExited;
    }

    private void OnMouseEntered()
    {
        _hovered = true;
        QueueRedraw();
    }

    private void OnMouseExited()
    {
        _hovered = false;
        QueueRedraw();
    }

    public override void _Draw()
    {
        var rect = new Rect2(Vector2.Zero, Size);
        Color? mark = Selected ? UiStyle.Accent : Offline ? UiStyle.Bad with { A = 0.7f } : null;
        DrawStyleBox(UiStyle.CellBox(IsFilled, _hovered && IsFilled, mark), rect);
        if (!IsFilled)
        {
            if (_icon is null) return;
            var hint = Size.X * 0.42f;
            DrawTextureRect(_icon, new Rect2((Size - new Vector2(hint, hint)) / 2f, new Vector2(hint, hint)), false, UiStyle.Text with { A = 0.1f });
            return;
        }

        var font = GetThemeDefaultFont();
        var faint = Offline || Idle || _locked;
        if (_icon is not null)
        {
            var counted = Count > 1 || IsSupply(Key); // the number is above it
            var side = Size.X * (counted ? 0.42f : 0.52f);
            DrawTextureRect(_icon, new Rect2(new Vector2((Size.X - side) / 2f, counted ? 14f : 6f), new Vector2(side, side)), false,
                faint ? _tint with { A = 0.3f } : _tint);
        }
        var name = _name.Split(' ')[0];
        var size = 11;
        while (size > 8 && font.GetStringSize(name, HorizontalAlignment.Left, -1, size).X > Size.X - 6) size--;
        DrawString(font, new Vector2(3, Size.Y - 5), name, HorizontalAlignment.Center, Size.X - 6, size, faint ? UiStyle.TextDim : UiStyle.Text);
        if (_mastery > 0)
            DrawString(font, new Vector2(4, 12), $"{_mastery}", HorizontalAlignment.Right, Size.X - 8, 10, UiStyle.TextDim);
        if (Count > 1 || IsSupply(Key))
            DrawString(font, new Vector2(4, 12), $"{Count:N0}", HorizontalAlignment.Right, Size.X - 8, 11, UiStyle.Amber);
        if (_corner.Length > 0) DrawString(font, new Vector2(4, 12), _corner, HorizontalAlignment.Right, Size.X - 8, 9, UiStyle.BlueprintColor);
        if (Offline) DrawString(font, new Vector2(4, 12), "KAPALI", HorizontalAlignment.Left, Size.X - 8, 9, UiStyle.Bad);
        if (_locked && UiStyle.Icon("Lock") is { } padlock) DrawTextureRect(padlock, new Rect2(4, 4, 13, 13), false, UiStyle.Text);
    }

    public override void _GuiInput(InputEvent @event)
    {
        if (@event is not InputEventMouseButton { ButtonIndex: MouseButton.Left } button) return;
        if (!button.Pressed)
        {
            Released?.Invoke(this);
            return;
        }
        ShiftHeld = button.ShiftPressed;
        CtrlHeld = button.CtrlPressed || button.MetaPressed;
        AcceptEvent(); // first: the window may build its cells again, and an event of a cell that is gone would steer the ship
        if (button.DoubleClick) DoublePressed?.Invoke(this);
        else Pressed?.Invoke(this);
    }

    public override Variant _GetDragData(Vector2 atPosition)
    {
        if (!DragEnabled || !IsFilled || ShiftHeld) return default;
        var keys = DragKeys?.Invoke(this) is { Count: > 0 } picked ? picked : [Key];
        var holder = new Control();
        holder.AddChild(new TextureRect
        {
            Texture = _icon,
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            Size = new Vector2(40, 40),
            Position = new Vector2(-20, -20),
            Modulate = _tint with { A = 0.85f },
        });
        if (keys.Count > 1)
        {
            var count = UiKit.Label(keys.Count.ToString(), 15, UiStyle.Heading);
            count.Position = new Vector2(10, 4);
            count.AddThemeConstantOverride("outline_size", 4);
            count.AddThemeColorOverride("font_outline_color", Colors.Black);
            holder.AddChild(count);
        }
        SetDragPreview(holder);
        var data = new Godot.Collections.Dictionary
        {
            ["things"] = new Godot.Collections.Array<int>(keys), ["fitted"] = Fitted, ["kind"] = (int)From.Kind, ["place"] = From.Id, ["trial"] = Trial,
        };
        if (MaterialOf(Key) is { } material && MaterialCatalog.Get(material).Use != MaterialUse.None)
            data[MaterialCell.DragKey] = (int)material; // what a boost cell takes
        return data;
    }

    public override bool _CanDropData(Vector2 atPosition, Variant data) =>
        Dragged(data) is { } dragged && CanAccept?.Invoke(this, dragged) == true;

    public override void _DropData(Vector2 atPosition, Variant data)
    {
        if (Dragged(data) is { } dragged) Accepted?.Invoke(this, dragged);
    }

    /// <summary>What drag data made by <see cref="_GetDragData"/> carries (null: some other drag).</summary>
    public static CellDrag? Dragged(Variant data) =>
        data.VariantType == Variant.Type.Dictionary && data.AsGodotDictionary() is { } dict && dict.ContainsKey("things")
            ? new CellDrag(dict["things"].AsGodotArray().Select(id => id.AsInt32()).ToList(), dict["fitted"].AsBool(),
                new Place((PlaceKind)dict["kind"].AsInt32(), dict["place"].AsInt32()), dict["trial"].AsBool())
            : null;
}
