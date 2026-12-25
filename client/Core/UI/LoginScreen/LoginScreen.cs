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
/// "Beni hatırla" (on by default) keeps the login on this device (<see cref="AccountClient.Resume"/>): the game then
/// logs in by itself when it starts, and after logging out the password can stay empty. Unticking it forgets the
/// login at once.
/// </para>
/// <para>
/// Debug builds started with <c>--name=X</c> log in as X on their own (see <see cref="AccountClient.DevLogin"/>),
/// so test clients started from the editor panel need no typing.
/// </para>
/// </summary>
[GlobalClass]
public partial class LoginScreen : Control
{
    [Signal] public delegate void LoggedInEventHandler();

    [Export] public Control AccountBox { get; set; } = null!;
    [Export] public LineEdit UsernameEdit { get; set; } = null!;
    [Export] public LineEdit PasswordEdit { get; set; } = null!;
    [Export] public Button LoginButton { get; set; } = null!;
    [Export] public Button RegisterButton { get; set; } = null!;
    [Export] public CheckBox RememberCheck { get; set; } = null!;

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
    private static bool _autoLoginTried;

    public override void _Ready()
    {
        LoginButton.Pressed += OnLoginPressed;
        RegisterButton.Pressed += OnRegisterPressed;
        PasswordEdit.TextSubmitted += OnPasswordSubmitted;
        CreatePilotButton.Pressed += OnCreatePilotPressed;
        PilotNameEdit.TextSubmitted += OnPilotNameSubmitted;
        BackButton.Pressed += OnBackPressed;
        RememberCheck.Toggled += OnRememberToggled;
        UsernameEdit.TextChanged += _ => ShowRemembered();

        var group = new ButtonGroup();
        foreach (var faction in Factions.All)
        {
            var button = new Button
            {
                Text = Factions.Name(faction),
                ToggleMode = true,
                ThemeTypeVariation = UiStyle.TabButton,
                ButtonGroup = group,
                ButtonPressed = faction == _faction,
                FocusMode = FocusModeEnum.None,
                CustomMinimumSize = new Vector2(0, 32),
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                ClipText = true,
            };
            button.SetMeta("faction", (int)faction);
            FactionButtons.AddChild(button);
        }
        group.Pressed += OnFactionPressed;
        ShowFaction();

        UsernameEdit.Text = AccountClient.Instance.SavedUsername;

        ShowAccount("");
        if (OS.IsDebugBuild() && CommandLine.Value("name") is { } devName)
        {
            if (_devLoginTried) return;
            _devLoginTried = true; // once per run: after a kick the player decides
            DevLogin(devName);
        }
        else if (!_autoLoginTried && AccountClient.Instance.HasRememberedLogin)
        {
            _autoLoginTried = true; // only when the game starts, not after logging out or a kick
            ResumeLogin();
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
        ShowRemembered();
        if (IsVisibleInTree())
            (UsernameEdit.Text.Length == 0 ? UsernameEdit : PasswordEdit).GrabFocus();
    }

    /// <summary>Whether the typed username is the one whose login this device remembers.</summary>
    private bool UsesRememberedLogin =>
        AccountClient.Instance.HasRememberedLogin &&
        AccountRules.Normalize(UsernameEdit.Text) == AccountRules.Normalize(AccountClient.Instance.SavedUsername);

    private void ShowRemembered()
    {
        RememberCheck.SetPressedNoSignal(RememberCheck.ButtonPressed || AccountClient.Instance.HasRememberedLogin);
        PasswordEdit.PlaceholderText = UsesRememberedLogin ? "Kayıtlı: boş bırakıp Giriş Yap'a bas" : "";
    }

    private void OnRememberToggled(bool on)
    {
        if (on || !AccountClient.Instance.HasRememberedLogin) return;
        AccountClient.Instance.ForgetLogin();
        ShowRemembered();
        SetStatus("Kayıtlı giriş bu cihazdan silindi.");
    }

    private async void ResumeLogin()
    {
        SetBusy(true);
        SetStatus($"{AccountClient.Instance.SavedUsername} olarak giriş yapılıyor...");
        var result = await AccountClient.Instance.Resume();
        SetBusy(false);
        ShowRemembered();
        if (!result.Ok)
        {
            SetStatus(result.Error!.Message, true);
            return;
        }
        UsernameEdit.Text = AccountClient.Instance.Username;
        AfterLogin();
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
        if (_busy) return;
        if (PasswordEdit.Text.Length == 0 && UsesRememberedLogin && RememberCheck.ButtonPressed)
        {
            ResumeLogin();
            return;
        }
        if (!ReadAccount(out var username, out var password)) return;
        SetBusy(true);
        SetStatus("Giriş yapılıyor...");
        var result = await AccountClient.Instance.LoginAndSave(username, password, RememberCheck.ButtonPressed);
        SetBusy(false);
        if (!result.Ok)
        {
            SetStatus(result.Error!.Message, true);
            return;
        }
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
        var login = await AccountClient.Instance.LoginAndSave(username, password, RememberCheck.ButtonPressed);
        SetBusy(false);
        if (!login.Ok)
        {
            SetStatus(login.Error!.Message, true);
            return;
        }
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

    private void SetBusy(bool busy)
    {
        _busy = busy;
        LoginButton.Disabled = busy;
        RegisterButton.Disabled = busy;
        RememberCheck.Disabled = busy;
        CreatePilotButton.Disabled = busy;
        BackButton.Disabled = busy;
    }

    private void SetStatus(string text, bool error = false)
    {
        StatusLabel.Text = text;
        StatusLabel.Modulate = error ? new Color(1f, 0.55f, 0.5f) : Colors.White;
    }
}
