using System.Collections.Generic;
using System.Linq;
using Godot;
using SpaceMMO.Client.Economy;
using SpaceMMO.Shared.Economy;
using SpaceMMO.Shared.Industry;
using SpaceMMO.Shared.Protocol;
using SpaceMMO.Shared.World;

namespace SpaceMMO.Client.UI;

/// <summary>
/// The "İşler" tab of the production window: a row for each job (what it builds, a bar with the time left, collect or
/// call off, both only at the base it is at), and one button that collects everything finished here. Calling off asks for a second press.
/// </summary>
[GlobalClass]
public partial class IndustryJobsPanel : VBoxContainer
{
    private PlayerHangar _hangar = null!;
    private VBoxContainer _rows = null!;
    private Label _empty = null!;
    private Label _slots = null!;
    private Button _collectAll = null!;
    private readonly Dictionary<int, JobRow> _jobs = new();
    /// <summary>The job whose cancel button was pressed once (0: none).</summary>
    private int _askedCancel;

    private sealed record JobRow(ProgressBar Bar, Label Left, Button Collect, Button Cancel);

    public override void _Ready()
    {
        AddThemeConstantOverride("separation", 8);
        var list = UiKit.Column(8);
        _rows = UiKit.Column(8);
        list.AddChild(_rows);
        _empty = UiKit.Label("Süren iş yok. Üret ya da Planlar sekmesinden bir iş başlat; oyundan çıksan da sürer.", 12, UiStyle.TextDim);
        list.AddChild(_empty);
        AddChild(UiKit.Scroll(list));
        var bottom = UiKit.Row(10);
        _slots = UiKit.Label("", 13, UiStyle.TextDim);
        _slots.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        bottom.AddChild(_slots);
        _collectAll = UiKit.Button("Buradakileri Teslim Al", () => _hangar.Send(HangarActionType.CollectJobs, 0));
        bottom.AddChild(_collectAll);
        AddChild(bottom);
    }

    public void Setup(PlayerHangar hangar) => _hangar = hangar;

    public void Refresh(HangarState state, bool atBase)
    {
        if (!state.Jobs.Select(job => job.Id).SequenceEqual(_jobs.Keys)) BuildRows(state);
        _empty.Visible = state.Jobs.Count == 0;
        foreach (var job in state.Jobs)
        {
            var row = _jobs[job.Id];
            UiKit.SetBar(row.Bar, job.DurationMs - job.LeftMs, job.DurationMs);
            row.Left.Text = job.IsDone ? "Hazır" : IndustryBuildPanel.Time(job.LeftMs);
            var here = atBase && job.Station == state.Station;
            row.Collect.Disabled = !here || !job.IsDone;
            row.Collect.TooltipText = here ? "" : $"{MapCatalog.Get(job.Station).Name} istasyonunda teslim alınır.";
            row.Cancel.Disabled = !here;
            row.Cancel.Text = _askedCancel == job.Id ? "Emin misin?" : "İptal Et";
        }
        _slots.Text = $"Üretim: {state.Jobs.Count(job => job.IsBuild)} / {IndustryRules.JobSlots(state)}     "
                      + $"Araştırma ve kopyalama: {state.Jobs.Count(job => !job.IsBuild)} / {IndustryRules.ResearchSlots}";
        _collectAll.Disabled = !atBase || !state.Jobs.Exists(job => job.IsDone && job.Station == state.Station);
    }

    private void BuildRows(HangarState state)
    {
        UiKit.Clear(_rows);
        _jobs.Clear();
        _askedCancel = 0;
        foreach (var job in state.Jobs)
        {
            var id = job.Id;
            var (icon, tint) = IndustryBuildPanel.Look(job.Product);
            var row = UiKit.Row(8);
            row.AddChild(new TextureRect
            {
                Texture = UiStyle.Icon(icon),
                Modulate = tint,
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                CustomMinimumSize = new Vector2(28, 28),
            });
            var middle = UiKit.Column(3);
            middle.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            middle.AddChild(UiKit.Label($"{IndustryBuildPanel.Text(job)} · {MapCatalog.Get(job.Station).Name} istasyonu", 14));
            var (bar, left) = UiKit.TextBar(UiStyle.Accent, 16, 11);
            middle.AddChild(bar);
            row.AddChild(middle);
            var collect = UiKit.Button("Teslim Al", () => _hangar.Send(HangarActionType.CollectJobs, id), 30);
            var cancel = UiKit.Button("İptal Et", () => OnCancelPressed(id), 30);
            cancel.CustomMinimumSize = new Vector2(104, 30);
            cancel.TooltipText = job.IsBuild ? "Parçalar geri gelir, iş ücreti gelmez." : "İş ücreti geri gelmez.";
            row.AddChild(collect);
            row.AddChild(cancel);
            _rows.AddChild(row);
            _jobs[id] = new JobRow(bar, left, collect, cancel);
        }
    }

    private void OnCancelPressed(int job)
    {
        if (_askedCancel == job)
        {
            _askedCancel = 0;
            _hangar.Send(HangarActionType.CancelJob, job);
            return;
        }
        _askedCancel = job;
        _hangar.NotifyChanged();
    }
}
