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
}
