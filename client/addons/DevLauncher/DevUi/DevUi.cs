#if TOOLS
using System;
using Godot;

namespace SpaceMMO.Client.DevLauncher;

/// <summary>
/// What the parts of the "Sunucu" screen share: colours, buttons connected by method name (lambdas do not survive the
/// editor's C# reload) and finding a control again after one.
/// </summary>
public static class DevUi
{
    public static readonly Color Good = new(0.45f, 0.85f, 0.5f);
    public static readonly Color Busy = new(0.95f, 0.78f, 0.35f);
    public static readonly Color Bad = new(0.95f, 0.45f, 0.4f);
    public static readonly Color Dim = new(0.6f, 0.6f, 0.6f);

    public static float Scale => EditorInterface.Singleton.GetEditorScale();

    public static Button Button(string text, GodotObject target, StringName method, string tooltip = "", string name = "")
    {
        var button = new Button { Text = text, TooltipText = tooltip };
        if (name.Length > 0) button.Name = name;
        button.Connect(BaseButton.SignalName.Pressed, new Callable(target, method));
        return button;
    }

    /// <summary>A table with headings whose last column takes the space that is left.</summary>
    public static Tree Table(string name, params (string Title, int Width)[] columns)
    {
        var tree = new Tree
        {
            Name = name,
            Columns = columns.Length,
            ColumnTitlesVisible = true,
            HideRoot = true,
            SelectMode = Tree.SelectModeEnum.Row,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill,
        };
        for (var column = 0; column < columns.Length; column++)
        {
            tree.SetColumnTitle(column, columns[column].Title);
            tree.SetColumnTitleAlignment(column, HorizontalAlignment.Left);
            tree.SetColumnExpand(column, column == columns.Length - 1);
            tree.SetColumnClipContent(column, true);
            tree.SetColumnCustomMinimumWidth(column, (int)(columns[column].Width * Scale));
        }
        tree.CreateItem();
        return tree;
    }

    public static Label Hint(string text) => new()
    {
        Text = text,
        AutowrapMode = TextServer.AutowrapMode.WordSmart,
        SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
        SelfModulate = Dim,
    };

    /// <summary>The control in <paramref name="field"/>, looked up by name if a C# reload emptied the field.</summary>
    public static T Get<T>(Node root, ref T? field, string name) where T : Node
    {
        if (!GodotObject.IsInstanceValid(field)) field = (T)root.FindChild(name, true, false);
        return field!;
    }

    /// <summary>How long ago, to the minute, so that a table does not change every second.</summary>
    public static string Since(DateTime started)
    {
        var time = DateTime.Now - started;
        if (time.TotalMinutes < 1) return "< 1 dk";
        return time.TotalHours < 1 ? $"{time.Minutes} dk" : $"{(int)time.TotalHours} sa {time.Minutes} dk";
    }
}
#endif
