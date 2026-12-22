using System.Numerics;
using SpaceMMO.Shared.Economy;
using SpaceMMO.Shared.Gameplay;
using SpaceMMO.Shared.Movement;
using SpaceMMO.Shared.Progression;
using SpaceMMO.Shared.World;
using SpaceMMO.ZoneServer;

namespace SpaceMMO.Tests;

/// <summary>What teaches skills in play, and what does not count (<c>SkillXp</c>).</summary>
public class MapSkillXpTests
{
    private const int TickMs = 50;
    private readonly RecordingMapEvents _events = new();

    private Map NewMap(ShipType? npc = null, bool safeZone = false, double factor = 1) => new(_events, new Random(4),
        npc is { } type ? [new SpawnerConfig(type, new Vector2(1500, 300), Radius: 1, Count: 1, RespawnDelayMs: 600_000)] : [],
        MapCatalog.Default) { StationSafeZone = safeZone, XpFactor = factor };

    private static HangarState Fresh(params SkillLine[] open)
    {
        var hangar = HangarState.CreateStarter(100_000_000);
        hangar.Skills.Lines = [.. open];
        return hangar;
    }

    private static ShipEntity Player(Map map, string name, Vector2 at, HangarState hangar, Faction faction = Faction.Helion)
    {
        var ship = map.SpawnPlayerShip(name, 0, hangar: hangar, faction: faction);
        ship.Move = MoveState.Stationary(at, 0);
        return ship;
    }

    private static double Xp(ShipEntity ship, SkillType skill) => ship.Hangar!.Skills.XpIn(skill);

    [Fact]
    public void Killing_with_lasers_teaches_lasers_a_hundredth_and_the_ship_half_of_it()
    {
        var map = NewMap(ShipType.Ikarus);
        map.Update(0);
        var npc = map.AliveShips.Single();
        var player = Player(map, "Alpha", npc.PositionAt(0) + new Vector2(20, 0), Fresh());
        map.SelectTarget(player, npc.Id, 0);
        map.SetAttacking(player, true, 0);
        long t = 0;
        while (!npc.IsDead && t < 600_000) map.Update(t += TickMs);

        Assert.True(npc.IsDead);
        Assert.Equal(6, Xp(player, SkillType.Laser), 2); // 600 × 1%, repaired shield or not
        Assert.True(Xp(player, SkillType.Shield) > 0); // it fired back
        var earned = Xp(player, SkillType.Laser) + Xp(player, SkillType.Shield) + Xp(player, SkillType.Engine);
        Assert.Equal(earned / 2, Xp(player, SkillType.ShipStarter), 2);
        Assert.Equal(0, Xp(player, SkillType.Launcher));
        Assert.Equal(6, player.Hangar!.Skills.Mastery[ItemType.Laser1], 2); // the model learns as much
    }

    [Fact]
    public void Rockets_teach_launchers_and_the_xp_factor_of_test_servers_multiplies()
    {
        var map = NewMap(ShipType.Ikarus, factor: 10);
        map.Update(0);
        var npc = map.AliveShips.Single();
        var player = Player(map, "Alpha", new Vector2(100, 100), Fresh(SkillLine.Launchers));
        map.Damage(npc, 95, player, 0, DamageSource.Rocket); // a tenth of its health
        Assert.Equal(0.6 * 10, Xp(player, SkillType.Launcher), 2);
        Assert.Equal(0, Xp(player, SkillType.Laser));
    }

    [Fact]
    public void A_target_teaches_no_more_than_its_whole_health()
    {
        var map = NewMap(ShipType.Ikarus);
        map.Update(0);
        var npc = map.AliveShips.Single();
        var player = Player(map, "Alpha", new Vector2(100, 100), Fresh());
        for (var i = 0; i < 50; i++)
        {
            map.Damage(npc, 200, player, 0);
            npc.Hull = npc.Stats.MaxHull; // repaired again and again
            npc.Shield = npc.Stats.MaxShield;
        }
        Assert.Equal(6, Xp(player, SkillType.Laser), 2);
    }

    [Fact]
    public void Drones_teach_drone_control_and_their_model_their_share()
    {
        var hangar = Fresh(SkillLine.Drones);
        HangarRules.BuyDrone(hangar, DroneType.Spark);
        HangarRules.BuyItem(hangar, ItemType.Laser1);
        Assert.True(HangarRules.EquipDrone(hangar, hangar.Items[^1].Id, hangar.Drones[0].Id).Ok);
        var map = NewMap(ShipType.Ikarus);
        map.Update(0);
        var player = Player(map, "Alpha", new Vector2(100, 100), hangar);
        map.Damage(map.AliveShips.First(ship => !ship.IsPlayer), 95, player, 0);
        Assert.Equal(0.6, Xp(player, SkillType.Laser), 2);
        Assert.Equal(0.15, Xp(player, SkillType.DroneControl), 2); // one of four lasers
        Assert.Equal(0.15, Xp(player, SkillType.DroneSpark), 2);
        Assert.Equal(0.3, Xp(player, SkillType.ShipStarter), 2); // the deed once
    }

    [Fact]
    public void The_pet_teaches_pet_control_and_firing_at_ones_own_pet_teaches_nothing()
    {
        var hangar = Fresh(SkillLine.Pet);
        HangarRules.BuyPet(hangar);
        var map = NewMap(ShipType.Ikarus);
        map.Update(0);
        var npc = map.AliveShips.Single();
        var player = Player(map, "Alpha", new Vector2(100, 100), hangar);
        Assert.Equal(HangarError.None, map.LaunchPet(player, true, 0));
        var pet = map.PetOf(player)!;
        map.Damage(pet, 500, player, 0);
        Assert.Empty(hangar.Skills.Xp);
        map.Damage(npc, 95, pet, 0);
        Assert.Equal(0.6, Xp(player, SkillType.PetControl), 2);
        Assert.Equal(0.6, Xp(player, SkillType.Laser), 2);
    }

    [Fact]
    public void A_player_and_its_pet_are_worth_three_kills_an_hour()
    {
        var map = NewMap();
        var alpha = Player(map, "Alpha", new Vector2(100, 100), Fresh());
        const double kill = 12.5; // the starter ship's 1250 × 1%
        for (var life = 0; life < 6; life++)
        {
            // Beta comes back again and again (a new ship each time: jumping or dying does not start the hour anew).
            var beta = Player(map, "Beta", new Vector2(130, 100), Fresh(), Faction.Vanta);
            map.Damage(beta, 1_000_000, alpha, 1000 * life);
            Assert.True(beta.IsDead);
            Assert.True(Xp(alpha, SkillType.Laser) <= 3 * kill + 0.01);
            map.RemovePlayerShip(beta);
        }
        var first = Xp(alpha, SkillType.Laser);
        Assert.True(first > 2 * kill);

        var later = Player(map, "Beta", new Vector2(130, 100), Fresh(), Faction.Vanta);
        map.Damage(later, 1_000, alpha, XpLimits.WindowMs + 10_000); // the next hour
        Assert.True(Xp(alpha, SkillType.Laser) > first);
    }

    [Fact]
    public void Nobody_learns_from_a_player_at_the_station()
    {
        var map = NewMap(safeZone: true);
        var alpha = Player(map, "Alpha", new Vector2(100, 100), Fresh());
        var beta = Player(map, "Beta", map.Definition.StationPosition, Fresh(), Faction.Vanta);
        map.Damage(beta, 100, alpha, 0);
        Assert.Equal(0, Xp(alpha, SkillType.Laser));
    }

    [Fact]
    public void Flying_teaches_the_engine_only_in_a_fight()
    {
        var map = NewMap();
        var player = Player(map, "Alpha", new Vector2(200, 200), Fresh());
        map.MoveTo(player, new Vector2(1500, 200), 0);
        for (long t = 0; t <= 5000; t += TickMs) map.Update(t);
        Assert.Equal(0, Xp(player, SkillType.Engine));

        player.LastAttackedMs = 5000;
        for (long t = 5050; t <= 25_000; t += TickMs) map.Update(t);
        // Ten seconds of the fight at 38 m/s on a tier 1 map.
        Assert.Equal(380 / 300.0 * map.Definition.Tier, Xp(player, SkillType.Engine), 1);
    }

    [Fact]
    public void The_same_gate_counts_six_times_an_hour()
    {
        var map = NewMap();
        var player = Player(map, "Alpha", new Vector2(200, 200), Fresh());
        for (var i = 0; i < 10; i++) map.Jumped(player, 1, i * 60_000);
        Assert.Equal(30, Xp(player, SkillType.Navigation));
        map.Jumped(player, 2, 600_000);
        Assert.Equal(35, Xp(player, SkillType.Navigation));
        map.Jumped(player, 1, XpLimits.WindowMs + 1);
        Assert.Equal(40, Xp(player, SkillType.Navigation));
    }

    [Fact]
    public void A_level_reached_by_jumping_counts_before_the_ship_leaves()
    {
        var map = NewMap();
        var player = Player(map, "Alpha", new Vector2(200, 200), Fresh());
        QuestRules.Accept(player.Hangar!.Quests, 6);
        player.Hangar.Skills.Xp[SkillType.Navigation] = SkillCatalog.XpFor(SkillType.Navigation, 2) - 1;
        map.Jumped(player, 1, 0); // no tick follows on this map
        Assert.Contains($"raised {player.Id} Navigation", _events.Log);
        Assert.True(player.Hangar.Quests.IsComplete(6));
    }

    [Fact]
    public void Hits_taken_from_a_player_count_apart_from_the_damage_done_to_it()
    {
        var map = NewMap();
        var alpha = Player(map, "Alpha", new Vector2(100, 100), Fresh());
        for (var life = 0; life < 4; life++) // all that Beta's ships are worth to lasers this hour
        {
            var beta = Player(map, "Beta", new Vector2(130, 100), Fresh(), Faction.Vanta);
            map.Damage(beta, 1_000_000, alpha, 1000 * life);
            map.RemovePlayerShip(beta);
        }
        var last = Player(map, "Beta", new Vector2(130, 100), Fresh(), Faction.Vanta);
        var before = Xp(alpha, SkillType.Shield);
        map.Damage(alpha, 100, last, 5000);
        Assert.True(Xp(alpha, SkillType.Shield) > before);
    }

    [Fact]
    public void Progress_is_told_once_a_second_but_a_level_at_once()
    {
        var map = NewMap(ShipType.Korybant);
        map.Update(0);
        var npc = map.AliveShips.Single();
        var player = Player(map, "Alpha", new Vector2(100, 100), Fresh());
        QuestRules.Accept(player.Hangar!.Quests, 6);
        var told = 0;
        for (long t = TickMs; t <= 10_000; t += TickMs)
        {
            map.Damage(npc, 1, player, t);
            map.Update(t);
        }
        told = _events.Log.Count(line => line == $"progress {player.Id}");
        Assert.InRange(told, 9, 11);

        player.Hangar.Skills.Xp[SkillType.Laser] = 1499.99;
        map.Damage(npc, 5000, player, 10_050);
        map.Update(10_050);
        Assert.Contains($"raised {player.Id} Laser", _events.Log);
        Assert.True(player.Hangar.Quests.IsComplete(6)); // a skill at level 2
    }

    /// <summary>A pilot whose support skills learn, everything else at the plain values.</summary>
    private static HangarState Learning()
    {
        var hangar = Fresh(SkillLine.Launchers);
        foreach (var skill in new[] { SkillType.Laser, SkillType.Launcher, SkillType.Shield }) hangar.Skills.Set(skill, 2);
        return hangar;
    }

    [Fact]
    public void Far_and_moving_targets_teach_the_marksman_and_fire_control()
    {
        var map = NewMap(ShipType.Korybant);
        map.Update(0);
        var npc = map.AliveShips.Single();
        npc.Move = MoveState.Stationary(new Vector2(1500, 300), 0);
        var player = Player(map, "Alpha", new Vector2(1490, 300), Learning());
        var health = npc.Stats.MaxHull + npc.Stats.MaxShield;
        var each = 1000.0 / health * npc.Stats.XpReward * SkillCatalog.DamageShare;

        map.Damage(npc, 1000, player, 0); // near and still
        Assert.Equal(0, Xp(player, SkillType.Marksman));
        Assert.Equal(0, Xp(player, SkillType.FireControl));

        player.Move = MoveState.Stationary(new Vector2(1460, 300), 0); // 40 of 45 m
        map.Damage(npc, 1000, player, 0);
        Assert.Equal(each, Xp(player, SkillType.Marksman), 2);
        Assert.Equal(0, Xp(player, SkillType.FireControl));

        npc.Move = new MoveState(new Vector2(1500, 300), new Vector2(1600, 300), 10, 0);
        player.Move = MoveState.Stationary(new Vector2(1495, 300), 0);
        map.Damage(npc, 1000, player, 0);
        Assert.Equal(each, Xp(player, SkillType.Marksman), 2);
        Assert.Equal(each, Xp(player, SkillType.FireControl), 2);

        var ship = Xp(player, SkillType.ShipStarter);
        Assert.Equal(3 * each / 2, ship, 2); // support skills add nothing to the ship's
        map.Damage(npc, 1000, player, 0, DamageSource.Rocket);
        Assert.Equal(each, Xp(player, SkillType.Guidance), 2);
        Assert.Equal(each, Xp(player, SkillType.FireControl), 2);
    }

    [Fact]
    public void Hits_teach_the_hull_and_the_shield_coming_back_teaches_shield_management_once()
    {
        var map = NewMap(ShipType.Korybant);
        map.Update(0);
        var npc = map.AliveShips.Single();
        var player = Player(map, "Alpha", new Vector2(100, 100), Learning());
        var before = Xp(player, SkillType.Shield);
        map.Damage(player, 1000, npc, 0);
        var hit = npc.Stats.XpReward * SkillCatalog.ShieldShare;
        Assert.Equal(hit * 0.8, Xp(player, SkillType.Shield) - before, 2);
        Assert.Equal(hit * 0.2, Xp(player, SkillType.HullStrength), 2);
        Assert.Equal(0, Xp(player, SkillType.ShieldManagement));

        for (long t = TickMs; t <= 60_000; t += TickMs) map.Update(t);
        Assert.Equal(player.Stats.MaxShield, player.Shield);
        Assert.Equal(hit * 0.8, Xp(player, SkillType.ShieldManagement), 2);

        // Shield lost otherwise is worth nothing.
        player.Shield = 10;
        for (long t = 60_000; t <= 90_000; t += TickMs) map.Update(t);
        Assert.Equal(hit * 0.8, Xp(player, SkillType.ShieldManagement), 2);
    }

    [Fact]
    public void Rockets_fired_teach_loading_up_to_what_the_target_counts_for()
    {
        var hangar = Learning();
        HangarRules.Unequip(hangar, hangar.Items[0].Id);
        HangarRules.BuyItem(hangar, ItemType.RocketLauncher1);
        Assert.True(HangarRules.Equip(hangar, hangar.Items[^1].Id).Ok);
        HangarRules.BuyAmmo(hangar, AmmoType.Rocket1, 100);
        var map = NewMap(ShipType.Korybant);
        map.Update(0);
        var npc = map.AliveShips.Single();
        var player = Player(map, "Alpha", npc.PositionAt(0) + new Vector2(55, 0), hangar);
        map.SelectTarget(player, npc.Id, 0);
        map.SetAttacking(player, true, 0);
        map.Update(TickMs);
        var health = npc.Stats.MaxHull + npc.Stats.MaxShield;
        var damage = (int)MathF.Round(LoadoutMath.RocketDamage(hangar, AmmoType.Rocket1, ItemType.RocketLauncher1));
        Assert.Equal((double)damage / health * npc.Stats.XpReward * SkillCatalog.DamageShare, Xp(player, SkillType.QuickLoading), 2);

        var learnt = Xp(player, SkillType.QuickLoading);
        npc.XpDamage[player.Id] = health; // everything it is worth is counted
        for (long t = 2 * TickMs; t <= 20_000; t += TickMs) map.Update(t);
        Assert.Equal(learnt, Xp(player, SkillType.QuickLoading));
    }

    [Fact]
    public void Navigation_shortens_the_wait_at_a_gate()
    {
        var map = NewMap();
        var hangar = Fresh();
        var ship = map.SpawnPlayerShip("Alpha", 10_000, hangar: hangar);
        hangar.Skills.Set(SkillType.Navigation, 3);
        Assert.Equal(WorldConfig.GateCooldownMs * 0.7, Map.GateReadyInMs(ship, 10_000), 1.0);
    }

    [Fact]
    public void Looting_puts_more_into_the_boxes()
    {
        int Units(int level)
        {
            var events = new RecordingMapEvents();
            var total = 0;
            for (var seed = 0; seed < 200; seed++)
            {
                var map = new Map(events, new Random(seed), [new SpawnerConfig(ShipType.Attila, new Vector2(1500, 300), 1, 1, 600_000)], MapCatalog.Default);
                map.Update(0);
                var hangar = Fresh();
                hangar.Skills.Set(SkillType.Looting, level);
                var player = Player(map, "Alpha", new Vector2(100, 100), hangar);
                map.Damage(map.AliveShips.First(ship => !ship.IsPlayer), 10_000_000, player, 0);
                total += map.LootBoxes.Sum(box => box.Materials.Values.Sum());
            }
            return total;
        }
        var plain = Units(0);
        Assert.InRange(Units(5) / (double)plain, 1.42, 1.58);
    }

    [Fact]
    public void The_log_measures_the_fights_too()
    {
        var map = NewMap(ShipType.Ikarus);
        map.Update(0);
        var npc = map.AliveShips.Single();
        var player = Player(map, "Alpha", new Vector2(100, 100), Fresh());
        var meter = new SkillMeter();
        meter.Start(player.Hangar!.Skills, 0);
        player.Tally = meter.Tally;
        map.Damage(player, 100, npc, 0);
        map.Damage(npc, 1_000_000, player, 0);
        player.Hangar.Skills.Xp[SkillType.Laser] = 50;
        var report = meter.Report(player.Hangar.Skills, SkillMeter.ReportEveryMs);
        Assert.Contains("Lazer 50", report);
        Assert.Contains("1 kills, 0 deaths", report);
        Assert.Contains("100 taken", report);
        Assert.Equal(0, meter.Tally.Kills); // starts again
    }
}
