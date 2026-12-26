using System.Numerics;
using SpaceMMO.Shared.Economy;
using SpaceMMO.Shared.Movement;
using SpaceMMO.Shared.Progression;
using SpaceMMO.Shared.World;
using SpaceMMO.ZoneServer;

namespace SpaceMMO.Tests;

public class MapOreTests
{
    private const int TickMs = 50;
    private readonly RecordingMapEvents _events = new();

    private static void Run(Map map, long fromMs, long toMs)
    {
        for (var t = fromMs; t <= toMs; t += TickMs) map.Update(t);
    }

    /// <summary>One field of <paramref name="count"/> crystals, no NPCs.</summary>
    private Map FieldMap(int count = 5, int growMs = 2000) =>
        new(_events, new Random(7), [], MapCatalog.Get(MapCatalog.PirateFields),
            oreFields: [new OreFieldConfig(new Vector2(1000, 600), Radius: 50, count, growMs)]);

    [Fact]
    public void A_field_is_full_from_the_start_and_its_crystals_lie_in_it()
    {
        var map = FieldMap(count: 6);
        map.Update(0);
        Assert.Equal(6, map.Ores.Count);
        Assert.Equal(6, _events.OresSpawned.Count);
        Assert.All(map.Ores, ore => Assert.True(Vector2.Distance(ore.Position, new Vector2(1000, 600)) <= 50.01f));
        Assert.Equal(6, map.Ores.Select(o => o.Id).Distinct().Count());
    }

    private static HangarState Miner()
    {
        var hangar = Hangars.Veteran(credits: 10_000_000);
        hangar.Skills.Lines = [.. hangar.Skills.Lines.Append(SkillLine.Mining).Distinct()];
        foreach (var item in hangar.Items) item.KeepAt(Place.AtStation(hangar.Station));
        var tool = new OwnedItem { Id = hangar.NextItemId++, Type = ItemType.MiningLaser1, At = Hangars.Home };
        hangar.Items.Add(tool);
        Assert.True(HangarRules.Equip(hangar, tool.Id, hangar.ActiveShip).Ok);
        return hangar;
    }

    [Fact]
    public void A_small_crystal_is_mined_from_a_distance_and_the_field_grows_another()
    {
        var map = FieldMap(count: 3, growMs: 60_000);
        map.Update(0);
        var ore = map.Ores[0];
        var amount = ore.Amount;
        var player = map.SpawnPlayerShip("Alpha", 0, position: ore.Position + new Vector2(20, 0), hangar: Miner());
        map.CollectOre(player, ore.Id, 0);
        Assert.False(player.Move.IsMovingAt(0)); // it does not fly onto it
        Run(map, 0, 58_000);
        Assert.Equal([(player.Id, ore)], _events.OresCollected);
        Assert.Equal(amount, player.Hangar!.MaterialCount(ore.Type));
        Assert.Equal(2, map.Ores.Count);
        Run(map, 58_050, 120_000);
        Assert.Equal(3, map.Ores.Count);
    }

    [Fact]
    public void Without_a_tool_no_ore_is_taken_not_even_a_small_piece()
    {
        var map = FieldMap(count: 1);
        map.Update(0);
        var ore = map.Ores[0];
        var amount = ore.Amount;
        var player = map.SpawnPlayerShip("Alpha", 0, position: ore.Position);
        map.CollectOre(player, ore.Id, 0);
        Assert.Contains($"no tool {player.Id}", _events.Log);
        Run(map, 0, 10_000);
        Assert.Empty(_events.OresCollected);
        Assert.Equal(amount, ore.Amount);
    }

    [Fact]
    public void A_rich_field_turns_up_somewhere_and_goes_when_its_time_is_over_or_it_is_empty()
    {
        const int lifetime = 200_000;
        var rich = new RichOre(1000, 1000, LifetimeMs: lifetime, Radius: 60, Count: 4, [(MaterialType.Rhodium, 1)]);
        var definition = MapCatalog.Get(MapCatalog.MiningMap);
        var map = new Map(_events, new Random(3), [], definition, richOre: rich);
        Run(map, 0, 950);
        Assert.Empty(map.Ores);
        Run(map, 1000, 1000);
        Assert.Equal(4, map.Ores.Count);
        var center = Assert.Single(_events.RichFields);
        Assert.True(definition.Contains(center));
        Assert.All(definition.Shelters, shelter => Assert.True(Vector2.Distance(shelter, center) > NpcBrain.ShelterKeepOut));
        Assert.All(map.Ores, ore => Assert.Equal(MaterialType.Rhodium, ore.Type));

        Run(map, 1050, 1050 + lifetime); // time is over: the rest goes, another comes later
        Assert.Empty(map.Ores);
        Assert.Equal(4, _events.OresVanished.Count);
        Run(map, 1100 + lifetime, 2100 + lifetime);
        Assert.Equal(2, _events.RichFields.Count);
        Assert.Equal(4, map.Ores.Count);

        // Emptied before its time: gone at once, none left to vanish.
        var player = map.SpawnPlayerShip("Alpha", 2100 + lifetime, position: map.Ores[0].Position, hangar: Miner());
        var t = 2100L + lifetime;
        while (_events.OresCollected.Count < 4 && t < 2000 + 2 * lifetime && _events.OresVanished.Count == 4)
        {
            if (player.MineOreId == 0 && map.Ores.Count > 0)
            {
                player.Move = MoveState.Stationary(map.Ores[0].Position, t);
                map.CollectOre(player, map.Ores[0].Id, t);
            }
            map.Update(t += TickMs);
        }
        Assert.Equal(4, _events.OresCollected.Count);
        Assert.Equal(4, _events.OresVanished.Count);
        Run(map, t + TickMs, t + 1500);
        Assert.Equal(3, _events.RichFields.Count);
    }

    [Fact]
    public void An_unknown_crystal_is_ignored()
    {
        var map = FieldMap(count: 1);
        map.Update(0);
        var player = map.SpawnPlayerShip("Alpha", 0, position: new Vector2(300, 300));
        map.CollectOre(player, 999, 0);
        Assert.Equal(0, player.MineOreId);
        Assert.False(player.Move.IsMovingAt(0));
    }

    [Fact]
    public void A_collecting_pet_leaves_ore_alone()
    {
        var map = FieldMap(count: 1, growMs: 600_000);
        map.Update(0);
        var ore = map.Ores[0];
        var hangar = Hangars.VeteranWithHelpers(credits: 10_000_000);
        Assert.True(HangarRules.BuyPet(hangar).Ok);
        HangarRules.SetShipPet(hangar, hangar.Pets[^1].Id, true);
        Assert.True(HangarRules.BuyPetModule(hangar, PetModule.Collect).Ok);
        Assert.True(HangarRules.FitPetModule(hangar, PetModule.Collect, true).Ok);
        Assert.True(HangarRules.SetPetModule(hangar, PetModule.Collect).Ok);
        var player = map.SpawnPlayerShip("Alpha", 0, position: ore.Position + new Vector2(40, 0), hangar: hangar);
        Assert.Equal(HangarError.None, map.LaunchPet(player, true, 0));
        Run(map, 0, 15_000);
        Assert.Empty(_events.OresCollected);
        Assert.Equal(0, hangar.PetMaterialsHeld);
    }

    [Fact]
    public void Bigger_crystals_are_rarer()
    {
        var random = new Random(3);
        var rolls = Enumerable.Range(0, 20_000).Select(_ => MaterialCatalog.RollOreAmount(MaterialType.Quartz, random)).ToList();
        Assert.True(rolls.Count(n => n < 60) > rolls.Count(n => n is >= 80 and < 100));
        Assert.True(rolls.Count(n => n is >= 80 and < 100) > rolls.Count(n => n >= 130));
    }
}
