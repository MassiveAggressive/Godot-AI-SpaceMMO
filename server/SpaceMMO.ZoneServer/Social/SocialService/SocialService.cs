using Microsoft.EntityFrameworkCore;
using SpaceMMO.Data;
using SpaceMMO.Shared.Social;

namespace SpaceMMO.ZoneServer;

/// <summary>
/// Groups, clans and friends in the database. Runs on the <see cref="SocialStore"/>'s worker thread, never on the
/// game thread. Every change runs in one transaction under a cluster-wide lock (social commands are rare, and this
/// keeps limits such as the group size exact even when two servers change the same group at once).
/// Messages for players are Turkish: they are shown as they are.
/// </summary>
public sealed class SocialService(SpaceMmoDbContext db)
{
    /// <summary>Key of the PostgreSQL advisory lock every social change holds.</summary>
    private const long SocialLockKey = 0x50_4D_4D_53; // "SMMP"

    private static DateTimeOffset LiveSince => DateTimeOffset.UtcNow - MapServer.LiveWindow;

    // ---- Reading ----

    /// <summary>The pilot's group, clan and friends, with who of them is online and where.</summary>
    public SocialView Load(long pilotId)
    {
        var groupId = db.GroupMembers.AsNoTracking().Where(m => m.PilotId == pilotId).Select(m => m.GroupId)
            .FirstOrDefault();
        var group = new List<SocialMember>();
        var groupPilots = new List<long>();
        var leader = "";
        if (groupId != 0)
        {
            var members = db.GroupMembers.AsNoTracking().Where(m => m.GroupId == groupId)
                .OrderBy(m => m.JoinedAt).Select(m => m.PilotId).ToList();
            var leaderId = db.Groups.AsNoTracking().Where(g => g.Id == groupId).Select(g => g.LeaderPilotId).FirstOrDefault();
            var described = Describe(members);
            foreach (var id in members)
            {
                if (!described.TryGetValue(id, out var d)) continue;
                group.Add(new SocialMember(d.Name, d.Online, d.MapId));
                groupPilots.Add(id);
                if (id == leaderId) leader = d.Name;
            }
        }

        var clanMember = db.ClanMembers.AsNoTracking().FirstOrDefault(m => m.PilotId == pilotId);
        var clan = new List<SocialMember>();
        var clanPilots = new List<long>();
        Clan? clanRow = null;
        if (clanMember is not null)
        {
            clanRow = db.Clans.AsNoTracking().FirstOrDefault(c => c.Id == clanMember.ClanId);
            var members = db.ClanMembers.AsNoTracking().Where(m => m.ClanId == clanMember.ClanId)
                .OrderBy(m => m.Role).ThenBy(m => m.JoinedAt).ToList();
            var described = Describe(members.Select(m => m.PilotId).ToList());
            foreach (var member in members)
            {
                if (!described.TryGetValue(member.PilotId, out var d)) continue;
                clan.Add(new SocialMember(d.Name, d.Online, d.MapId, member.Role));
                clanPilots.Add(member.PilotId);
            }
        }

        var friendIds = db.Friends.AsNoTracking().Where(f => f.PilotId == pilotId).Select(f => f.FriendId).ToList();
        var friends = Describe(friendIds).Values
            .OrderByDescending(d => d.Online).ThenBy(d => d.Name, StringComparer.OrdinalIgnoreCase)
            .Select(d => new SocialMember(d.Name, d.Online, d.MapId)).ToList();

        var state = new SocialState
        {
            Group = group,
            GroupLeader = leader,
            ClanName = clanRow?.Name ?? "",
            ClanTag = clanRow?.Tag ?? "",
            ClanRole = clanMember?.Role ?? ClanRole.Member,
            Clan = clan,
            Friends = friends,
        };
        return new SocialView(state, groupId, groupPilots, clanRow?.Id ?? 0, clanPilots);
    }

    /// <summary>
    /// Pilots whose lists show this one (its group, its clan, and everyone who has it as a friend): they reload
    /// when it logs in, logs out or changes maps.
    /// </summary>
    public long[] Watchers(long pilotId)
    {
        var ids = new HashSet<long>(db.Friends.AsNoTracking().Where(f => f.FriendId == pilotId).Select(f => f.PilotId));
        var groupId = db.GroupMembers.AsNoTracking().Where(m => m.PilotId == pilotId).Select(m => m.GroupId).FirstOrDefault();
        if (groupId != 0) ids.UnionWith(db.GroupMembers.AsNoTracking().Where(m => m.GroupId == groupId).Select(m => m.PilotId));
        var clanId = db.ClanMembers.AsNoTracking().Where(m => m.PilotId == pilotId).Select(m => m.ClanId).FirstOrDefault();
        if (clanId != 0) ids.UnionWith(db.ClanMembers.AsNoTracking().Where(m => m.ClanId == clanId).Select(m => m.PilotId));
        ids.Remove(pilotId);
        return ids.ToArray();
    }

    /// <summary>An online pilot by name, for private messages; null if there is none.</summary>
    public (long PilotId, string Name)? FindOnline(string name)
    {
        if (Find(name) is not { } pilot || !IsOnline(pilot.Id)) return null;
        return (pilot.Id, pilot.Name);
    }

    // ---- Groups ----

    public SocialOutcome InviteToGroup(long pilotId, string name) => Change(() =>
    {
        var me = Pilot(pilotId);
        if (Find(name) is not { } target) return SocialOutcome.Fail($"'{name}' adında bir pilot yok.");
        if (target.Id == pilotId) return SocialOutcome.Fail("Kendini davet edemezsin.");
        if (target.Faction != me.Faction) return SocialOutcome.Fail("Yalnızca kendi fraksiyonundan pilotları davet edebilirsin.");
        if (!IsOnline(target.Id)) return SocialOutcome.Fail($"{target.Name} çevrimiçi değil.");
        if (GroupOf(target.Id) != 0) return SocialOutcome.Fail($"{target.Name} zaten bir grupta.");
        var groupId = GroupOf(pilotId);
        if (groupId != 0)
        {
            if (LeaderOf(groupId) != pilotId) return SocialOutcome.Fail("Yalnızca grup lideri davet edebilir.");
            if (GroupSize(groupId) >= SocialRules.MaxGroupSize) return SocialOutcome.Fail("Grup dolu.");
        }
        return new SocialOutcome(null, Array.Empty<long>())
        {
            Target = target.Id, TargetName = target.Name, Feedback = $"{target.Name} gruba davet edildi.",
        };
    });

    /// <summary>
    /// <paramref name="pilotId"/> accepts <paramref name="inviterId"/>'s invitation. The inviter's group is created
    /// now if it has none yet (with the inviter as leader).
    /// </summary>
    public SocialOutcome JoinGroup(long inviterId, long pilotId) => Change(() =>
    {
        var me = Pilot(pilotId);
        var inviter = db.Pilots.AsNoTracking().FirstOrDefault(p => p.Id == inviterId);
        if (inviter is null) return SocialOutcome.Fail("Davet artık geçerli değil.");
        if (inviter.Faction != me.Faction) return SocialOutcome.Fail("Davet artık geçerli değil.");
        if (GroupOf(pilotId) != 0) return SocialOutcome.Fail("Zaten bir gruptasın; önce gruptan çık.");
        if (!IsOnline(inviterId)) return SocialOutcome.Fail($"{inviter.Name} artık çevrimiçi değil.");

        var now = DateTimeOffset.UtcNow;
        var groupId = GroupOf(inviterId);
        if (groupId == 0)
        {
            var group = new PilotGroup { LeaderPilotId = inviterId, CreatedAt = now };
            db.Groups.Add(group);
            db.SaveChanges();
            groupId = group.Id;
            db.GroupMembers.Add(new GroupMember { PilotId = inviterId, GroupId = groupId, JoinedAt = now });
        }
        else
        {
            if (LeaderOf(groupId) != inviterId) return SocialOutcome.Fail("Davet artık geçerli değil.");
            if (GroupSize(groupId) >= SocialRules.MaxGroupSize) return SocialOutcome.Fail("Grup dolu.");
        }
        db.GroupMembers.Add(new GroupMember { PilotId = pilotId, GroupId = groupId, JoinedAt = now.AddTicks(1) });
        db.SaveChanges();
        return new SocialOutcome(null, GroupPilots(groupId)) { Announce = $"{me.Name} gruba katıldı." };
    });

    /// <summary>Leaves the group, if in one. A leader hands over to the longest-serving member; one left alone disbands.</summary>
    public SocialOutcome LeaveGroup(long pilotId) => Change(() =>
    {
        var groupId = GroupOf(pilotId);
        if (groupId == 0) return SocialOutcome.Fail("Bir grupta değilsin.");
        var name = Pilot(pilotId).Name;
        return RemoveFromGroup(groupId, pilotId, $"{name} gruptan ayrıldı.");
    });

    public SocialOutcome KickFromGroup(long pilotId, string name) => Change(() =>
    {
        var groupId = GroupOf(pilotId);
        if (groupId == 0) return SocialOutcome.Fail("Bir grupta değilsin.");
        if (LeaderOf(groupId) != pilotId) return SocialOutcome.Fail("Yalnızca grup lideri birini çıkarabilir.");
        if (Find(name) is not { } target || GroupOf(target.Id) != groupId)
            return SocialOutcome.Fail($"{name} grupta değil.");
        if (target.Id == pilotId) return SocialOutcome.Fail("Kendini çıkaramazsın; gruptan ayrıl.");
        return RemoveFromGroup(groupId, target.Id, $"{target.Name} gruptan çıkarıldı.");
    });

    private SocialOutcome RemoveFromGroup(long groupId, long pilotId, string announce)
    {
        var before = GroupPilots(groupId);
        db.GroupMembers.Where(m => m.PilotId == pilotId).ExecuteDelete();
        var rest = db.GroupMembers.Where(m => m.GroupId == groupId).OrderBy(m => m.JoinedAt).ToList();
        if (rest.Count <= 1)
        {
            db.Groups.Where(g => g.Id == groupId).ExecuteDelete(); // members go with it (cascade)
            announce += " Grup dağıldı.";
        }
        else if (LeaderOf(groupId) == pilotId)
        {
            var heir = rest[0].PilotId;
            db.Groups.Where(g => g.Id == groupId).ExecuteUpdate(s => s.SetProperty(g => g.LeaderPilotId, heir));
            announce += $" Yeni lider: {Pilot(heir).Name}.";
        }
        return new SocialOutcome(null, before) { Announce = announce };
    }

    // ---- Clans ----

    public SocialOutcome CreateClan(long pilotId, string name, string tag) => Change(() =>
    {
        name = name.Trim();
        tag = tag.Trim().ToUpperInvariant();
        if (!SocialRules.IsValidClanName(name))
            return SocialOutcome.Fail("Klan adı 3-20 karakter olmalı: harf, rakam, boşluk, '-' veya '_'.");
        if (!SocialRules.IsValidClanTag(tag))
            return SocialOutcome.Fail("Klan etiketi 2-4 büyük harf veya rakam olmalı.");
        if (ClanOf(pilotId) != 0) return SocialOutcome.Fail("Zaten bir klandasın.");
        var normalized = SocialRules.Normalize(name);
        if (db.Clans.Any(c => c.NameNormalized == normalized)) return SocialOutcome.Fail("Bu klan adı alınmış.");
        if (db.Clans.Any(c => c.Tag == tag)) return SocialOutcome.Fail("Bu klan etiketi alınmış.");

        var now = DateTimeOffset.UtcNow;
        var clan = new Clan { Name = name, NameNormalized = normalized, Tag = tag, Faction = Pilot(pilotId).Faction, CreatedAt = now };
        db.Clans.Add(clan);
        db.SaveChanges();
        db.ClanMembers.Add(new ClanMember { PilotId = pilotId, ClanId = clan.Id, Role = ClanRole.Leader, JoinedAt = now });
        db.SaveChanges();
        return new SocialOutcome(null, new[] { pilotId }) { Announce = $"[{tag}] {name} klanı kuruldu." };
    });

    public SocialOutcome InviteToClan(long pilotId, string name) => Change(() =>
    {
        var me = Pilot(pilotId);
        var clanId = ClanOf(pilotId);
        if (clanId == 0) return SocialOutcome.Fail("Bir klanda değilsin.");
        if (RoleIn(pilotId) != ClanRole.Leader) return SocialOutcome.Fail("Yalnızca klan lideri davet edebilir.");
        if (Find(name) is not { } target) return SocialOutcome.Fail($"'{name}' adında bir pilot yok.");
        if (target.Id == pilotId) return SocialOutcome.Fail("Kendini davet edemezsin.");
        if (target.Faction != me.Faction) return SocialOutcome.Fail("Yalnızca kendi fraksiyonundan pilotları davet edebilirsin.");
        if (!IsOnline(target.Id)) return SocialOutcome.Fail($"{target.Name} çevrimiçi değil.");
        if (ClanOf(target.Id) != 0) return SocialOutcome.Fail($"{target.Name} zaten bir klanda.");
        if (ClanSize(clanId) >= SocialRules.MaxClanSize) return SocialOutcome.Fail("Klan dolu.");
        var clan = db.Clans.AsNoTracking().First(c => c.Id == clanId);
        return new SocialOutcome(null, Array.Empty<long>())
        {
            Target = target.Id, TargetName = target.Name, ClanId = clanId, ClanName = clan.Name,
            Feedback = $"{target.Name} klana davet edildi.",
        };
    });

    public SocialOutcome JoinClan(long clanId, long inviterId, long pilotId) => Change(() =>
    {
        var me = Pilot(pilotId);
        var clan = db.Clans.AsNoTracking().FirstOrDefault(c => c.Id == clanId);
        if (clan is null || clan.Faction != me.Faction || ClanOf(inviterId) != clanId || RoleIn(inviterId) != ClanRole.Leader)
            return SocialOutcome.Fail("Davet artık geçerli değil.");
        if (ClanOf(pilotId) != 0) return SocialOutcome.Fail("Zaten bir klandasın.");
        if (ClanSize(clanId) >= SocialRules.MaxClanSize) return SocialOutcome.Fail("Klan dolu.");
        db.ClanMembers.Add(new ClanMember { PilotId = pilotId, ClanId = clanId, Role = ClanRole.Member, JoinedAt = DateTimeOffset.UtcNow });
        db.SaveChanges();
        return new SocialOutcome(null, ClanPilots(clanId)) { Announce = $"{me.Name} klana katıldı." };
    });

    public SocialOutcome LeaveClan(long pilotId) => Change(() =>
    {
        var clanId = ClanOf(pilotId);
        if (clanId == 0) return SocialOutcome.Fail("Bir klanda değilsin.");
        return RemoveFromClan(clanId, pilotId, $"{Pilot(pilotId).Name} klandan ayrıldı.");
    });

    public SocialOutcome KickFromClan(long pilotId, string name) => Change(() =>
    {
        var clanId = ClanOf(pilotId);
        if (clanId == 0) return SocialOutcome.Fail("Bir klanda değilsin.");
        if (RoleIn(pilotId) != ClanRole.Leader) return SocialOutcome.Fail("Yalnızca klan lideri birini çıkarabilir.");
        if (Find(name) is not { } target || ClanOf(target.Id) != clanId) return SocialOutcome.Fail($"{name} klanda değil.");
        if (target.Id == pilotId) return SocialOutcome.Fail("Kendini çıkaramazsın; klandan ayrıl ya da klanı dağıt.");
        return RemoveFromClan(clanId, target.Id, $"{target.Name} klandan çıkarıldı.");
    });

    public SocialOutcome DisbandClan(long pilotId) => Change(() =>
    {
        var clanId = ClanOf(pilotId);
        if (clanId == 0) return SocialOutcome.Fail("Bir klanda değilsin.");
        if (RoleIn(pilotId) != ClanRole.Leader) return SocialOutcome.Fail("Yalnızca klan lideri klanı dağıtabilir.");
        var members = ClanPilots(clanId);
        var clan = db.Clans.AsNoTracking().First(c => c.Id == clanId);
        db.Clans.Where(c => c.Id == clanId).ExecuteDelete(); // members go with it (cascade)
        return new SocialOutcome(null, members) { Announce = $"[{clan.Tag}] {clan.Name} klanı dağıtıldı." };
    });

    private SocialOutcome RemoveFromClan(long clanId, long pilotId, string announce)
    {
        var before = ClanPilots(clanId);
        var wasLeader = RoleIn(pilotId) == ClanRole.Leader;
        db.ClanMembers.Where(m => m.PilotId == pilotId).ExecuteDelete();
        var heir = db.ClanMembers.Where(m => m.ClanId == clanId).OrderBy(m => m.JoinedAt).FirstOrDefault();
        if (heir is null)
        {
            db.Clans.Where(c => c.Id == clanId).ExecuteDelete();
            announce += " Klanda kimse kalmadı; klan dağıldı.";
        }
        else if (wasLeader)
        {
            db.ClanMembers.Where(m => m.PilotId == heir.PilotId)
                .ExecuteUpdate(s => s.SetProperty(m => m.Role, ClanRole.Leader));
            announce += $" Yeni lider: {Pilot(heir.PilotId).Name}.";
        }
        return new SocialOutcome(null, before) { Announce = announce };
    }

    // ---- Friends ----

    public SocialOutcome AddFriend(long pilotId, string name) => Change(() =>
    {
        if (Find(name) is not { } target) return SocialOutcome.Fail($"'{name}' adında bir pilot yok.");
        if (target.Id == pilotId) return SocialOutcome.Fail("Kendini arkadaş ekleyemezsin.");
        if (db.Friends.Any(f => f.PilotId == pilotId && f.FriendId == target.Id))
            return SocialOutcome.Fail($"{target.Name} zaten listende.");
        if (db.Friends.Count(f => f.PilotId == pilotId) >= SocialRules.MaxFriends)
            return SocialOutcome.Fail($"Listende en fazla {SocialRules.MaxFriends} pilot olabilir.");
        db.Friends.Add(new Friend { PilotId = pilotId, FriendId = target.Id, CreatedAt = DateTimeOffset.UtcNow });
        db.SaveChanges();
        return new SocialOutcome(null, new[] { pilotId }) { Feedback = $"{target.Name} arkadaşlarına eklendi." };
    });

    public SocialOutcome RemoveFriend(long pilotId, string name) => Change(() =>
    {
        if (Find(name) is not { } target) return SocialOutcome.Fail($"'{name}' adında bir pilot yok.");
        if (db.Friends.Where(f => f.PilotId == pilotId && f.FriendId == target.Id).ExecuteDelete() == 0)
            return SocialOutcome.Fail($"{target.Name} listende değil.");
        return SocialOutcome.Done(pilotId);
    });

    // ---- Helpers ----

    /// <summary>Runs a change in a transaction holding the social lock; committed only if it succeeded.</summary>
    private SocialOutcome Change(Func<SocialOutcome> change)
    {
        using var transaction = db.Database.BeginTransaction();
        db.Database.ExecuteSql($"SELECT pg_advisory_xact_lock({SocialLockKey})");
        var outcome = change();
        if (outcome.Ok) transaction.Commit();
        return outcome;
    }

    private Pilot Pilot(long pilotId) => db.Pilots.AsNoTracking().First(p => p.Id == pilotId);

    private Pilot? Find(string name)
    {
        var normalized = SocialRules.Normalize(name ?? "");
        return normalized.Length == 0 ? null : db.Pilots.AsNoTracking().FirstOrDefault(p => p.NameNormalized == normalized);
    }

    private bool IsOnline(long pilotId)
    {
        var since = LiveSince;
        return db.OnlinePilots.Any(o => o.PilotId == pilotId && o.HeartbeatAt > since);
    }

    private long GroupOf(long pilotId) =>
        db.GroupMembers.Where(m => m.PilotId == pilotId).Select(m => m.GroupId).FirstOrDefault();

    private long LeaderOf(long groupId) =>
        db.Groups.Where(g => g.Id == groupId).Select(g => g.LeaderPilotId).FirstOrDefault();

    private int GroupSize(long groupId) => db.GroupMembers.Count(m => m.GroupId == groupId);

    private long[] GroupPilots(long groupId) =>
        db.GroupMembers.Where(m => m.GroupId == groupId).Select(m => m.PilotId).ToArray();

    private long ClanOf(long pilotId) =>
        db.ClanMembers.Where(m => m.PilotId == pilotId).Select(m => m.ClanId).FirstOrDefault();

    private ClanRole RoleIn(long pilotId) =>
        db.ClanMembers.Where(m => m.PilotId == pilotId).Select(m => m.Role).FirstOrDefault();

    private int ClanSize(long clanId) => db.ClanMembers.Count(m => m.ClanId == clanId);

    private long[] ClanPilots(long clanId) =>
        db.ClanMembers.Where(m => m.ClanId == clanId).Select(m => m.PilotId).ToArray();

    /// <summary>Names of these pilots, and whether (and on which map) each is online.</summary>
    private Dictionary<long, (string Name, bool Online, int MapId)> Describe(List<long> ids)
    {
        if (ids.Count == 0) return new();
        var since = LiveSince;
        var online = db.OnlinePilots.AsNoTracking().Where(o => ids.Contains(o.PilotId) && o.HeartbeatAt > since)
            .ToDictionary(o => o.PilotId, o => o.MapId);
        return db.Pilots.AsNoTracking().Where(p => ids.Contains(p.Id)).Select(p => new { p.Id, p.Name }).ToList()
            .ToDictionary(p => p.Id, p => (p.Name, online.ContainsKey(p.Id), online.GetValueOrDefault(p.Id)));
    }
}
