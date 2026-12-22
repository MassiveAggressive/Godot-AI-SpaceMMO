using System.Numerics;
using SpaceMMO.Shared.Economy;
using SpaceMMO.Shared.Gameplay;
using SpaceMMO.Shared.Progression;
using SpaceMMO.Shared.World;
using SpaceMMO.ZoneServer;

namespace SpaceMMO.Tests;

public class MapMiningTests
{
    private const int TickMs = 50;
    private readonly RecordingMapEvents _events = new();

    private static void Run(Map map, long fromMs, long toMs)
    {
        for (var t = fromMs; t <= toMs; t += TickMs) map.Update(t);
    }

    /// <summary>A map with one asteroid.</summary>
    private Map RockMap(out Ore rock, MaterialType material = MaterialType.Iron, int growMs = 600_000)
    {
        var map = new Map(_events, new Random(7), [], MapCatalog.Get(MapCatalog.MiningMap),
            oreFields: [new OreFieldConfig(new Vector2(1000, 600), 50, 1, growMs, [(material, 1)], Rocks: true)]);
        map.Update(0);
        rock = Assert.Single(map.Ores);
        return map;
    }

    /// <summary>A pilot without any skill (the mining line open) whose starter ship has these in its weapon slots only.</summary>
    private static HangarState Miner(params ItemType[] tools)
    {
        var state = HangarState.CreateStarter(0);
        state.Items.Clear();
        state.Skills.Lines = [SkillLine.Mining];
        foreach (var tool in tools)
        {
            var item = new OwnedItem { Id = state.NextItemId++, Type = tool };
            state.Items.Add(item);
            Assert.True(HangarRules.Equip(state, item.Id, state.ActiveShip).Ok);
        }
        return state;
    }

    [Fact]
    public void Tools_fill_the_hold_cycle_by_cycle_from_a_distance_and_the_pilot_learns()
    {
        var map = RockMap(out var rock);
        var amount = rock.Amount;
        var hangar = Miner(ItemType.MiningLaser1, ItemType.MiningLaser1);
        var player = map.SpawnPlayerShip("Alpha", 0, position: rock.Position + new Vector2(150, 0), hangar: hangar);

        map.CollectOre(player, rock.Id, 0);
        Assert.InRange(Vector2.Distance(player.Move.To, rock.Position), 1f, MiningMath.Range);
        Run(map, 0, 2000);
        Assert.Empty(_events.MiningCycles); // still on its way
        var t = 2000L;
        while (_events.MiningCycles.Count == 0 && t < 10_000) map.Update(t += TickMs);
        Assert.Equal((player.Id, rock.Id, MiningMath.BaseCycleMs), Assert.Single(_events.MiningCycles));
        Assert.Equal(0, hangar.MaterialCount(MaterialType.Iron)); // the first cycle runs

        Run(map, t + TickMs, t + MiningMath.BaseCycleMs + TickMs);
        Assert.Equal(6, hangar.MaterialCount(MaterialType.Iron));
        Assert.Equal(amount - 6, rock.Amount);
        Assert.Equal(6 * SkillCatalog.MiningXp(MaterialType.Iron), hangar.Skills.XpIn(SkillType.Mining), 3);
        Assert.Equal(0, hangar.Skills.XpIn(SkillType.RockMining)); // opens at mining 1
        Assert.True(hangar.Skills.Mastery[ItemType.MiningLaser1] > 0);
    }

    [Fact]
    public void An_asteroid_is_mined_out_by_all_who_work_on_it_and_another_follows()
    {
        var map = RockMap(out var rock, growMs: 5000);
        var amount = rock.Amount;
        var one = map.SpawnPlayerShip("One", 0, position: rock.Position + new Vector2(20, 0), hangar: Miner(ItemType.MiningLaser1, ItemType.MiningLaser1, ItemType.MiningLaser1));
        var two = map.SpawnPlayerShip("Two", 0, position: rock.Position - new Vector2(20, 0), hangar: Miner(ItemType.MiningLaser1));
        map.CollectOre(one, rock.Id, 0);
        map.CollectOre(two, rock.Id, 0);
        Assert.False(one.Move.IsMovingAt(0)); // close enough already
        var t = 0L;
        while (map.Ores.Contains(rock) && t < 200_000) map.Update(t += TickMs);

        Assert.Equal(amount, one.Hangar!.MaterialCount(MaterialType.Iron) + two.Hangar!.MaterialCount(MaterialType.Iron));
        Assert.True(two.Hangar.MaterialCount(MaterialType.Iron) > 0);
        Assert.Single(_events.OresCollected);
        Run(map, t, t + 6000);
        Assert.Equal((0, 0), (one.MineOreId, two.MineOreId));
        Assert.Single(map.Ores);
    }

    [Fact]
    public void Flying_away_a_full_hold_and_a_missing_tool_end_it()
    {
        var map = RockMap(out var rock);
        var hangar = Miner(ItemType.MiningLaser1);
        var player = map.SpawnPlayerShip("Alpha", 0, position: rock.Position + new Vector2(20, 0), hangar: hangar);
        map.CollectOre(player, rock.Id, 0);
        Run(map, 0, 1000);
        map.MoveTo(player, rock.Position + new Vector2(25, 0), 1000); // within range: goes on
        Run(map, 1000, 2000);
        Assert.Equal(rock.Id, player.MineOreId);
        map.MoveTo(player, rock.Position + new Vector2(200, 0), 2000);
        Run(map, 2000, 5000);
        Assert.Equal(0, player.MineOreId);
        Assert.Equal((player.Id, 0, 0), _events.MiningCycles[^1]);
        Assert.Equal(0, hangar.MaterialCount(MaterialType.Iron));

        hangar.Materials[MaterialType.Lumen] = hangar.CargoCapacity - 2; // room for two
        map.CollectOre(player, rock.Id, 5000);
        Run(map, 5000, 20_000);
        Assert.Equal(2, hangar.MaterialCount(MaterialType.Iron));
        Assert.Equal(0, player.MineOreId);
        Assert.Equal(1, _events.CargoFullCount);

        hangar.Materials.Clear();
        hangar.Items.Clear();
        var cycles = _events.MiningCycles.Count;
        map.CollectOre(player, rock.Id, 20_000);
        Assert.Contains($"no tool {player.Id}", _events.Log);
        Run(map, 20_000, 30_000);
        Assert.Equal(cycles, _events.MiningCycles.Count);
    }

    [Fact]
    public void A_ship_that_only_flies_past_an_asteroid_stops_to_mine_it()
    {
        var map = RockMap(out var rock);
        var player = map.SpawnPlayerShip("Alpha", 0, position: rock.Position + new Vector2(20, 0), hangar: Miner(ItemType.MiningLaser1));
        map.MoveTo(player, rock.Position + new Vector2(500, 0), 0);
        map.CollectOre(player, rock.Id, 100);
        Assert.False(player.Move.IsMovingAt(100));
        Run(map, 100, 100 + MiningMath.BaseCycleMs + 2 * TickMs);
        Assert.Equal(3, player.Hangar!.MaterialCount(MaterialType.Iron));

        // Also when it was leaving in the middle of a cycle; a course that stays in range is kept.
        map.MoveTo(player, rock.Position + new Vector2(500, 0), 4300);
        map.CollectOre(player, rock.Id, 4350);
        Assert.False(player.Move.IsMovingAt(4350));
        var near = rock.Position + new Vector2(0, 30);
        map.MoveTo(player, near, 4400);
        map.CollectOre(player, rock.Id, 4450);
        Assert.Equal(near, player.Move.To);
        Run(map, 4450, 100 + 2 * (MiningMath.BaseCycleMs + TickMs));
        Assert.Equal(6, player.Hangar.MaterialCount(MaterialType.Iron));
    }

    [Fact]
    public void Tools_taken_off_during_a_cycle_bring_nothing()
    {
        var map = RockMap(out var rock);
        var hangar = Miner(ItemType.MiningLaser1);
        var player = map.SpawnPlayerShip("Alpha", 0, position: rock.Position + new Vector2(20, 0), hangar: hangar);
        map.CollectOre(player, rock.Id, 0);
        Run(map, 0, 1000);
        Assert.True(HangarRules.UnequipAll(hangar).Ok);
        Run(map, 1000, 6000);
        Assert.Equal(0, hangar.MaterialCount(MaterialType.Iron));
        Assert.Equal(0, player.MineOreId);
        Assert.Equal((player.Id, 0, 0), _events.MiningCycles[^1]);
    }

    [Fact]
    public void Each_kind_of_tool_works_fully_on_its_own_asteroids_and_skills_raise_it()
    {
        var pilot = Miner(ItemType.MiningLaser1);
        Assert.Equal(3f, MiningMath.Yield(pilot, MaterialType.Iron), 3);
        Assert.Equal(1.5f, MiningMath.Yield(pilot, MaterialType.Quartz), 3);
        Assert.Equal(2f, MiningMath.YieldOf(pilot, ItemType.CrystalCutter1, MaterialType.Quartz), 3);
        Assert.Equal(1f, MiningMath.YieldOf(pilot, ItemType.CrystalCutter1, MaterialType.Iron), 3);
        Assert.Equal(0f, MiningMath.YieldOf(pilot, ItemType.Laser1, MaterialType.Iron), 3);

        pilot.Skills.Set(SkillType.Mining, 5);
        pilot.Skills.Set(SkillType.RockMining, 2);
        Assert.Equal(3.3f, MiningMath.Yield(pilot, MaterialType.Iron), 3);
        Assert.Equal(1.5f, MiningMath.Yield(pilot, MaterialType.Quartz), 3);
        Assert.Equal(3478, MiningMath.CycleMs(pilot)); // 15% faster
    }

    [Fact]
    public void Mining_stays_closed_until_its_line_opens()
    {
        var pilot = HangarState.CreateStarter(1_000_000);
        Assert.False(HangarRules.BuyItem(pilot, ItemType.MiningLaser1).Ok);
        Assert.False(pilot.CanUse(ItemType.MiningLaser1));
        pilot.Skills.Lines = [SkillLine.Mining];
        Assert.True(HangarRules.BuyItem(pilot, ItemType.MiningLaser1).Ok);
        Assert.False(HangarRules.BuyItem(pilot, ItemType.MiningLaser2).Ok);
        Assert.False(HangarRules.BuyShip(pilot, ShipType.Mole).Ok);
        pilot.Skills.Set(SkillType.Mining, 1);
        pilot.Skills.Set(SkillType.ShipStarter, 2);
        Assert.True(HangarRules.BuyShip(pilot, ShipType.Mole).Ok);
    }

    [Fact]
    public void Every_ore_field_has_asteroids_beside_its_loose_pieces()
    {
        foreach (var map in MapCatalog.All)
        {
            var fields = MapLayout.OreFieldsFor(map);
            Assert.Equal(fields.Count(field => !field.Rocks), fields.Count(field => field.Rocks));
        }
        Assert.All(MaterialCatalog.All.Where(type => MaterialCatalog.Get(type).Ore), type => Assert.True(SkillCatalog.MiningXp(type) > 0));
    }
}
