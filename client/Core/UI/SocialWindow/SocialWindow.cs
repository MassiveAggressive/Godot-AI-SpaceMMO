using System;
using Godot;
using SpaceMMO.Client.Social;
using SpaceMMO.Shared.Social;
using SpaceMMO.Shared.World;

namespace SpaceMMO.Client.UI;

/// <summary>
/// The "Sosyal" window (O): the group (members, invite, kick, leave), the clan (create; members, invite, kick,
/// leave, disband) and the friends list (online and where; message, remove, add). Every button sends a command; the
/// server answers with the new state (the window redraws) or a notice saying why not.
/// </summary>
[GlobalClass]
public partial class SocialWindow : PanelContainer
{
    private static readonly Color OnlineColor = new(0.6f, 1f, 0.6f);
    private static readonly Color OfflineColor = new(0.6f, 0.62f, 0.7f);

    [Export] public Button CloseButton { get; set; } = null!;
    [Export] public TabContainer Tabs { get; set; } = null!;
    [Export] public VBoxContainer GroupTab { get; set; } = null!;
    [Export] public VBoxContainer ClanTab { get; set; } = null!;
    [Export] public VBoxContainer FriendsTab { get; set; } = null!;

    private PlayerSocial _social = null!;
    private ChatPanel _chat = null!;

    private Label _groupInfo = null!;
    private VBoxContainer _groupMembers = null!;
    private LineEdit _groupInviteName = null!;
    private Button _groupLeave = null!;

    private Label _clanInfo = null!;
    private VBoxContainer _clanMembers = null!;
    private Control _clanCreateRow = null!;
    private LineEdit _clanName = null!;
    private LineEdit _clanTag = null!;
    private Control _clanInviteRow = null!;
    private LineEdit _clanInviteName = null!;
    private Button _clanLeave = null!;
    private Button _clanDisband = null!;
    private bool _disbandArmed;

    private VBoxContainer _friendList = null!;
    private LineEdit _friendName = null!;

    public override void _Ready()
    {
        CloseButton.Pressed += Close;
        Visible = false;

        _groupInfo = AddLabel(GroupTab);
        _groupMembers = AddList(GroupTab);
        (_groupInviteName, _) = AddNameRow(GroupTab, "Pilot adı", "Gruba Davet Et",
            name => _social.Do(SocialActionType.GroupInvite, name));
        _groupLeave = AddButton(GroupTab, "Gruptan Ayrıl", () => _social.Do(SocialActionType.GroupLeave));

        _clanInfo = AddLabel(ClanTab);
        _clanMembers = AddList(ClanTab);
        var create = new HBoxContainer();
        create.AddThemeConstantOverride("separation", 6);
        _clanName = new LineEdit
        {
            PlaceholderText = "Klan adı (3-20)", MaxLength = SocialRules.MaxClanNameLength,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
        };
        _clanTag = new LineEdit
        {
            PlaceholderText = "Etiket", MaxLength = SocialRules.MaxClanTagLength, CustomMinimumSize = new Vector2(80, 0),
        };
        var createButton = NewButton("Klan Kur", () =>
            _social.Do(SocialActionType.ClanCreate, _clanName.Text, _clanTag.Text.ToUpperInvariant()));
        create.AddChild(_clanName);
        create.AddChild(_clanTag);
        create.AddChild(createButton);
        ClanTab.AddChild(create);
        _clanCreateRow = create;
        (_clanInviteName, _clanInviteRow) = AddNameRow(ClanTab, "Pilot adı", "Klana Davet Et",
            name => _social.Do(SocialActionType.ClanInvite, name));
        var clanButtons = new HBoxContainer();
        clanButtons.AddThemeConstantOverride("separation", 8);
        ClanTab.AddChild(clanButtons);
        _clanLeave = NewButton("Klandan Ayrıl", () => _social.Do(SocialActionType.ClanLeave));
        _clanDisband = NewButton("Klanı Dağıt", OnDisbandPressed);
        clanButtons.AddChild(_clanLeave);
        clanButtons.AddChild(_clanDisband);

        _friendList = AddList(FriendsTab);
        (_friendName, _) = AddNameRow(FriendsTab, "Pilot adı", "Arkadaş Ekle",
            name => _social.Do(SocialActionType.FriendAdd, name));
    }

    public void Setup(PlayerSocial social, ChatPanel chat)
    {
        _social = social;
        _chat = chat;
        _social.Changed += Refresh;
    }

    public override void _ExitTree()
    {
        if (_social is not null) _social.Changed -= Refresh;
    }

    public void Toggle()
    {
        if (Visible) Close();
        else Open();
    }

    public void Open(int tab = -1)
    {
        if (tab >= 0 && tab < Tabs.GetTabCount()) Tabs.CurrentTab = tab;
        Visible = true;
        _disbandArmed = false;
        Refresh();
    }

    public void Close()
    {
        Visible = false;
        GetViewport().GuiReleaseFocus();
    }

    private void Refresh()
    {
        if (!Visible) return;
        var state = _social.State;
        RefreshGroup(state);
        RefreshClan(state);
        RefreshFriends(state);
    }

    private void RefreshGroup(SocialState state)
    {
        Clear(_groupMembers);
        var leader = state.IsGroupLeader(MyName(state));
        _groupInfo.Text = state.InGroup
            ? $"Grup ({state.Group.Count}/{SocialRules.MaxGroupSize}) · Lider: {state.GroupLeader}"
            : "Bir grupta değilsin. Kendi fraksiyonundan çevrimiçi bir pilotu davet et; kabul ederse grup kurulur.";
        foreach (var member in state.Group)
        {
            var isLeader = member.Name == state.GroupLeader;
            var row = MemberRow(_groupMembers, (isLeader ? "★ " : "") + member.Name, member);
            if (leader && !_social.IsMe(member.Name))
                row.AddChild(NewButton("At", () => _social.Do(SocialActionType.GroupKick, member.Name)));
        }
        _groupInviteName.GetParent<Control>().Visible = !state.InGroup || leader;
        _groupLeave.Visible = state.InGroup;
    }

    private void RefreshClan(SocialState state)
    {
        Clear(_clanMembers);
        var leader = state.InClan && state.ClanRole == ClanRole.Leader;
        _clanInfo.Text = state.InClan
            ? $"[{state.ClanTag}] {state.ClanName} · {state.Clan.Count}/{SocialRules.MaxClanSize} üye · " +
              $"Rolün: {(leader ? "Lider" : "Üye")}"
            : "Bir klanda değilsin. Klan kurabilir ya da bir liderin davetini kabul edebilirsin.\n" +
              "Etiket 2-4 büyük harf veya rakamdır ve gemi adının önünde görünür.";
        foreach (var member in state.Clan)
        {
            var row = MemberRow(_clanMembers, (member.Role == ClanRole.Leader ? "★ " : "") + member.Name, member);
            if (leader && !_social.IsMe(member.Name))
                row.AddChild(NewButton("At", () => _social.Do(SocialActionType.ClanKick, member.Name)));
        }
        _clanCreateRow.Visible = !state.InClan;
        _clanInviteRow.Visible = leader;
        _clanLeave.Visible = state.InClan;
        _clanDisband.Visible = leader;
        _clanDisband.Text = _disbandArmed ? "Emin misin? Dağıt" : "Klanı Dağıt";
    }

    private void RefreshFriends(SocialState state)
    {
        Clear(_friendList);
        if (state.Friends.Count == 0)
        {
            _friendList.AddChild(new Label { Text = "Listen boş. Bir pilotun adını yazıp ekle.", Modulate = OfflineColor });
            return;
        }
        foreach (var friend in state.Friends)
        {
            var row = MemberRow(_friendList, friend.Name, friend);
            if (friend.Online) row.AddChild(NewButton("Mesaj", () => _chat.StartWhisper(friend.Name)));
            row.AddChild(NewButton("Sil", () => _social.Do(SocialActionType.FriendRemove, friend.Name)));
        }
    }

    private void OnDisbandPressed()
    {
        if (!_disbandArmed)
        {
            _disbandArmed = true;
            _clanDisband.Text = "Emin misin? Dağıt";
            return;
        }
        _disbandArmed = false;
        _social.Do(SocialActionType.ClanDisband);
    }

    /// <summary>The player's own name, as the server spells it in the lists.</summary>
    private string MyName(SocialState state)
    {
        foreach (var member in state.Group)
            if (_social.IsMe(member.Name)) return member.Name;
        return "";
    }

    private static HBoxContainer MemberRow(VBoxContainer list, string title, SocialMember member)
    {
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 8);
        row.AddChild(new Label
        {
            Text = title, SizeFlagsHorizontal = SizeFlags.ExpandFill, ClipText = true,
        });
        row.AddChild(new Label
        {
            Text = member.Online ? MapCatalog.Find(member.MapId)?.Name ?? "Çevrimiçi" : "Çevrimdışı",
            Modulate = member.Online ? OnlineColor : OfflineColor,
            CustomMinimumSize = new Vector2(150, 0),
        });
        list.AddChild(row);
        return row;
    }

    private static Label AddLabel(VBoxContainer parent)
    {
        var label = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart };
        label.AddThemeColorOverride("font_color", new Color(0.75f, 0.88f, 1f));
        parent.AddChild(label);
        return label;
    }

    private static VBoxContainer AddList(VBoxContainer parent)
    {
        var scroll = new ScrollContainer
        {
            SizeFlagsVertical = SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
            CustomMinimumSize = new Vector2(0, 140),
        };
        var list = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        list.AddThemeConstantOverride("separation", 4);
        scroll.AddChild(list);
        parent.AddChild(scroll);
        return list;
    }

    /// <summary>A name field with a button that runs <paramref name="act"/> with the name (Enter does too).</summary>
    private static (LineEdit Field, Control Row) AddNameRow(VBoxContainer parent, string placeholder, string buttonText,
        Action<string> act)
    {
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 6);
        var field = new LineEdit
        {
            PlaceholderText = placeholder, MaxLength = 32, SizeFlagsHorizontal = SizeFlags.ExpandFill,
        };
        void Submit()
        {
            var name = field.Text.Trim();
            if (name.Length == 0) return;
            act(name);
            field.Text = "";
        }
        field.TextSubmitted += _ => Submit();
        row.AddChild(field);
        row.AddChild(NewButton(buttonText, Submit));
        parent.AddChild(row);
        return (field, row);
    }

    private static Button AddButton(VBoxContainer parent, string text, Action pressed)
    {
        var button = NewButton(text, pressed);
        button.SizeFlagsHorizontal = SizeFlags.ShrinkBegin;
        parent.AddChild(button);
        return button;
    }

    private static Button NewButton(string text, Action pressed)
    {
        var button = new Button { Text = text, FocusMode = FocusModeEnum.None, CustomMinimumSize = new Vector2(0, 34) };
        button.Pressed += pressed;
        return button;
    }

    private static void Clear(Node list)
    {
        foreach (var child in list.GetChildren()) child.QueueFree();
    }
}
