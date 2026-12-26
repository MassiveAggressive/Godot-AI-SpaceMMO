using SpaceMMO.Shared.Protocol;
using SpaceMMO.Shared.Social;

namespace SpaceMMO.ZoneServer;

/// <summary>
/// Chat, groups, clans and friends on the game thread of a zone server. Commands are checked here, database work
/// goes to the <see cref="SocialStore"/>, and what other servers must know goes on the <see cref="ClusterBus"/>.
/// Every server, this one included, hears every bus message and serves the pilots it hosts: a group chat line, for
/// example, is published once with the group's pilot ids and each server hands it to the members playing there.
/// </summary>
internal sealed class SocialHub
{
    private const long MinActionIntervalMs = 250;
    private const int MaxInvites = 10;

    private readonly ZoneServer _server;
    private readonly SocialStore _store;
    private readonly ClusterBus _bus;

    public SocialHub(ZoneServer server, SocialStore store, ClusterBus bus)
    {
        _server = server;
        _store = store;
        _bus = bus;
    }

    // ---- Presence ----

    /// <summary>
    /// The player is on a map of this server now (a login, a handover, or a move between this server's maps,
    /// once that is saved): load its social state, and tell those who list it where it is. A fresh login leaves
    /// the group it may still be in from an earlier session.
    /// </summary>
    public void OnEntered(Session session, bool freshLogin)
    {
        var pilotId = session.PilotId;
        _store.Run(service =>
            {
                var left = freshLogin ? service.LeaveGroup(pilotId) : null;
                return (View: service.Load(pilotId), Watchers: service.Watchers(pilotId), Left: left);
            },
            result =>
            {
                if (result.View is not null) Apply(session, result.View);
                if (result.Left is { Ok: true } left) Finish(null, left);
                Publish(BusKind.SocialChanged, result.Watchers);
            },
            (View: (SocialView?)null, Watchers: Array.Empty<long>(), Left: (SocialOutcome?)null));
    }

    /// <summary>The player logged out and is saved (its online row is gone): leave its group, update its lists.</summary>
    public void OnLoggedOut(long pilotId)
    {
        _store.Run(service =>
            {
                var watchers = service.Watchers(pilotId);
                return (Watchers: watchers, Left: service.LeaveGroup(pilotId));
            },
            result =>
            {
                if (result.Left is { Ok: true } left) Finish(null, left);
                Publish(BusKind.SocialChanged, result.Watchers);
            },
            (Watchers: Array.Empty<long>(), Left: (SocialOutcome?)null));
    }

    // ---- Chat ----

    public void HandleChat(Session session, ChatSendPacket chat)
    {
        var text = SocialRules.CleanChat(chat.Text);
        if (text.Length == 0) return;

        var now = _server.NowMs;
        while (session.RecentChats.TryPeek(out var at) && now - at >= SocialRules.ChatBurstWindowMs)
            session.RecentChats.Dequeue();
        if (session.RecentChats.Count >= SocialRules.ChatBurst)
        {
            Notice(session, "Çok hızlı yazıyorsun; biraz bekle.");
            return;
        }
        if (chat.Channel == ChatChannel.Global && now - session.LastGlobalChatMs < SocialRules.GlobalChatIntervalMs)
        {
            Notice(session, "Genel kanala 3 saniyede bir yazabilirsin.");
            return;
        }

        var message = new BusMessage
        {
            Kind = BusKind.Chat, Channel = chat.Channel, From = session.PlayerName!, FromFaction = session.Faction,
            Text = text,
        };
        switch (chat.Channel)
        {
            case ChatChannel.Global:
                session.LastGlobalChatMs = now;
                _bus.Publish(message);
                break;
            case ChatChannel.Map:
                if (session.Host is null)
                {
                    Notice(session, "Warp sırasında harita kanalına yazılamaz.");
                    return;
                }
                // Every map lives on exactly one server: this one.
                var packet = new ChatMessagePacket(ChatChannel.Map, session.PlayerName!, session.Faction, "", text);
                foreach (var player in _server.Players)
                    if (player.Host == session.Host) _server.Enqueue(player, packet);
                break;
            case ChatChannel.Group:
                if (!session.Social.State.InGroup)
                {
                    Notice(session, "Bir grupta değilsin.");
                    return;
                }
                _bus.Publish(message with { Pilots = session.Social.GroupPilots.ToArray() });
                break;
            case ChatChannel.Clan:
                if (!session.Social.State.InClan)
                {
                    Notice(session, "Bir klanda değilsin.");
                    return;
                }
                _bus.Publish(message with { Pilots = session.Social.ClanPilots.ToArray() });
                break;
            case ChatChannel.Private:
                var name = chat.Target.Trim();
                if (string.Equals(name, session.PlayerName, StringComparison.OrdinalIgnoreCase))
                {
                    Notice(session, "Kendine mesaj gönderemezsin.");
                    return;
                }
                _store.Run(service => service.FindOnline(name), found =>
                {
                    if (found is not var (pilotId, toName))
                    {
                        if (_server.Player(session.PilotId) == session) Notice(session, $"{name} çevrimiçi değil.");
                        return;
                    }
                    _bus.Publish(message with { Pilots = new[] { pilotId, session.PilotId }, To = toName });
                }, null);
                break;
            default:
                return;
        }
        session.RecentChats.Enqueue(now);
    }

    // ---- Groups, clans, friends ----

    public void HandleAction(Session session, SocialActionPacket action)
    {
        var now = _server.NowMs;
        if (now - session.LastSocialActionMs < MinActionIntervalMs)
        {
            Notice(session, "Biraz yavaş; komutun işlenmedi.");
            return;
        }
        session.LastSocialActionMs = now;

        var pilotId = session.PilotId;
        var name = action.Name.Trim();
        switch (action.Action)
        {
            case SocialActionType.GroupInvite:
                Run(session, s => s.InviteToGroup(pilotId, name), outcome => SendInvite(session, InviteKind.Group, outcome));
                break;
            case SocialActionType.GroupAccept:
                if (TakeInvite(session, InviteKind.Group, name) is { } groupInvite)
                    Run(session, s => s.JoinGroup(groupInvite.FromPilot, pilotId));
                break;
            case SocialActionType.ClanAccept:
                if (TakeInvite(session, InviteKind.Clan, name) is { } clanInvite)
                    Run(session, s => s.JoinClan(clanInvite.ClanId, clanInvite.FromPilot, pilotId));
                break;
            case SocialActionType.GroupDecline:
            case SocialActionType.ClanDecline:
                var kind = action.Action == SocialActionType.GroupDecline ? InviteKind.Group : InviteKind.Clan;
                if (TakeInvite(session, kind, name) is { } declined)
                    Publish(BusKind.Notice, new[] { declined.FromPilot },
                        $"{session.PlayerName} {(kind == InviteKind.Group ? "grup" : "klan")} davetini reddetti.");
                break;
            case SocialActionType.GroupLeave:
                Run(session, s => s.LeaveGroup(pilotId));
                break;
            case SocialActionType.GroupKick:
                Run(session, s => s.KickFromGroup(pilotId, name));
                break;
            case SocialActionType.ClanCreate:
                Run(session, s => s.CreateClan(pilotId, action.Name, action.Extra));
                break;
            case SocialActionType.ClanInvite:
                Run(session, s => s.InviteToClan(pilotId, name), outcome => SendInvite(session, InviteKind.Clan, outcome));
                break;
            case SocialActionType.ClanLeave:
                Run(session, s => s.LeaveClan(pilotId));
                break;
            case SocialActionType.ClanKick:
                Run(session, s => s.KickFromClan(pilotId, name));
                break;
            case SocialActionType.ClanDisband:
                Run(session, s => s.DisbandClan(pilotId));
                break;
            case SocialActionType.FriendAdd:
                Run(session, s => s.AddFriend(pilotId, name));
                break;
            case SocialActionType.FriendRemove:
                Run(session, s => s.RemoveFriend(pilotId, name));
                break;
            default:
                Notice(session, "Bilinmeyen komut.");
                break;
        }
    }

    private void Run(Session session, Func<SocialService, SocialOutcome> work, Action<SocialOutcome>? then = null) =>
        _store.Run(work, outcome =>
        {
            Finish(session, outcome);
            if (outcome.Ok) then?.Invoke(outcome);
        }, SocialOutcome.Fail("Şu an yapılamadı; biraz sonra yeniden dene."));

    /// <summary>Tells the player how it went; on success the affected pilots reload and hear the announcement.</summary>
    private void Finish(Session? session, SocialOutcome outcome)
    {
        var online = session is not null && _server.Player(session.PilotId) == session;
        if (!outcome.Ok)
        {
            if (online) Notice(session!, outcome.Error!);
            return;
        }
        if (online && outcome.Feedback is { } feedback) Notice(session!, feedback);
        if (outcome.Affected.Count == 0) return;
        Publish(BusKind.SocialChanged, outcome.Affected);
        if (outcome.Announce is { } announce)
            _bus.Publish(new BusMessage
            {
                Kind = BusKind.Chat, Channel = ChatChannel.System, Pilots = outcome.Affected.ToArray(), Text = announce,
            });
    }

    private void SendInvite(Session session, InviteKind kind, SocialOutcome outcome) =>
        _bus.Publish(new BusMessage
        {
            Kind = BusKind.Invite, Pilots = new[] { outcome.Target }, InviteKind = kind, From = session.PlayerName!,
            FromPilot = session.PilotId, ClanId = outcome.ClanId, ClanName = outcome.ClanName,
        });

    /// <summary>Removes and returns the player's live invitation of this kind from <paramref name="from"/>.</summary>
    private PendingInvite? TakeInvite(Session session, InviteKind kind, string from)
    {
        var now = _server.NowMs;
        session.Invites.RemoveAll(i => i.ExpiresMs < now);
        var index = session.Invites.FindIndex(i =>
            i.Kind == kind && string.Equals(i.FromName, from, StringComparison.OrdinalIgnoreCase));
        if (index < 0)
        {
            Notice(session, "Davet bulunamadı ya da süresi doldu.");
            return null;
        }
        var invite = session.Invites[index];
        session.Invites.RemoveAt(index);
        return invite;
    }

    // ---- Bus ----

    /// <summary>Acts on the messages that arrived from the cluster. Call from the game thread.</summary>
    public void Pump()
    {
        while (_bus.Receive(out var message))
        {
            switch (message.Kind)
            {
                case BusKind.Chat:
                    var packet = new ChatMessagePacket(message.Channel, message.From, message.FromFaction, message.To,
                        message.Text);
                    if (message.Pilots is null)
                        foreach (var player in _server.Players) _server.Enqueue(player, packet);
                    else
                        foreach (var id in message.Pilots)
                            if (_server.Player(id) is { } player) _server.Enqueue(player, packet);
                    break;
                case BusKind.SocialChanged:
                    foreach (var id in message.Pilots ?? Array.Empty<long>())
                        if (_server.Player(id) is { } player) Reload(player);
                    break;
                case BusKind.Notice:
                    foreach (var id in message.Pilots ?? Array.Empty<long>())
                        if (_server.Player(id) is { } player) Notice(player, message.Text);
                    break;
                case BusKind.Invite:
                    if (message.Pilots is [var target] && _server.Player(target) is { } invited)
                        ReceiveInvite(invited, message);
                    break;
                case BusKind.Kick:
                    if (message.Pilots is [var pilot]) _server.OnReleaseRequested(pilot, message.ServerId);
                    break;
            }
        }
    }

    /// <summary>Asks the server holding <paramref name="pilotId"/> to log it out (it logs in here).</summary>
    public void RequestRelease(long pilotId, string serverId) =>
        _bus.Publish(new BusMessage { Kind = BusKind.Kick, Pilots = new[] { pilotId }, ServerId = serverId });

    private void ReceiveInvite(Session session, BusMessage message)
    {
        var now = _server.NowMs;
        session.Invites.RemoveAll(i => i.ExpiresMs < now
                                       || (i.Kind == message.InviteKind && i.FromPilot == message.FromPilot));
        if (session.Invites.Count >= MaxInvites) session.Invites.RemoveAt(0);
        session.Invites.Add(new PendingInvite(message.InviteKind, message.From, message.FromPilot, message.ClanId,
            now + SocialRules.InviteLifetimeMs));
        _server.Send(session, new InvitePacket(message.InviteKind, message.From, message.ClanName));
    }

    private void Reload(Session session) =>
        _store.Run(service => service.Load(session.PilotId), view =>
        {
            if (view is not null) Apply(session, view);
        }, null);

    /// <summary>Takes a freshly loaded social state: sends it, and shows a new clan tag to everyone who sees the ship.</summary>
    private void Apply(Session session, SocialView view)
    {
        if (_server.Player(session.PilotId) != session) return; // logged out meanwhile
        session.Social = view;
        _server.Send(session, new SocialStatePacket(view.State));
        if (session.Ship is { } ship && ship.ClanTag != view.State.ClanTag)
        {
            ship.ClanTag = view.State.ClanTag;
            _server.SendToObservers(ship, new PilotTagPacket(ship.Id, ship.ClanTag));
        }
    }

    private void Publish(BusKind kind, IReadOnlyList<long> pilots, string text = "")
    {
        if (pilots.Count == 0) return;
        _bus.Publish(new BusMessage { Kind = kind, Pilots = pilots.ToArray(), Text = text });
    }

    private void Notice(Session session, string text) => _server.Send(session, new NoticePacket(text));
}
