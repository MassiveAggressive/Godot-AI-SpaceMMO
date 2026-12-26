using System.Numerics;
using SpaceMMO.Shared.Economy;
using SpaceMMO.Shared.Gameplay;
using SpaceMMO.Shared.Movement;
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
            var item = new OwnedItem { Id = state.NextItemId++, Type = tool, At = Hangars.Home };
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
        Assert.False(player.Move.IsMovingAt(0)); // the pilot flies, as in a fight
        map.MoveTo(player, rock.Position + new Vector2(30, 0), 0);
        Run(map, 0, 2000);
        Assert.Empty(_events.MiningCycles); // still on its way
        var t = 2000L;
        while (_events.MiningCycles.Count == 0 && t < 10_000) map.Update(t += TickMs);
        Assert.Equal((player.Id, rock.Id, MiningMath.BaseCycleMs), Assert.Single(_events.MiningCycles));
        Assert.Equal(0, hangar.MaterialCount(MaterialType.Iron)); // the first cycle runs

        Run(map, t + TickMs, t + MiningMath.BaseCycleMs + TickMs);
        Assert.Equal(24, hangar.MaterialCount(MaterialType.Iron));
        Assert.Equal(amount - 24, rock.Amount);
        Assert.Equal(24 * SkillCatalog.MiningXp(MaterialType.Iron), hangar.Skills.XpIn(SkillType.Mining), 3);
        Assert.Equal(0, hangar.Skills.XpIn(SkillType.RockMining)); // opens at mining 1
        Assert.True(hangar.Skills.Mastery[ItemType.MiningLaser1] > 0);
    }

    [Fact]
    public void An_asteroid_is_mined_out_by_all_who_work_on_it_and_another_follows()
    {
        var map = RockMap(out var rock, growMs: 5000);
        rock.Amount = 200; // both holds take it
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
    public void Flying_away_breaks_the_cycle_and_a_full_hold_or_a_missing_tool_ends_it()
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
        Assert.Equal(rock.Id, player.MineOreId); // the cycle is lost, the tools stay on it
        Assert.Equal((player.Id, 0, 0), _events.MiningCycles[^1]);
        Assert.Equal(0, hangar.MaterialCount(MaterialType.Iron));
        player.Move = MoveState.Stationary(rock.Position + new Vector2(20, 0), 5000);
        map.CollectOre(player, 0, 5000);
        Assert.Equal(0, player.MineOreId);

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
    public void A_ship_works_on_ore_or_attacks_a_ship_not_both()
    {
        var map = RockMap(out var rock);
        var player = map.SpawnPlayerShip("Alpha", 0, position: rock.Position + new Vector2(20, 0), hangar: Miner(ItemType.MiningLaser1));
        var other = map.SpawnPlayerShip("Beta", 0, position: rock.Position + new Vector2(40, 0), hangar: Miner(), faction: Faction.Vanta);
        map.SelectTarget(player, other.Id, 0);
        map.SetAttacking(player, true, 0);
        map.CollectOre(player, rock.Id, 0);
        Assert.Equal((0, false, rock.Id), (player.TargetId, player.Attacking, player.MineOreId));
        Run(map, 0, 1000);
        map.SelectTarget(player, other.Id, 1000);
        Assert.Equal((other.Id, 0), (player.TargetId, player.MineOreId));
        Assert.Equal((player.Id, 0, 0), _events.MiningCycles[^1]);
    }

    [Fact]
    public void Every_mining_ship_beats_every_other_ship_full_of_tools_and_holds_more()
    {
        static bool Miner(ShipType ship) => ShipCatalog.Get(ship).MiningBonus > 0;
        static float Best(ShipType ship)
        {
            var state = new HangarState { ActiveShip = ship };
            return ShipCatalog.Get(ship).WeaponSlots * MiningMath.YieldOf(state, ItemType.MiningLaser1, MaterialType.Iron);
        }
        var others = ShipCatalog.PlayerShips.Where(ship => !Miner(ship)).ToList();
        var miners = ShipCatalog.PlayerShips.Where(Miner).ToList();
        Assert.Equal([ShipType.Mole, ShipType.Mule, ShipType.Mammoth], miners);
        Assert.True(miners.Min(Best) > others.Max(Best));
        Assert.True(miners.Min(ship => ShipCatalog.Get(ship).Cargo) > 2 * others.Max(ship => ShipCatalog.Get(ship).Cargo));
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
        Assert.Equal(12f, MiningMath.Yield(pilot, MaterialType.Iron), 3);
        Assert.Equal(6f, MiningMath.Yield(pilot, MaterialType.Quartz), 3);
        Assert.Equal(8f, MiningMath.YieldOf(pilot, ItemType.CrystalCutter1, MaterialType.Quartz), 3);
        Assert.Equal(4f, MiningMath.YieldOf(pilot, ItemType.CrystalCutter1, MaterialType.Iron), 3);
        Assert.Equal(0f, MiningMath.YieldOf(pilot, ItemType.Laser1, MaterialType.Iron), 3);

        pilot.Skills.Set(SkillType.Mining, 5);
        pilot.Skills.Set(SkillType.RockMining, 2);
        Assert.Equal(13.2f, MiningMath.Yield(pilot, MaterialType.Iron), 3);
        Assert.Equal(6f, MiningMath.Yield(pilot, MaterialType.Quartz), 3);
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
