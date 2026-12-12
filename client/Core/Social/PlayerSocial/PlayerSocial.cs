using System;
using System.Collections.Generic;
using Godot;
using SpaceMMO.Client.Net;
using SpaceMMO.Shared.Protocol;
using SpaceMMO.Shared.Social;

namespace SpaceMMO.Client.Social;

/// <summary>
/// The player's group, clan and friends as the server last sent them, the invitations waiting for an answer, and
/// the social commands (sent to the server, which checks them and answers with a new state or a notice).
/// </summary>
[GlobalClass]
public partial class PlayerSocial : Node
{
    public SocialState State { get; private set; } = new();

    /// <summary>The last pilot who sent the player a private message (for <c>/r</c>).</summary>
    public string LastWhisperFrom { get; private set; } = "";

    public IReadOnlyList<PendingInvite> Invites => _invites;

    public event Action? Changed;
    public event Action? InvitesChanged;

    private readonly List<PendingInvite> _invites = new();
    private readonly HashSet<string> _groupNames = new(StringComparer.OrdinalIgnoreCase);
    private string _pilotName = "";

    public override void _Ready()
    {
        var net = NetworkClient.Instance;
        net.SocialReceived += OnState;
        net.Invited += OnInvited;
        net.ChatReceived += OnChat;
        net.Joined += OnJoined;
        net.Left += OnLeft;
    }

    public override void _ExitTree()
    {
        var net = NetworkClient.Instance;
        net.SocialReceived -= OnState;
        net.Invited -= OnInvited;
        net.ChatReceived -= OnChat;
        net.Joined -= OnJoined;
        net.Left -= OnLeft;
    }

    public override void _Process(double delta)
    {
        if (_invites.Count == 0) return;
        if (_invites.RemoveAll(i => i.ExpiresAtLocalMs < NetworkClient.LocalNowMs) > 0) InvitesChanged?.Invoke();
    }

    /// <summary>True if <paramref name="pilotName"/> is in the player's group (the player included).</summary>
    public bool IsInGroup(string pilotName) => _groupNames.Contains(pilotName);

    public bool IsMe(string pilotName) => string.Equals(pilotName, _pilotName, StringComparison.OrdinalIgnoreCase);

    public void Do(SocialActionType action, string name = "", string extra = "") =>
        NetworkClient.Instance.Send(new SocialActionPacket(action, name.Trim(), extra.Trim()));

    /// <summary>Answers an invitation (and forgets it).</summary>
    public void Answer(PendingInvite invite, bool accept)
    {
        _invites.Remove(invite);
        InvitesChanged?.Invoke();
        var action = invite.Kind == InviteKind.Group
            ? accept ? SocialActionType.GroupAccept : SocialActionType.GroupDecline
            : accept ? SocialActionType.ClanAccept : SocialActionType.ClanDecline;
        Do(action, invite.From);
    }

    private void OnState(SocialState state)
    {
        State = state;
        _groupNames.Clear();
        foreach (var member in state.Group) _groupNames.Add(member.Name);
        Changed?.Invoke();
    }

    private void OnInvited(InvitePacket invite)
    {
        _invites.RemoveAll(i => i.Kind == invite.Kind && i.From == invite.From);
        _invites.Add(new PendingInvite(invite.Kind, invite.From, invite.ClanName,
            NetworkClient.LocalNowMs + SocialRules.InviteLifetimeMs - 1000));
        InvitesChanged?.Invoke();
    }

    private void OnChat(ChatMessagePacket message)
    {
        if (message.Channel == ChatChannel.Private && !IsMe(message.From)) LastWhisperFrom = message.From;
    }

    /// <summary>Another pilot on this client (log out, log in as someone else): forget the old one's lists.</summary>
    private void OnJoined(WelcomePacket welcome)
    {
        if (welcome.PilotName == _pilotName) return;
        _pilotName = welcome.PilotName;
        Clear();
    }

    private void OnLeft(string reason) => Clear();

    private void Clear()
    {
        LastWhisperFrom = "";
        _invites.Clear();
        OnState(new SocialState());
        InvitesChanged?.Invoke();
    }
}
