using Godot;
using SpaceMMO.Client.Net;
using SpaceMMO.Client.Social;
using SpaceMMO.Shared.Social;

namespace SpaceMMO.Client.UI;

/// <summary>
/// The invitations waiting for an answer, each with accept and decline buttons; an invitation disappears when
/// answered or after a minute.
/// </summary>
[GlobalClass]
public partial class InvitePanel : VBoxContainer
{
    private PlayerSocial _social = null!;

    public void Setup(PlayerSocial social)
    {
        _social = social;
        _social.InvitesChanged += Refresh;
        Refresh();
    }

    public override void _ExitTree()
    {
        if (_social is not null) _social.InvitesChanged -= Refresh;
    }

    public override void _Process(double delta) =>
        Visible = _social is not null && _social.Invites.Count > 0
                                      && NetworkClient.Instance.CurrentState == NetworkClient.State.InGame;

    private void Refresh()
    {
        foreach (var child in GetChildren()) child.QueueFree();
        foreach (var invite in _social.Invites)
        {
            var panel = new PanelContainer();
            panel.AddThemeStyleboxOverride("panel", UiStyle.Floating(10, 6, UiStyle.Accent with { A = 0.6f }));
            var box = new VBoxContainer();
            box.AddChild(new Label
            {
                Text = invite.Kind == InviteKind.Group
                    ? $"{invite.From} seni grubuna davet ediyor."
                    : $"{invite.From} seni {invite.ClanName} klanına davet ediyor.",
                AutowrapMode = TextServer.AutowrapMode.WordSmart,
            });
            var buttons = new HBoxContainer();
            buttons.AddThemeConstantOverride("separation", 8);
            var accept = new Button { Text = "Kabul", FocusMode = FocusModeEnum.None, CustomMinimumSize = new Vector2(90, 26) };
            var decline = new Button { Text = "Reddet", FocusMode = FocusModeEnum.None, CustomMinimumSize = new Vector2(90, 26) };
            accept.Pressed += () => _social.Answer(invite, accept: true);
            decline.Pressed += () => _social.Answer(invite, accept: false);
            buttons.AddChild(accept);
            buttons.AddChild(decline);
            box.AddChild(buttons);
            panel.AddChild(box);
            AddChild(panel);
        }
    }
}
