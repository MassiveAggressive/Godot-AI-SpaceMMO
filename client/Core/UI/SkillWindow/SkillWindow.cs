using System.Collections.Generic;
using System.Linq;
using Godot;
using SpaceMMO.Client.Economy;
using SpaceMMO.Shared.Progression;

namespace SpaceMMO.Client.UI;

/// <summary>
/// Skills (V), a rough first draft: a column for each branch (fighting, mining, engineering) with its points, the
/// progress towards the next point and how it is earned, and its skills (<see cref="SkillCatalog"/>) with their level
/// and a button that raises one with the branch's points.
/// </summary>
[GlobalClass]
public partial class SkillWindow : HudWindow
{
    private PlayerHangar _hangar = null!;
    private Label _message = null!;
    private readonly Dictionary<SkillTree, (Label Points, ProgressBar Bar, Label Progress)> _trees = new();
    private readonly Dictionary<SkillType, (Label Level, Button Learn)> _skills = new();

    public override void _Ready()
    {
        base._Ready();
        var column = UiKit.Column(8);
        Frame.GetNode<Control>("Body").AddChild(column);
        var row = UiKit.Row(8);
        foreach (var tree in SkillCatalog.Trees) row.AddChild(MakeTree(tree));
        column.AddChild(row);
        _message = UiKit.Label("", 13, UiStyle.Bad, wrap: true);
        column.AddChild(_message);
    }

    /// <summary>How a branch's points are earned.</summary>
    private static string Earned(SkillTree tree) => tree switch
    {
        SkillTree.Combat => $"Her {SkillCatalog.ProgressPerPoint(tree)} yaratık bir puan (boss 4, uber 8 sayılır).",
        SkillTree.Mining => $"Toplanan her {SkillCatalog.ProgressPerPoint(tree)} birim hammadde bir puan.",
        _ => $"Her {SkillCatalog.ProgressPerPoint(tree)} yükseltme bir puan.",
    };

    private Control MakeTree(SkillTree tree)
    {
        var column = UiKit.Column(6);
        column.CustomMinimumSize = new Vector2(220, 0);
        column.AddChild(UiKit.Label(SkillCatalog.TreeName(tree), 17, UiStyle.Heading));
        var points = UiKit.Label("", 14, UiStyle.Amber);
        column.AddChild(points);
        var (bar, progress) = UiKit.TextBar(UiStyle.Accent, 14, 11);
        column.AddChild(bar);
        column.AddChild(UiKit.Label(Earned(tree), 12, UiStyle.TextDim, wrap: true));
        _trees[tree] = (points, bar, progress);

        foreach (var skill in SkillCatalog.In(tree))
        {
            var stats = SkillCatalog.Get(skill);
            var box = UiKit.Column(3);
            var head = UiKit.Row(6);
            var name = UiKit.Label(stats.Name, 14, UiStyle.Text);
            name.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            var level = UiKit.Label("", 13, UiStyle.Amber);
            head.AddChild(name);
            head.AddChild(level);
            box.AddChild(head);
            box.AddChild(UiKit.Label(stats.Effect, 12, UiStyle.TextDim, wrap: true));
            var learn = UiKit.Button("", () =>
            {
                _message.Text = "";
                _hangar.LearnSkill(skill);
            }, 28);
            box.AddChild(learn);
            _skills[skill] = (level, learn);
            column.AddChild(UiKit.Inset(box, 8));
        }
        return UiKit.Inset(column, 8);
    }

    public void Setup(PlayerHangar hangar)
    {
        _hangar = hangar;
        _hangar.Changed += Refresh;
        _hangar.Refused += ShowMessage;
    }

    public override void _ExitTree()
    {
        base._ExitTree();
        if (_hangar is null) return;
        _hangar.Changed -= Refresh;
        _hangar.Refused -= ShowMessage;
    }

    protected override void OnOpened()
    {
        _message.Text = "";
        Refresh();
    }

    private void ShowMessage(string message)
    {
        if (Visible) _message.Text = message;
    }

    private void Refresh()
    {
        if (!Visible || _hangar?.State is not { } state) return;
        var skills = state.Skills;
        foreach (var (tree, (points, bar, progress)) in _trees)
        {
            var per = SkillCatalog.ProgressPerPoint(tree);
            points.Text = $"{skills.PointsIn(tree)} puan";
            UiKit.SetBar(bar, skills.ProgressIn(tree), per);
            progress.Text = $"Sonraki puan: {skills.ProgressIn(tree)} / {per}";
        }
        foreach (var (skill, (level, learn)) in _skills)
        {
            var now = skills.Level(skill);
            level.Text = $"{now} / {SkillCatalog.MaxLevel}";
            var maxed = now >= SkillCatalog.MaxLevel;
            var cost = SkillCatalog.Cost(now + 1);
            learn.Text = maxed ? "En yüksek seviye" : $"Geliştir ({cost} puan)";
            learn.Disabled = maxed || skills.PointsIn(SkillCatalog.Get(skill).Tree) < cost;
        }
    }
}
