using System.Numerics;
using SpaceMMO.Shared.Economy;
using SpaceMMO.Shared.Gameplay;
using SpaceMMO.Shared.Movement;
using SpaceMMO.Shared.Protocol;
using SpaceMMO.Shared.World;
using SpaceMMO.ZoneServer;

namespace SpaceMMO.Tests;

public class MapPetTests
{
    private const int TickMs = 50;
    private readonly RecordingMapEvents _events = new();

    private static void Run(Map map, long fromMs, long toMs)
    {
        for (var t = fromMs; t <= toMs; t += TickMs) map.Update(t);
    }

    /// <summary>A player with a pet (its module chosen, two lasers on it in Kill/Defense tests) 40 m from an NPC.</summary>
    private (Map map, ShipEntity player, ShipEntity npc) Setup(PetModule module, ShipType npcType = ShipType.Spartakus)
    {
        var spawner = new SpawnerConfig(npcType, new Vector2(1500, 300), Radius: 1, Count: 1, RespawnDelayMs: 600_000);
        var map = new Map(_events, new Random(3), [spawner]);
        map.Update(0);
        var npc = map.AliveShips.Single();
        var hangar = HangarState.CreateStarter(credits: 100_000_000);
        HangarRules.BuyPet(hangar);
        for (var i = 0; i < 6; i++) HangarRules.UpgradePet(hangar);
        HangarRules.BuyPetModule(hangar, module);
        HangarRules.SetPetModule(hangar, module);
        for (var i = 0; i < 3; i++) HangarRules.BuyItem(hangar, ItemType.Laser3);
        foreach (var item in hangar.Items.Where(item => item.Type == ItemType.Laser3).ToList())
            HangarRules.EquipPet(hangar, item.Id, 1);
        var player = map.SpawnPlayerShip("Alpha", 0, hangar: hangar);
        player.Move = MoveState.Stationary(npc.PositionAt(0) + new Vector2(40, 0), 0);
        return (map, player, npc);
    }

    [Fact]
    public void A_launched_pet_flies_with_its_pilot_and_goes_with_it()
    {
        var (map, player, _) = Setup(PetModule.Defense, ShipType.Ikarus);
        HangarRules.SetPetModule(player.Hangar!, PetModule.None); // only follows
        Assert.Equal(HangarError.None, map.LaunchPet(player, true, 0));
        var pet = map.PetOf(player)!;
        Assert.Equal(EntityKind.Pet, pet.Kind);
        Assert.Equal(player.Id, pet.ToSpawnPacket().OwnerId);
        Assert.True(pet.Stats.LaserDamageMax > 0);
        Assert.Equal(PetCatalog.MaxHull(6), pet.Stats.MaxHull);

        map.MoveTo(player, player.PositionAt(0) + new Vector2(0, 200), 0);
        Run(map, 0, 12_000);
        Assert.True(Vector2.Distance(pet.PositionAt(12_000), player.PositionAt(12_000)) < 15f);

        map.RemovePlayerShip(player);
        Assert.Null(map.Find(pet.Id));
        Assert.True(player.Hangar!.Pet!.Out); // comes out again on the next map
    }

    [Fact]
    public void An_idle_pet_stays_put_while_its_pilot_is_near_and_follows_once_it_is_far()
    {
        var (map, player, _) = Setup(PetModule.Defense, ShipType.Ikarus);
        HangarRules.SetPetModule(player.Hangar!, PetModule.None);
        map.LaunchPet(player, true, 0);
        var pet = map.PetOf(player)!;
        Run(map, 0, 2000);
        var settled = pet.PositionAt(2000);
        Assert.False(pet.Move.IsMovingAt(2000));

        // A short hop: the pilot stays within reach, the pet does not budge.
        map.MoveTo(player, player.PositionAt(2000) + new Vector2(0, 10), 2000);
        Run(map, 2050, 6000);
        Assert.Equal(settled, pet.PositionAt(6000));

        // A long flight: the pet follows behind, picking new spots.
        map.MoveTo(player, player.PositionAt(6000) + new Vector2(0, 300), 6000);
        var spots = new HashSet<Vector2>();
        for (var t = 6050L; t <= 12_000; t += TickMs)
        {
            map.Update(t);
            spots.Add(pet.Move.To);
        }
        Assert.True(spots.Count >= 3);
        var behind = Vector2.Dot(pet.PositionAt(12_000) - player.PositionAt(12_000), player.Move.Direction);
        Assert.True(behind < 0); // it trails the pilot

        Run(map, 12_050, 30_000); // the pilot has stopped; the pet comes to rest near it
        Assert.True(Vector2.Distance(pet.PositionAt(30_000), player.PositionAt(30_000)) <= PetBrain.StayDistance);
        Assert.False(pet.Move.IsMovingAt(30_000));
    }

    [Fact]
    public void A_defending_pet_circles_its_target()
    {
        var (map, player, npc) = Setup(PetModule.Defense, ShipType.Korybant); // never fires, never dies here
        map.LaunchPet(player, true, 0);
        var pet = map.PetOf(player)!;
        map.SelectTarget(player, npc.Id, 0);
        map.SetAttacking(player, true, 0);
        Run(map, 0, 3000);

        var aim = npc.PositionAt(3000);
        var angles = new List<float>();
        for (var t = 3050L; t <= 20_000; t += TickMs)
        {
            map.Update(t);
            if (t % 1000 != 0) continue;
            var from = pet.PositionAt(t) - npc.PositionAt(t);
            angles.Add(MathF.Atan2(from.Y, from.X));
            Assert.True(from.Length() <= pet.Stats.LaserRange); // keeps firing range
        }
        Assert.True(angles.Max() - angles.Min() > 1.5f); // went well round it
    }

    [Fact]
    public void A_defending_pet_fires_at_the_pilots_target_and_its_kills_pay_the_pilot()
    {
        var (map, player, npc) = Setup(PetModule.Defense, ShipType.Ikarus);
        map.LaunchPet(player, true, 0);
        var pet = map.PetOf(player)!;
        map.SelectTarget(player, npc.Id, 0);
        map.SetAttacking(player, true, 0);

        Run(map, 0, 30_000);

        Assert.Contains(_events.Shots, s => s.attacker == pet.Id && s.target == npc.Id);
        Assert.True(npc.IsDead);
        Assert.Contains(_events.Rewards, r => r.player == player.Id);
    }

    [Fact]
    public void A_defending_pet_answers_whoever_attacks_its_pilot()
    {
        var (map, player, npc) = Setup(PetModule.Defense);
        map.LaunchPet(player, true, 0);
        var pet = map.PetOf(player)!;
        map.SelectTarget(npc, player.Id, 0);
        map.SetAttacking(npc, true, 0);

        Run(map, 0, 5000);

        Assert.Contains(_events.Shots, s => s.attacker == pet.Id && s.target == npc.Id);
    }

    [Fact]
    public void A_kamikaze_pet_blows_up_on_the_target_and_can_go_out_again_at_once()
    {
        var (map, player, npc) = Setup(PetModule.Kamikaze);
        player.Stats = player.Stats with { LaserDamageMin = 0, LaserDamageMax = 0 }; // only the pet hurts it
        map.LaunchPet(player, true, 0);
        var pet = map.PetOf(player)!;
        map.SelectTarget(player, npc.Id, 0);
        map.SetAttacking(player, true, 0);

        Run(map, 0, 10_000);

        Assert.True(pet.IsDead);
        Assert.Null(map.PetOf(player));
        Assert.Contains(_events.RocketHits, h => h.attacker == pet.Id && h.damage == PetCatalog.MaxHull(6) * PetCatalog.KamikazeHullFactor);
        Assert.Contains($"pet lost {player.Id}", _events.Log);
        Assert.False(player.Hangar!.Pet!.Out);
        Assert.Equal(HangarError.None, map.LaunchPet(player, true, 10_000));
    }

    [Fact]
    public void A_collecting_pet_picks_up_the_pilots_loot()
    {
        var (map, player, npc) = Setup(PetModule.Collect, ShipType.Ikarus);
        player.Stats = player.Stats with { LaserDamageMin = 2000, LaserDamageMax = 2000, HitChance = 1f };
        map.LaunchPet(player, true, 0);
        map.SelectTarget(player, npc.Id, 0);
        map.SetAttacking(player, true, 0);

        Run(map, 0, 20_000);

        Assert.True(npc.IsDead);
        Assert.NotEmpty(_events.Loot);
        Assert.Contains(_events.LootGone, gone => gone.collected);
        Assert.Empty(map.LootBoxes);
    }

    [Fact]
    public void A_pilot_may_lock_onto_its_own_pet_and_fire_at_it()
    {
        var (map, player, _) = Setup(PetModule.Defense, ShipType.Ikarus);
        map.LaunchPet(player, true, 0);
        var pet = map.PetOf(player)!;
        Run(map, 0, 2000);

        map.SelectTarget(player, pet.Id, 2000);
        map.SetAttacking(player, true, 2000);
        Assert.Equal(pet.Id, player.TargetId);
        Assert.True(player.Attacking);
        Run(map, 2050, 8000);

        Assert.True(pet.Hull < pet.Stats.MaxHull);
        Assert.NotEqual(pet.Id, pet.TargetId); // its defence does not turn it on itself
    }
}
