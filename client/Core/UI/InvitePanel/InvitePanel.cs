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
            panel.AddThemeStyleboxOverride("panel", new StyleBoxFlat
            {
                BgColor = new Color(0.06f, 0.05f, 0.12f, 0.9f),
                BorderColor = new Color(1f, 0.5f, 0.9f, 0.7f),
                BorderWidthLeft = 1, BorderWidthTop = 1, BorderWidthRight = 1, BorderWidthBottom = 1,
                CornerRadiusTopLeft = 4, CornerRadiusTopRight = 4, CornerRadiusBottomLeft = 4,
                CornerRadiusBottomRight = 4,
                ContentMarginLeft = 10, ContentMarginRight = 10, ContentMarginTop = 6, ContentMarginBottom = 6,
            });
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
            var accept = new Button { Text = "Kabul", FocusMode = FocusModeEnum.None, CustomMinimumSize = new Vector2(90, 34) };
            var decline = new Button { Text = "Reddet", FocusMode = FocusModeEnum.None, CustomMinimumSize = new Vector2(90, 34) };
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
