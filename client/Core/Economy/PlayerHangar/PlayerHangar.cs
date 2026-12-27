using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using SpaceMMO.Client.Net;
using SpaceMMO.Shared.Economy;
using SpaceMMO.Shared.Gameplay;
using SpaceMMO.Shared.Industry;
using SpaceMMO.Shared.Progression;
using SpaceMMO.Shared.Protocol;

namespace SpaceMMO.Client.Economy;

/// <summary>
/// The player's hangar as the server last described it: credits, Eter, ships, items, ammunition, materials. Hangar
/// commands go to the server from here; the server answers with the whole hangar (and an error if it refused).
/// Choosing ammunition is shown at once, before the answer. Selling is locked until the password was given once
/// this session (<see cref="UnlockSelling"/>).
/// </summary>
[GlobalClass]
public partial class PlayerHangar : Node
{
    /// <summary>Null until the server sent it (after joining).</summary>
    public HangarState? State { get; private set; }

    public long Credits => State?.Credits ?? 0;

    /// <summary>Selling items and drones is unlocked for this session.</summary>
    public bool SellUnlocked { get; private set; }

    /// <summary>Materials just collected (a loot box or mined; for a short note on screen).</summary>
    public event Action<MaterialType, int>? MaterialsGained;

    /// <summary>Energy just paid for pirate materials at the outpost.</summary>
    public event Action<long>? EnergyGained;

    /// <summary>A quest taken reached its target (its reward waits in the quest window).</summary>
    public event Action<QuestDefinition>? QuestCompleted;

    /// <summary>A production job finished (it waits at a base station); told once, also for one found finished on joining.</summary>
    public event Action<IndustryJob>? JobFinished;

    /// <summary>What a production job built came into the hangar.</summary>
    public event Action<IndustryJob>? JobCollected;

    /// <summary>A blueprint copy came out of a creature's box.</summary>
    public event Action<OwnedBlueprint>? BlueprintFound;

    private readonly HashSet<int> _toldJobs = new();

    /// <summary>A skill reached a level (every level passed, one by one).</summary>
    public event Action<SkillType, int>? SkillRaised;

    /// <summary>The mastery of an item model in use reached a level.</summary>
    public event Action<ItemType, int>? MasteryRaised;

    /// <summary>The player's ship was destroyed and lost with all on it; the insurance paid what it says.</summary>
    public event Action<ShipLoss>? ShipLost;

    /// <summary>
    /// The hangar changed (any field). It comes with every shot, reward and progress note, several times a second in a
    /// fight: a window that is costly to build builds itself again only when <see cref="Version"/> changed too, and
    /// otherwise updates the numbers that move.
    /// </summary>
    public event Action? Changed;

    /// <summary>
    /// Counts what the pilot owns and may use: up with every hangar the server sends (after a command) and with every
    /// level of a skill or a mastery; not with ammunition fired, money earned, materials collected or experience.
    /// </summary>
    public int Version { get; private set; }

    /// <summary>The server refused a command; carries the text to show.</summary>
    public event Action<string>? Refused;

    /// <summary>The selected laser ammunition ran out: firing took another in stock (or stopped, null).</summary>
    public event Action<AmmoType, AmmoType?>? AmmoRanOut;

    public override void _Ready()
    {
        var net = NetworkClient.Instance;
        net.HangarReceived += OnHangar;
        net.AmmoChanged += OnAmmo;
        net.Rewarded += OnRewarded;
        net.ConnectionLost += OnConnectionLost;
        net.MaterialsChanged += OnMaterials;
        net.SellLockChanged += OnSellLock;
        net.ProgressChanged += OnProgress;
    }

    /// <summary>The station the ship is at (its map; 0: in space), which decides what is in reach (<see cref="HangarState.Station"/>).</summary>
    public Func<int> StationHere { get; set; } = () => 0;

    public override void _Process(double delta)
    {
        if (State is { } here && StationHere() is var station && station != here.Station)
        {
            here.Station = station;
            Version++; // what is in reach changed
            Changed?.Invoke();
        }
        if (State is not { Jobs.Count: > 0 } state) return;
        foreach (var job in state.Jobs)
            if (job.IsDone && _toldJobs.Add(job.Id)) JobFinished?.Invoke(job);
    }

    public override void _ExitTree()
    {
        var net = NetworkClient.Instance;
        net.HangarReceived -= OnHangar;
        net.AmmoChanged -= OnAmmo;
        net.Rewarded -= OnRewarded;
        net.ConnectionLost -= OnConnectionLost;
        net.MaterialsChanged -= OnMaterials;
        net.SellLockChanged -= OnSellLock;
        net.ProgressChanged -= OnProgress;
    }

    /// <summary>A hangar command; <paramref name="ship"/> is the ship whose layout it changes (null: the active one).</summary>
    public void Send(HangarActionType action, int arg, int count = 0, int target = 0, ShipId? ship = null) =>
        NetworkClient.Instance.Send(new HangarActionPacket(action, arg, count, target, ship));

    /// <summary>Keeps a named fitting (a new one, or in place of the one with its id).</summary>
    public void SaveFitting(SavedFitting fitting) => NetworkClient.Instance.Send(new SaveFittingPacket(fitting));

    /// <summary>One action on several things at once (putting them on a ship, taking them off, selling them), by their <see cref="LoadoutRules"/> keys.</summary>
    public void SendBulk(HangarActionType action, IReadOnlyList<int> keys, int target = 0, ShipId? ship = null)
    {
        if (keys.Count > 0) NetworkClient.Instance.Send(new HangarBulkPacket(action, target, keys, ship));
    }

    /// <summary>Moves things (by id) and goods between two places; what finds no room stays.</summary>
    public void Move(Place from, Place to, IReadOnlyList<int> ids, IReadOnlyList<Goods> goods)
    {
        if (ids.Count + goods.Count > 0)
            NetworkClient.Instance.Send(new StoragePacket(false, from, to, ids.Take(StoragePacket.MaxThings).ToList(), goods.Take(StoragePacket.MaxThings).ToList()));
    }

    /// <summary>Sells materials out of a place, at the station the ship is at.</summary>
    public void Sell(Place from, IReadOnlyList<Goods> goods)
    {
        if (goods.Count > 0) NetworkClient.Instance.Send(new StoragePacket(true, from, from, [], goods));
    }

    /// <summary>
    /// Unlocks selling for the session: the account API checks the password and gives a token for the zone server.
    /// Returns the error to show, or null once the token is on its way.
    /// </summary>
    public async Task<string?> UnlockSelling(string password)
    {
        var result = await AccountClient.Instance.SellUnlock(password);
        if (!result.Ok) return result.Error?.Message ?? "Şifre doğrulanamadı.";
        NetworkClient.Instance.Send(new UnlockSellingPacket(result.Value!.Token));
        return null;
    }

    /// <summary>How long a timed boost (shield, speed) has left now (it runs in real time; the packet gave its end on this clock).</summary>
    public long BoostLeftMs(MaterialType type) => State?.BoostLeft(type) ?? 0;

    /// <summary>Puts <paramref name="count"/> units of a material into what it strengthens (the server answers with the hangar).</summary>
    public void UseMaterial(MaterialType type, int count)
    {
        if (State is null || count <= 0) return;
        Send(HangarActionType.UseMaterial, (int)type, count);
    }

    /// <summary>Chooses the laser ammunition or the rockets the launchers fire.</summary>
    public void SelectAmmo(AmmoType type)
    {
        if (State is null) return;
        if (Requirements.Missing(State.Skills, Requirements.For(type)) is { } missing)
        {
            Refused?.Invoke(HangarRules.Message(HangarError.SkillTooLow, missing, State.Skills));
            return;
        }
        switch (AmmoCatalog.KindOf(type))
        {
            case AmmoKind.Laser when State.SelectedAmmo != type:
                State.SelectedAmmo = type;
                break;
            case AmmoKind.Rocket when State.SelectedRocket != type:
                State.SelectedRocket = type;
                break;
            default:
                return;
        }
        Send(HangarActionType.SelectAmmo, (int)type);
        Changed?.Invoke();
    }

    /// <summary>Flies the drones in <paramref name="type"/> (bought, or the default); shown at once.</summary>
    public void SelectFormation(FormationType type)
    {
        if (State is null || State.ActiveFormation == type || !State.OwnsFormation(type)) return;
        State.ActiveFormation = type;
        Send(HangarActionType.SelectFormation, (int)type);
        Changed?.Invoke();
    }

    /// <summary>Tells the windows the hangar changed (after a change shown before the server answers).</summary>
    public void NotifyChanged() => Changed?.Invoke();


    private void OnHangar(HangarPacket packet)
    {
        var energy = State is { } before ? packet.State.Energy - before.Energy : 0;
        var previous = State;
        State = packet.State;
        State.Station = StationHere();
        Version++;
        if (previous is not null) TellProgress(previous.Skills, previous.Quests, State.Skills, State.Quests);
        if (previous is not null && State.Losses.LastOrDefault() is { } loss && loss.Id > (previous.Losses.LastOrDefault()?.Id ?? 0)
            && loss.Id >= previous.NextItemId) ShipLost?.Invoke(loss);
        if (previous is not null)
            TellProduction(previous, State);
        if (energy > 0) EnergyGained?.Invoke(energy);
        if (packet.Error != HangarError.None) Refused?.Invoke(HangarRules.Message(packet.Error, packet.Missing, State.Skills));
        Changed?.Invoke();
    }

    /// <summary>Notes for jobs collected and blueprint copies found, from what changed between two hangars.</summary>
    private void TellProduction(HangarState before, HangarState now)
    {
        var copied = false;
        foreach (var job in before.Jobs)
        {
            if (now.Jobs.Exists(other => other.Id == job.Id)) continue;
            var plan = now.Blueprints.Find(owned => owned.Id == job.Blueprint);
            // Gone with what it was for there: collected, not called off.
            var collected = job.Kind switch
            {
                JobKind.Build => job.Parts.All(part => PartsAt(now, part.Key) == PartsAt(before, part.Key)),
                JobKind.Copy => now.Blueprints.Count > before.Blueprints.Count,
                _ => plan is not null && plan.LevelOf(job.Kind) == job.Runs,
            };
            int PartsAt(HangarState state, PartType part) => state.StoreAt(Place.AtStation(job.Station))?.Count(part) ?? 0;
            copied |= collected && job.Kind == JobKind.Copy;
            if (collected) JobCollected?.Invoke(job);
        }
        if (copied) return; // the new copies are the job's
        foreach (var plan in now.Blueprints)
            if (plan.IsCopy && !before.Blueprints.Exists(owned => owned.Id == plan.Id)) BlueprintFound?.Invoke(plan);
    }

    private void OnAmmo(AmmoPacket ammo)
    {
        if (State is null) return;
        var previous = State.SelectedAmmo;
        var switched = previous != ammo.Selected && ammo.Type == previous;
        State.SelectedAmmo = ammo.Selected;
        if (AmmoCatalog.IsRocket(ammo.SelectedRocket)) State.SelectedRocket = ammo.SelectedRocket;
        if (ammo.Count > 0) State.Ammo[ammo.Type] = ammo.Count;
        else State.Ammo.Remove(ammo.Type);
        if (switched) AmmoRanOut?.Invoke(previous, ammo.Selected);
        else if (ammo.Count == 0 && ammo.Type == ammo.Selected && AmmoCatalog.IsLaser(ammo.Type))
            AmmoRanOut?.Invoke(ammo.Type, null); // the last laser rounds: firing stops
        Changed?.Invoke();
    }

    private void OnRewarded(RewardPacket reward)
    {
        if (State is null) return;
        State.Credits = reward.TotalCredits;
        State.Eter = reward.TotalEter;
        Changed?.Invoke();
    }

    private void OnMaterials(MaterialsPacket packet)
    {
        if (State is null) return;
        var gained = MaterialCatalog.All
            .Select(type => (type, count: packet.State.AllMaterialCount(type) - State.AllMaterialCount(type)))
            .Where(change => change.count > 0)
            .ToList();
        State.FindShip(State.ActiveShip)!.Hold.Materials = packet.State.Materials;
        if (State.ActivePet is { } pet) pet.Materials = packet.State.ActivePet!.Materials;
        State.BoostEndsMs = packet.State.BoostEndsMs;
        State.LaserBoostRounds = packet.State.LaserBoostRounds;
        State.RocketBoostRounds = packet.State.RocketBoostRounds;
        foreach (var (type, count) in gained) MaterialsGained?.Invoke(type, count); // only collecting adds any
        Changed?.Invoke();
    }

    private void OnProgress(ProgressPacket packet)
    {
        if (State is null) return;
        TellProgress(State.Skills, State.Quests, packet.Skills, packet.Quests);
        State.Skills = packet.Skills;
        State.Quests = packet.Quests;
        Changed?.Invoke();
    }

    /// <summary>Notes on screen for skills that rose and quests that just reached their target.</summary>
    private void TellProgress(SkillState oldSkills, QuestState oldQuests, SkillState skills, QuestState quests)
    {
        foreach (var skill in skills.Xp.Keys)
        {
            var now = skills.Level(skill);
            if (now != oldSkills.Level(skill)) Version++;
            for (var level = oldSkills.Level(skill) + 1; level <= now; level++) SkillRaised?.Invoke(skill, level);
        }
        foreach (var type in skills.Mastery.Keys)
        {
            var now = Mastery.Level(skills, type);
            if (now <= Mastery.Level(oldSkills, type)) continue;
            Version++;
            MasteryRaised?.Invoke(type, now);
        }
        foreach (var id in quests.Active.Keys)
            if (quests.IsComplete(id) && oldQuests.IsActive(id) && !oldQuests.IsComplete(id))
                QuestCompleted?.Invoke(QuestCatalog.Find(id)!);
    }

    /// <summary>Buys a lost ship again with everything that was on it.</summary>
    public void Rebuy(ShipLoss loss) => Send(HangarActionType.Rebuy, loss.Id);

    /// <summary>Puts free XP into a skill.</summary>
    public void Invest(SkillType skill, int xp) => Send(HangarActionType.InvestXp, (int)skill, xp);

    public void AcceptQuest(int id) => Send(HangarActionType.AcceptQuest, id);
    public void AbandonQuest(int id) => Send(HangarActionType.AbandonQuest, id);
    public void ClaimQuest(int id) => Send(HangarActionType.ClaimQuest, id);

    private void OnSellLock(SellLockPacket packet)
    {
        SellUnlocked = packet.Unlocked;
        Changed?.Invoke();
    }

    private void OnConnectionLost()
    {
        State = null;
        _toldJobs.Clear();
        SellUnlocked = false;
        Changed?.Invoke();
    }
}
