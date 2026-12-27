using System.Collections.Generic;
using System.Linq;
using Godot;
using SpaceMMO.Client.Economy;
using SpaceMMO.Shared.Economy;
using SpaceMMO.Shared.Industry;
using SpaceMMO.Shared.Protocol;

namespace SpaceMMO.Client.UI;

/// <summary>
/// The "Sökme" tab of the production window: a row for each item model of which some are fitted nowhere, with what the
/// amount set gives back in parts. Taking apart asks for a second press.
/// </summary>
[GlobalClass]
public partial class IndustryDismantlePanel : VBoxContainer
{
    private PlayerHangar _hangar = null!;
    private GridContainer _rows = null!;
    private Label _empty = null!;
    private readonly Dictionary<ItemType, Row> _items = new();
    /// <summary>The model and amount whose button was pressed once (count 0: none).</summary>
    private (ItemType Type, int Count) _asked;

    private sealed record Row(Label Spare, AmountPicker Amount, Label Back, Button Start);

    public override void _Ready()
    {
        AddThemeConstantOverride("separation", 8);
        var note = UiKit.Label($"Bu istasyonda duran eşyayı parçalarına ayırır. Tarifindeki her parçanın %{IndustryRules.DismantlePercent} kadarı geri gelir. "
                               + "Bir gemiye, drona ya da pete takılı eşyalar burada görünmez.", 12, UiStyle.TextDim, wrap: true);
        note.CustomMinimumSize = new Vector2(520, 0);
        AddChild(note);
        var list = UiKit.Column(6);
        _rows = new GridContainer { Columns = 5 };
        _rows.AddThemeConstantOverride("h_separation", 12);
        _rows.AddThemeConstantOverride("v_separation", 6);
        list.AddChild(_rows);
        _empty = UiKit.Label("Bu istasyonda sökülecek eşyan yok.", 12, UiStyle.TextDim);
        list.AddChild(_empty);
        AddChild(UiKit.Scroll(list));
    }

    public void Setup(PlayerHangar hangar) => _hangar = hangar;

    public void Refresh(HangarState state, bool atBase)
    {
        var spare = state.Items.Where(item => item.IsStored && !item.Free && item.At == state.Storage).GroupBy(item => item.Type).ToDictionary(group => group.Key, group => group.Count());
        var shown = ItemCatalog.All.Where(type => spare.ContainsKey(type) && IndustryRules.PartsBack(type).Count > 0).ToList();
        if (!shown.SequenceEqual(_items.Keys)) BuildRows(shown);
        _rows.Visible = shown.Count > 0;
        _empty.Visible = shown.Count == 0;
        foreach (var (type, row) in _items)
        {
            row.Spare.Text = spare[type].ToString("N0");
            row.Amount.Max = spare[type];
            var count = row.Amount.Value;
            row.Back.Text = string.Join("\n", IndustryRules.PartsBack(type).Select(part => $"{part.Count * count:N0} {RefineCatalog.Get(part.Part).Name}"));
            row.Start.Text = _asked == (type, count) ? "Emin misin?" : "Sök";
            row.Start.Disabled = !atBase;
        }
    }

    private void BuildRows(IReadOnlyList<ItemType> shown)
    {
        UiKit.Clear(_rows);
        _items.Clear();
        _asked = default;
        if (shown.Count == 0) return;
        foreach (var title in new[] { "Eşya", "Boşta", "Adet", "Geri gelen", "" }) _rows.AddChild(UiKit.Label(title, 12, UiStyle.TextDim));
        foreach (var type in shown)
        {
            var name = UiKit.Label(ItemCatalog.Get(type).Name, 13, UiStyle.TierColor(type));
            name.CustomMinimumSize = new Vector2(130, 0);
            var spare = UiKit.Label("", 13, UiStyle.Amber);
            var amount = new AmountPicker { Presets = AmountPicker.SellAmounts, UpToMax = true, Max = 1, SizeFlagsVertical = SizeFlags.ShrinkCenter };
            amount.AmountChanged += _ => _hangar?.NotifyChanged();
            var back = UiKit.Label("", 12);
            back.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            var start = UiKit.Button("Sök", () => OnPressed(type, amount.Current()), 28);
            start.CustomMinimumSize = new Vector2(104, 28);
            start.SizeFlagsVertical = SizeFlags.ShrinkCenter;
            foreach (var part in new Control[] { name, spare, amount, back, start }) _rows.AddChild(part);
            _items[type] = new Row(spare, amount, back, start);
        }
    }

    private void OnPressed(ItemType type, int count)
    {
        if (_asked == (type, count))
        {
            _asked = default;
            _hangar.Send(HangarActionType.Dismantle, (int)type, count);
            return;
        }
        _asked = (type, count);
        _hangar.NotifyChanged();
    }
}
