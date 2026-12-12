using Godot;
using SpaceMMO.Client.Dev;
using SpaceMMO.Client.Net;
using SpaceMMO.Shared.Account;
using SpaceMMO.Shared.Gameplay;
using SpaceMMO.Shared.Net;
using SpaceMMO.Shared.Validation;

namespace SpaceMMO.Client.UI;

/// <summary>
/// Login and registration, then pilot creation for a new account (name and faction). Emits
/// <see cref="SignalName.LoggedIn"/> once the account has a pilot. The last username is remembered on this device.
/// <para>
/// Debug builds started with <c>--name=X</c> log in as X on their own (see <see cref="AccountClient.DevLogin"/>),
/// so test clients started from the editor panel need no typing.
/// </para>
/// </summary>
[GlobalClass]
public partial class LoginScreen : Control
{
    private const string SettingsPath = "user://account.cfg";

    [Signal] public delegate void LoggedInEventHandler();

    [Export] public Control AccountBox { get; set; } = null!;
    [Export] public LineEdit UsernameEdit { get; set; } = null!;
    [Export] public LineEdit PasswordEdit { get; set; } = null!;
    [Export] public Button LoginButton { get; set; } = null!;
    [Export] public Button RegisterButton { get; set; } = null!;

    [Export] public Control PilotBox { get; set; } = null!;
    [Export] public LineEdit PilotNameEdit { get; set; } = null!;
    [Export] public Container FactionButtons { get; set; } = null!;
    [Export] public Label FactionInfoLabel { get; set; } = null!;
    [Export] public Button CreatePilotButton { get; set; } = null!;
    [Export] public Button BackButton { get; set; } = null!;

    [Export] public Label StatusLabel { get; set; } = null!;

    private Faction _faction = Faction.Helion;
    private bool _busy;
    private static bool _devLoginTried;

    public override void _Ready()
    {
        LoginButton.Pressed += OnLoginPressed;
        RegisterButton.Pressed += OnRegisterPressed;
        PasswordEdit.TextSubmitted += OnPasswordSubmitted;
        CreatePilotButton.Pressed += OnCreatePilotPressed;
        PilotNameEdit.TextSubmitted += OnPilotNameSubmitted;
        BackButton.Pressed += OnBackPressed;

        var group = new ButtonGroup();
        foreach (var faction in Factions.All)
        {
            var button = new Button
            {
                Text = Factions.Name(faction),
                ToggleMode = true,
                ButtonGroup = group,
                ButtonPressed = faction == _faction,
                FocusMode = FocusModeEnum.None,
                CustomMinimumSize = new Vector2(0, 40),
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                ClipText = true,
            };
            button.SetMeta("faction", (int)faction);
            FactionButtons.AddChild(button);
        }
        group.Pressed += OnFactionPressed;
        ShowFaction();

        var settings = new ConfigFile();
        if (settings.Load(SettingsPath) == Error.Ok)
            UsernameEdit.Text = (string)settings.GetValue("account", "username", "");

        ShowAccount("");
        if (OS.IsDebugBuild() && !_devLoginTried && CommandLine.Value("name") is { } devName)
        {
            _devLoginTried = true; // once per run: after a kick the player decides
            DevLogin(devName);
        }
    }

    /// <summary>Shows the login form again, e.g. after logging out or being kicked.</summary>
    public void ShowAccount(string message)
    {
        AccountBox.Visible = true;
        PilotBox.Visible = false;
        PasswordEdit.Text = "";
        SetBusy(false);
        SetStatus(message);
        if (IsVisibleInTree())
            (UsernameEdit.Text.Length == 0 ? UsernameEdit : PasswordEdit).GrabFocus();
    }

    private async void DevLogin(string name)
    {
        SetBusy(true);
        SetStatus($"Geliştirici girişi: {name}...");
        var error = await AccountClient.Instance.DevLogin(name);
        SetBusy(false);
        if (error is not null) SetStatus(error.Message, true);
        else EmitSignal(SignalName.LoggedIn);
    }

    private void OnPasswordSubmitted(string text) => OnLoginPressed();

    private async void OnLoginPressed()
    {
        if (_busy || !ReadAccount(out var username, out var password)) return;
        SetBusy(true);
        SetStatus("Giriş yapılıyor...");
        var result = await AccountClient.Instance.Login(username, password);
        SetBusy(false);
        if (!result.Ok)
        {
            SetStatus(result.Error!.Message, true);
            return;
        }
        RememberUsername(username);
        AfterLogin();
    }

    private async void OnRegisterPressed()
    {
        if (_busy || !ReadAccount(out var username, out var password)) return;
        SetBusy(true);
        SetStatus("Hesap oluşturuluyor...");
        var register = await AccountClient.Instance.Register(username, password);
        if (!register.Ok)
        {
            SetBusy(false);
            SetStatus(register.Error!.Message, true);
            return;
        }
        var login = await AccountClient.Instance.Login(username, password);
        SetBusy(false);
        if (!login.Ok)
        {
            SetStatus(login.Error!.Message, true);
            return;
        }
        RememberUsername(username);
        AfterLogin();
    }

    private void AfterLogin()
    {
        if (AccountClient.Instance.Pilot is not null)
        {
            EmitSignal(SignalName.LoggedIn);
            return;
        }
        AccountBox.Visible = false;
        PilotBox.Visible = true;
        SetStatus("Hesabın hazır. Şimdi pilotunu oluştur.");
        PilotNameEdit.GrabFocus();
    }

    private void OnPilotNameSubmitted(string text) => OnCreatePilotPressed();

    private async void OnCreatePilotPressed()
    {
        if (_busy) return;
        var name = PilotNameEdit.Text.Trim();
        if (!PlayerName.IsValid(name))
        {
            SetStatus($"Pilot adı {NetConfig.MinPlayerNameLength}-{NetConfig.MaxPlayerNameLength} karakter olmalı; " +
                      "harf, rakam, '_' ve '-' kullanılabilir.", true);
            return;
        }
        SetBusy(true);
        SetStatus("Pilot oluşturuluyor...");
        var result = await AccountClient.Instance.CreatePilot(name, _faction);
        SetBusy(false);
        if (!result.Ok) SetStatus(result.Error!.Message, true);
        else EmitSignal(SignalName.LoggedIn);
    }

    private void OnBackPressed()
    {
        AccountClient.Instance.Logout();
        ShowAccount("");
    }

    private void OnFactionPressed(BaseButton button)
    {
        _faction = (Faction)(int)button.GetMeta("faction");
        ShowFaction();
    }

    private void ShowFaction() =>
        FactionInfoLabel.Text = $"{Factions.Name(_faction)}\n{Factions.Description(_faction)}";

    private bool ReadAccount(out string username, out string password)
    {
        username = UsernameEdit.Text.Trim();
        password = PasswordEdit.Text;
        if (!AccountRules.IsValidUsername(username))
        {
            SetStatus($"Kullanıcı adı {AccountRules.MinUsernameLength}-{AccountRules.MaxUsernameLength} karakter " +
                      "olmalı; İngilizce harf, rakam, '_' ve '-' kullanılabilir.", true);
            return false;
        }
        if (!AccountRules.IsValidPassword(password))
        {
            SetStatus($"Şifre en az {AccountRules.MinPasswordLength} karakter olmalı.", true);
            return false;
        }
        return true;
    }

    private static void RememberUsername(string username)
    {
        var settings = new ConfigFile();
        settings.Load(SettingsPath);
        settings.SetValue("account", "username", username);
        settings.Save(SettingsPath);
    }

    private void SetBusy(bool busy)
    {
        _busy = busy;
        LoginButton.Disabled = busy;
        RegisterButton.Disabled = busy;
        CreatePilotButton.Disabled = busy;
        BackButton.Disabled = busy;
    }

    private void SetStatus(string text, bool error = false)
    {
        StatusLabel.Text = text;
        StatusLabel.Modulate = error ? new Color(1f, 0.55f, 0.5f) : Colors.White;
    }
}
