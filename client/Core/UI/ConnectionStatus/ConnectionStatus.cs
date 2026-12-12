using Godot;
using SpaceMMO.Client.Net;

namespace SpaceMMO.Client.UI;

/// <summary>Shows the <see cref="NetworkClient"/> status. Temporary Phase 0 screen.</summary>
[GlobalClass]
public partial class ConnectionStatus : Label
{
    public override void _Ready()
    {
        Text = NetworkClient.Instance.Status;
        NetworkClient.Instance.StatusChanged += OnStatusChanged;
    }

    public override void _ExitTree() => NetworkClient.Instance.StatusChanged -= OnStatusChanged;

    private void OnStatusChanged(string status) => Text = status;
}
