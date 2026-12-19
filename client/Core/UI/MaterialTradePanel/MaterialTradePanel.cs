using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using SpaceMMO.Client.Economy;
using SpaceMMO.Shared.Economy;

namespace SpaceMMO.Client.UI;

/// <summary>
/// Selling materials at a station's trade post: a row for each material in the hold (colour, name, how many, what one
/// fetches, an amount and "Sat"), then "Tümünü Sat" with what all of them fetch. The usual materials are paid in
/// credits; pirate ones in energy, and only at the outpost on 5-2 (elsewhere their rows are dimmed). The server checks
/// that the ship is at a trade post. Shown in the <see cref="TradeWindow"/> and, at a trade post, in the
/// <see cref="MaterialsWindow"/>.
/// </summary>
[GlobalClass]
public partial class MaterialTradePanel : VBoxContainer
{
    /// <summary>Whether it starts with a line and its own heading (in the hold window; the trade window has its title).</summary>
    public bool ShowHeading { get; set; } = true;

    private const float NameWidth = 96f;
    private const float CountWidth = 60f;
    private const float PriceWidth = 92f;

    private PlayerHangar _hangar = null!;
    private Func<bool> _atOutpost = () => false;

    private GridContainer _rows = null!;
    private Button _sellAll = null!;
    private Label _empty = null!;
    /// <summary>What the rows were built for (the materials and whether at the outpost), to rebuild only on a change.</summary>
    private string _builtFor = "";
    private readonly Dictionary<MaterialType, (Label Count, AmountPicker Amount, Button Sell)> _controls = new();

    public override void _Ready()
    {
        AddThemeConstantOverride("separation", 8);
        if (ShowHeading)
        {
            AddChild(new HSeparator());
            AddChild(UiKit.Label("Ticaret Noktası", 14, UiStyle.Heading));
        }
        _rows = new GridContainer { Columns = 5 };
        _rows.AddThemeConstantOverride("h_separation", 10);
        _rows.AddThemeConstantOverride("v_separation", 4);
        AddChild(_rows);
        _empty = UiKit.Label("Satılacak hammadde yok.", 13, UiStyle.TextDim);
        AddChild(_empty);
        _sellAll = UiKit.Button("Tümünü Sat", () => _hangar.SellMaterials(null));
        _sellAll.ClipText = true; // the window keeps its width whatever the sum
        AddChild(_sellAll);
    }

    public void Setup(PlayerHangar hangar, Func<bool> atOutpost)
    {
        _hangar = hangar;
        _atOutpost = atOutpost;
    }

    public void Refresh()
    {
        if (_hangar?.State is not { } state) return;
        var outpost = _atOutpost();
        var held = HangarRules.HeldMaterials(state).ToList();
        var key = $"{outpost}:{string.Join(",", held)}";
        if (key != _builtFor)
        {
            _builtFor = key;
            Build(state, held, outpost);
        }
        foreach (var (type, (count, amount, _)) in _controls)
        {
            var have = state.AllMaterialCount(type);
            count.Text = have.ToString("N0");
            // The amount starts at all that is held and keeps following it until the player picks another.
            var all = amount.Value == amount.Max;
            amount.Max = Math.Max(1, have);
            if (all) amount.Value = amount.Max;
        }
        var (credits, energy) = HangarRules.MaterialsValue(state, outpost);
        var parts = new List<string>();
        if (credits > 0) parts.Add(UiKit.Money(credits, Currency.Credits));
        if (energy > 0) parts.Add($"{energy:N0} Enerji");
        _sellAll.Text = parts.Count > 0 ? $"Tümünü Sat (+{string.Join(", +", parts)})" : "Tümünü Sat";
        _sellAll.Disabled = parts.Count == 0;
        _empty.Visible = held.Count == 0;
    }

    private void Build(HangarState state, IReadOnlyList<MaterialType> held, bool outpost)
    {
        UiKit.Clear(_rows);
        _controls.Clear();
        foreach (var type in held)
        {
            var stats = MaterialCatalog.Get(type);
            var takes = HangarRules.SellsHere(type, outpost);
            // Fixed column widths: the trade window has the same width whatever is in the hold.
            var name = UiKit.Label(stats.Name, 13, MaterialsWindow.ColorOf(type));
            name.TooltipText = MaterialsWindow.Describe(type);
            name.MouseFilter = MouseFilterEnum.Pass;
            name.CustomMinimumSize = new Vector2(NameWidth, 0);
            name.ClipText = true;
            var count = UiKit.Label("", 13, UiStyle.Amber);
            count.CustomMinimumSize = new Vector2(CountWidth, 0);
            count.HorizontalAlignment = HorizontalAlignment.Right;
            count.ClipText = true;
            var price = UiKit.Label(stats.Pirate ? $"{stats.Energy} Enerji" : UiKit.Money(stats.SellPrice, Currency.Credits), 12,
                stats.Pirate ? MaterialsWindow.EnergyColor : UiStyle.TextDim);
            price.CustomMinimumSize = new Vector2(PriceWidth, 0);
            price.ClipText = true;
            var amount = new AmountPicker
            {
                Presets = AmountPicker.SellAmounts, UpToMax = true, Max = Math.Max(1, state.AllMaterialCount(type)),
                CustomMinimumSize = new Vector2(90, 0), Disabled = !takes,
            };
            amount.Value = amount.Max; // all of it unless the player picks less
            var material = type;
            var sell = UiKit.Button("Sat", () => _hangar.SellMaterials(material, amount.Current()), 28);
            sell.Disabled = !takes;
            sell.TooltipText = takes ? "" : "Korsan hammaddeleri yalnızca 5-2'deki karakolda Enerjiye çevrilir.";
            foreach (var part in new Control[] { name, count, price }) part.Modulate = takes ? Colors.White : new Color(1, 1, 1, 0.45f);
            _rows.AddChild(name);
            _rows.AddChild(count);
            _rows.AddChild(price);
            _rows.AddChild(amount);
            _rows.AddChild(sell);
            _controls[type] = (count, amount, sell);
        }
    }
}
