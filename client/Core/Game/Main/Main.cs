using Godot;
using SpaceMMO.Client.Net;
using SpaceMMO.Client.Settings;
using SpaceMMO.Client.UI;

namespace SpaceMMO.Client.Game;

/// <summary>
/// Root of the main scene and its screen flow: the login screen until the account has a pilot, then the game
/// (space view and HUD). Logging out, a kick or an ended session lead back to the login screen. Puts the window the
/// way the player left it (<see cref="GameWindow"/>); F11 switches full screen on every screen.
/// </summary>
[GlobalClass]
public partial class Main : Node
{
    [Export] public LoginScreen Login { get; set; } = null!;
    [Export] public Hud Hud { get; set; } = null!;

    public override void _Ready()
    {
        GameWindow.ApplySaved();
        GameWindow.ApplySavedQuality();
        GameAudio.ApplySaved();
        Login.Theme = UiStyle.CreateTheme();
        Login.LoggedIn += OnLoggedIn;
        Hud.LogoutRequested += OnLogoutRequested;
        NetworkClient.Instance.Left += OnLeft;
        Hud.Visible = false;
        Login.Visible = true;
    }

    public override void _ExitTree() => NetworkClient.Instance.Left -= OnLeft;

    public override void _UnhandledKeyInput(InputEvent @event)
    {
        if (@event is not InputEventKey { Pressed: true, Echo: false } key
            || key.Keycode != KeyBindings.Get(KeyAction.Fullscreen)) return;
        GameWindow.ToggleFullscreen();
        GetViewport().SetInputAsHandled();
    }

    private void OnLoggedIn()
    {
        Login.Visible = false;
        Hud.Visible = true;
        NetworkClient.Instance.Join();
    }

    private void OnLogoutRequested()
    {
        NetworkClient.Instance.Leave();
        ShowLogin("Çıkış yapıldı.");
    }

    private void OnLeft(string reason) => ShowLogin(reason);

    private void ShowLogin(string message)
    {
        AccountClient.Instance.Logout();
        Hud.Visible = false;
        Login.Visible = true;
        Login.ShowAccount(message);
    }
}
