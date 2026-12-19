using System.Numerics;
using SpaceMMO.Shared.Economy;
using SpaceMMO.Shared.Gameplay;
using SpaceMMO.Shared.Movement;
using SpaceMMO.Shared.Progression;
using SpaceMMO.Shared.World;
using SpaceMMO.ZoneServer;

namespace SpaceMMO.Tests;

public class MapProgressTests
{
    private const int TickMs = 50;
    private readonly RecordingMapEvents _events = new();

    private (Map map, ShipEntity player, ShipEntity npc) Fight(ShipType npcType, Action<HangarState>? prepare = null)
    {
        var spawner = new SpawnerConfig(npcType, new Vector2(1500, 300), Radius: 1, Count: 1, RespawnDelayMs: 600_000);
        var map = new Map(_events, new Random(4), [spawner], MapCatalog.Default);
        map.Update(0);
        var npc = map.AliveShips.Single();
        var hangar = HangarState.CreateStarter(credits: 100_000_000);
        prepare?.Invoke(hangar);
        var player = map.SpawnPlayerShip("Alpha", 0, hangar: hangar);
        player.Move = MoveState.Stationary(npc.PositionAt(0) + new Vector2(20, 0), 0);
        map.SelectTarget(player, npc.Id, 0);
        map.SetAttacking(player, true, 0);
        return (map, player, npc);
    }

    [Fact]
    public void A_kill_moves_fighting_and_its_quest_on()
    {
        var (map, player, npc) = Fight(ShipType.Ikarus, hangar => QuestRules.Accept(hangar.Quests, 1));
        long t = 0;
        while (!npc.IsDead && t < 600_000) map.Update(t += TickMs);
        Assert.True(npc.IsDead);
        Assert.Equal(1, player.Hangar!.Skills.ProgressIn(SkillTree.Combat));
        Assert.Equal(1, player.Hangar.Quests.ProgressOf(1));
        Assert.Contains($"progress {player.Id}", _events.Log);
    }

    [Fact]
    public void Lasers_never_miss_with_full_accuracy()
    {
        var (map, player, _) = Fight(ShipType.Ikarus, hangar => hangar.Skills.Levels[SkillType.LaserAccuracy] = SkillCatalog.MaxLevel);
        for (long t = TickMs; t <= 8000; t += TickMs) map.Update(t);
        var shots = _events.Shots.Where(shot => shot.attacker == player.Id).ToList();
        Assert.True(shots.Count >= 5);
        Assert.All(shots, shot => Assert.True(shot.hit));
    }
}
