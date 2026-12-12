using Godot;
using SpaceMMO.Client.Net;
using SpaceMMO.Client.Settings;
using SpaceMMO.Client.Social;
using SpaceMMO.Shared.Protocol;
using SpaceMMO.Shared.Social;

namespace SpaceMMO.Client.UI;

/// <summary>
/// Chat: the messages of every channel in one log (each in its own color), a channel picker and the input line.
/// Enter starts typing and sends; Esc stops typing. While the input has focus it takes the keys, so the game's
/// shortcuts do not fire. <c>/w Name message</c> writes privately, <c>/r message</c> answers the last private
/// message. The send button does what Enter does, for touch screens. The X button, the HUD's chat button and C
/// hide and show it (remembered in <see cref="ClientSettings"/>); Enter shows it again too.
/// </summary>
[GlobalClass]
public partial class ChatPanel : PanelContainer
{
    private const int MaxLines = 150;

    private static readonly ChatChannel[] PickerChannels =
        { ChatChannel.Map, ChatChannel.Global, ChatChannel.Group, ChatChannel.Clan };

    [Export] public RichTextLabel Log { get; set; } = null!;
    [Export] public OptionButton ChannelPicker { get; set; } = null!;
    [Export] public LineEdit Input { get; set; } = null!;
    [Export] public Button SendButton { get; set; } = null!;
    [Export] public Button CloseButton { get; set; } = null!;

    private PlayerSocial _social = null!;
    private int _lines;

    public override void _Ready()
    {
        foreach (var channel in PickerChannels) ChannelPicker.AddItem(ChannelName(channel));
        ChannelPicker.Selected = 0;
        Input.MaxLength = SocialRules.MaxChatLength + 40; // room for "/w Name "
        Input.PlaceholderText = "Yazmak için Enter";
        Input.TextSubmitted += Submit;
        Input.GuiInput += OnInputGui;
        SendButton.Pressed += () => Submit(Input.Text);
        CloseButton.Pressed += () => Shown = false;
        NetworkClient.Instance.ChatReceived += OnChat;
    }

    public override void _ExitTree() => NetworkClient.Instance.ChatReceived -= OnChat;

    public void Setup(PlayerSocial social) => _social = social;

    /// <summary>Whether the player wants the chat; it shows only in game.</summary>
    public bool Shown
    {
        get => ClientSettings.ChatShown;
        set
        {
            ClientSettings.ChatShown = value;
            if (!value) Input.ReleaseFocus();
        }
    }

    public override void _Process(double delta) =>
        Visible = Shown && NetworkClient.Instance.CurrentState == NetworkClient.State.InGame;

    public override void _UnhandledKeyInput(InputEvent @event)
    {
        if (@event is not InputEventKey { Pressed: true, Echo: false } key) return;
        if (key.Keycode is not (Key.Enter or Key.KpEnter)) return;
        // Enter also brings a hidden chat back (the HUD is hidden on the login screen, so it does nothing there).
        if (NetworkClient.Instance.CurrentState != NetworkClient.State.InGame || GetParentControl()?.IsVisibleInTree() == false)
            return;
        Shown = true;
        Visible = true;
        Input.GrabFocus();
        GetViewport().SetInputAsHandled();
    }

    /// <summary>Starts a private message to <paramref name="name"/> (the friends list's message button).</summary>
    public void StartWhisper(string name)
    {
        Input.Text = $"/w {name} ";
        Input.GrabFocus();
        Input.CaretColumn = Input.Text.Length;
    }

    private void OnInputGui(InputEvent @event)
    {
        if (@event is InputEventKey { Pressed: true, Keycode: Key.Escape })
        {
            Input.ReleaseFocus();
            Input.AcceptEvent();
        }
    }

    private void Submit(string text)
    {
        Input.Text = "";
        Input.ReleaseFocus();
        text = text.Trim();
        if (text.Length == 0) return;

        var channel = PickerChannels[Mathf.Clamp(ChannelPicker.Selected, 0, PickerChannels.Length - 1)];
        var target = "";
        if (text.StartsWith("/w ") || text.StartsWith("/W "))
        {
            var rest = text[3..].TrimStart();
            var space = rest.IndexOf(' ');
            if (space <= 0)
            {
                AddLine("[color=#ffcc88]Kullanım: /w Ad mesaj[/color]");
                return;
            }
            channel = ChatChannel.Private;
            target = rest[..space];
            text = rest[(space + 1)..];
        }
        else if (text.StartsWith("/r ") || text.StartsWith("/R "))
        {
            if (_social.LastWhisperFrom.Length == 0)
            {
                AddLine("[color=#ffcc88]Cevap verilecek özel mesaj yok.[/color]");
                return;
            }
            channel = ChatChannel.Private;
            target = _social.LastWhisperFrom;
            text = text[3..];
        }
        else if (text.StartsWith('/'))
        {
            AddLine("[color=#ffcc88]Komutlar: /w Ad mesaj (özel), /r mesaj (son özel mesaja cevap).[/color]");
            return;
        }

        text = SocialRules.CleanChat(text);
        if (text.Length == 0) return;
        NetworkClient.Instance.Send(new ChatSendPacket(channel, target, text));
    }

    private void OnChat(ChatMessagePacket message)
    {
        var color = ChannelColor(message.Channel);
        var text = Escape(message.Text);
        string line;
        if (message.Channel == ChatChannel.System)
            line = $"[color={color}]{text}[/color]";
        else if (message.Channel == ChatChannel.Private)
            line = _social.IsMe(message.From)
                ? $"[color={color}][Özel] → {Escape(message.To)}: {text}[/color]"
                : $"[color={color}][Özel] {Escape(message.From)}: {text}[/color]";
        else
            line = $"[color={color}][{ChannelName(message.Channel)}] [b]{Escape(message.From)}[/b]: {text}[/color]";
        AddLine(line);
    }

    private void AddLine(string bbcode)
    {
        if (_lines >= MaxLines)
        {
            Log.RemoveParagraph(0);
            _lines--;
        }
        if (_lines > 0) Log.Newline();
        Log.AppendText(bbcode);
        _lines++;
    }

    private static string Escape(string text) => text.Replace("[", "[lb]");

    private static string ChannelName(ChatChannel channel) => channel switch
    {
        ChatChannel.Global => "Genel",
        ChatChannel.Map => "Harita",
        ChatChannel.Group => "Grup",
        ChatChannel.Clan => "Klan",
        ChatChannel.Private => "Özel",
        _ => "Sistem",
    };

    private static string ChannelColor(ChatChannel channel) => channel switch
    {
        ChatChannel.Global => "#e8eef8",
        ChatChannel.Map => "#9fd8ff",
        ChatChannel.Group => "#ff8de6",
        ChatChannel.Clan => "#8dffb0",
        ChatChannel.Private => "#d9a6ff",
        _ => "#ffd970",
    };
}
