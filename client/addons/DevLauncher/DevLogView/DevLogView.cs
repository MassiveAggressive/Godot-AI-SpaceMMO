#if TOOLS
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Godot;

namespace SpaceMMO.Client.DevLauncher;

/// <summary>
/// The log of the "Sunucu" screen, made to stay open for hours: new lines are added to the text instead of setting it
/// anew, the oldest are dropped, and it follows the newest line only while its end is in sight. Can show one source,
/// only problems, or the lines with a word; the periodic reports are hidden unless asked for.
/// </summary>
[Tool]
public partial class DevLogView : VBoxContainer, ISerializationListener
{
    /// <summary>Lines kept; the oldest go <see cref="TrimLines"/> at a time.</summary>
    private const int MaxLines = 5000;
    private const int TrimLines = 500;

    private static readonly Color Plain = new(0.82f, 0.82f, 0.82f);
    /// <summary>Behind the lines of warnings and errors.</summary>
    private static readonly Color ProblemBack = new(0.95f, 0.45f, 0.4f, 0.14f);

    private TextEdit? _text;
    private OptionButton? _source;
    private CheckBox? _problems;
    private CheckBox? _reports;
    private LineEdit? _search;
    private Button? _toEnd;
    private bool _following = true;
    /// <summary>Where the text was scrolled to when last looked at: further up now means the reader scrolled.</summary>
    private double _lastScroll;
    private int _problemCount;

    private readonly List<DevLogLine> _lines = [];
    /// <summary>Whether each source's last line was a problem, for the lines that continue it.</summary>
    private readonly bool[] _lastProblem = new bool[Enum.GetValues<DevLogSource>().Length];
    /// <summary>The lines while the editor reloads the C# code, which only keeps what Godot can store.</summary>
    private string[] _stored = [];

    private TextEdit Text => DevUi.Get(this, ref _text, "LogText");
    private OptionButton Source => DevUi.Get(this, ref _source, "LogSource");
    private CheckBox Problems => DevUi.Get(this, ref _problems, "LogProblems");
    private CheckBox Reports => DevUi.Get(this, ref _reports, "LogReports");
    private LineEdit Search => DevUi.Get(this, ref _search, "LogSearch");
    private Button ToEnd => DevUi.Get(this, ref _toEnd, "LogToEnd");

    public static DevLogView Create()
    {
        var view = new DevLogView { Name = "Log", SizeFlagsVertical = SizeFlags.ExpandFill };
        var changed = new Callable(view, MethodName.OnFilterChanged);

        var bar = new HFlowContainer(); // wraps in a narrow editor
        var source = new OptionButton { Name = "LogSource", TooltipText = "Kimin yazdıkları görünsün." };
        foreach (var name in new[] { "Bütün kayıtlar", "Panel", "Oyun sunucuları", "Hesap API", "Yük botları", "FPS testi" })
            source.AddItem(name);
        source.Connect(OptionButton.SignalName.ItemSelected, changed);
        bar.AddChild(source);

        var search = new LineEdit
        {
            Name = "LogSearch",
            PlaceholderText = "Ara",
            ClearButtonEnabled = true,
            CustomMinimumSize = new Vector2(220 * DevUi.Scale, 0),
        };
        search.Connect(LineEdit.SignalName.TextChanged, changed);
        bar.AddChild(search);

        var problems = new CheckBox { Name = "LogProblems", Text = "Yalnızca uyarı ve hatalar" };
        problems.Connect(BaseButton.SignalName.Toggled, changed);
        bar.AddChild(problems);
        var reports = new CheckBox
        {
            Name = "LogReports",
            Text = "Ölçümler",
            TooltipText = "Sunucuların ve yük botlarının 10 sn'de bir yazdığı ölçümler. Sunucularınkinin sonuncusu Sunucular sekmesinde.",
        };
        reports.Connect(BaseButton.SignalName.Toggled, changed);
        bar.AddChild(reports);

        bar.AddChild(new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill });
        var toEnd = DevUi.Button("Sona Git", view, MethodName.OnToEnd, "Kayıt yukarı kaydırılınca durur; bu, yeni satırları yeniden izletir.", "LogToEnd");
        toEnd.Disabled = true;
        bar.AddChild(toEnd);
        bar.AddChild(DevUi.Button("Temizle", view, MethodName.OnClear));
        view.AddChild(bar);

        var text = new TextEdit
        {
            Name = "LogText",
            Editable = false,
            SizeFlagsVertical = SizeFlags.ExpandFill,
            WrapMode = TextEdit.LineWrappingMode.Boundary,
            SyntaxHighlighter = Colours(),
        };
        text.AddThemeColorOverride("font_readonly_color", Plain);
        view.AddChild(text);
        return view;
    }

    private static CodeHighlighter Colours()
    {
        var colours = new CodeHighlighter
        {
            NumberColor = Plain, SymbolColor = Plain, FunctionColor = Plain, MemberVariableColor = Plain,
        };
        foreach (var mark in new[] { "ERR", "CRT", "HATA" }) colours.AddKeywordColor(mark, DevUi.Bad);
        colours.AddKeywordColor("WRN", DevUi.Busy);
        colours.AddKeywordColor("Panel", new Color(0.55f, 0.8f, 0.95f));
        return colours;
    }

    /// <summary>Adds one or more whole lines.</summary>
    public void Append(DevLogSource source, string text)
    {
        UpdateFollowing();
        var shown = new StringBuilder();
        var problems = new List<int>();
        var next = Text.GetLineCount() - 1; // the empty line at the end
        foreach (var part in text.Split('\n'))
        {
            var written = part.TrimEnd('\r');
            if (written.Length == 0) continue;
            var line = DevLogLine.Read(source, written, _lastProblem[(int)source]);
            _lastProblem[(int)source] = line.Problem;
            _lines.Add(line);
            if (line.Problem) _problemCount++;
            if (!Matches(line)) continue;
            shown.Append(written).Append('\n');
            if (line.Problem) problems.Add(next);
            next++;
        }
        if (shown.Length > 0) Text.InsertText(shown.ToString(), Text.GetLineCount() - 1, 0);
        foreach (var line in problems) Text.SetLineBackgroundColor(line, ProblemBack);
        if (_lines.Count > MaxLines + TrimLines) DropOldest(_lines.Count - MaxLines);
        if (shown.Length > 0)
        {
            Text.ClearUndoHistory(); // it would keep every line ever written
            if (_following) ScrollToEnd();
        }
        ShowProblemCount();
    }

    private void DropOldest(int count)
    {
        var shown = _lines.Take(count).Count(Matches);
        _problemCount -= _lines.Take(count).Count(line => line.Problem);
        _lines.RemoveRange(0, count);
        if (shown == 0) return;
        var top = Text.GetFirstVisibleLine();
        Text.RemoveText(0, 0, shown, 0);
        Text.ClearUndoHistory();
        _lastScroll = 0;
        if (!_following) Text.SetLineAsFirstVisible(Math.Max(0, top - shown)); // the lines being read stay in place
    }

    private bool Matches(DevLogLine line) =>
        (Source.Selected <= 0 || Source.Selected - 1 == (int)line.Source) &&
        (Reports.ButtonPressed || !line.IsReport) &&
        (!Problems.ButtonPressed || line.Problem) &&
        (Search.Text.Length == 0 || line.Text.Contains(Search.Text, StringComparison.CurrentCultureIgnoreCase));

    /// <summary>Any of the filters; which value it has now is asked from the control.</summary>
    public void OnFilterChanged(Variant _) => ShowMatching();

    private void ShowMatching()
    {
        var lines = _lines.Where(Matches).ToList();
        Text.Text = string.Concat(lines.Select(line => line.Text + "\n"));
        for (var i = 0; i < lines.Count; i++)
            if (lines[i].Problem) Text.SetLineBackgroundColor(i, ProblemBack);
        _lastScroll = 0;
        Text.ClearUndoHistory();
        ScrollToEnd();
    }

    /// <summary>
    /// Called regularly: notices whether the reader scrolled away from the end or back to it. The text only knows its
    /// new height once drawn, so a scroll to the end just after adding lines may fall short; it is then repeated here.
    /// </summary>
    public void UpdateFollowing()
    {
        if (!Text.IsVisibleInTree()) return;
        var atEnd = Text.GetLastFullVisibleLine() >= Text.GetLineCount() - 2;
        if (!atEnd && _following && Text.ScrollVertical >= _lastScroll) ScrollToEnd();
        else _following = atEnd;
        ToEnd.Disabled = _following;
        _lastScroll = Text.ScrollVertical;
    }

    public void OnToEnd() => ScrollToEnd();

    public void OnClear()
    {
        _lines.Clear();
        _problemCount = 0;
        ShowMatching();
        ShowProblemCount();
    }

    private void ScrollToEnd()
    {
        _following = true;
        ToEnd.Disabled = true;
        Text.SetLineAsLastVisible(Text.GetLineCount() - 1);
    }

    private void ShowProblemCount() =>
        Problems.Text = _problemCount == 0 ? "Yalnızca uyarı ve hatalar" : $"Yalnızca uyarı ve hatalar ({_problemCount} satır)";

    public void OnBeforeSerialize() =>
        _stored = [.. _lines.Select(line => $"{(int)line.Source}{(line.Problem ? '!' : ' ')}{line.Text}")];

    public void OnAfterDeserialize()
    {
        _lines.Clear();
        _lines.AddRange(_stored.Select(line => new DevLogLine((DevLogSource)(line[0] - '0'), line[2..], line[1] == '!')));
        _stored = [];
    }
}
#endif
