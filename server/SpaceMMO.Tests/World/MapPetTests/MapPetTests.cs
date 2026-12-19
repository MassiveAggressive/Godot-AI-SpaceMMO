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
        var player = map.SpawnPlayerShip("Alpha", 0, hangar: PetHangar(module));
        player.Move = MoveState.Stationary(npc.PositionAt(0) + new Vector2(40, 0), 0);
        return (map, player, npc);
    }

    /// <summary>A hangar with a level 6 pet, <paramref name="module"/> chosen and three LZ-3 on it.</summary>
    private static HangarState PetHangar(PetModule module)
    {
        var hangar = HangarState.CreateStarter(credits: 100_000_000);
        HangarRules.BuyPet(hangar);
        for (var i = 0; i < 6; i++) HangarRules.UpgradePet(hangar);
        HangarRules.BuyPetModule(hangar, module);
        HangarRules.SetPetModule(hangar, module);
        for (var i = 0; i < 3; i++) HangarRules.BuyItem(hangar, ItemType.Laser3);
        foreach (var item in hangar.Items.Where(item => item.Type == ItemType.Laser3).ToList())
            HangarRules.EquipPet(hangar, item.Id);
        return hangar;
    }

    [Fact]
    public void FollowingPetSlowsDownInATurnAndGathersSpeedAgain()
    {
        var (map, player, _) = Setup(PetModule.Defense, ShipType.Ikarus);
        HangarRules.SetPetModule(player.Hangar!, PetModule.None);
        map.LaunchPet(player, true, 0);
        var pet = map.PetOf(player)!;
        map.MoveTo(player, player.PositionAt(0) + new Vector2(500, 0), 0);
        Run(map, 50, 12_000);
        var cruising = pet.Move.Speed;
        Assert.True(cruising > player.Move.Speed * 0.9f, $"{cruising}");

        map.MoveTo(player, player.PositionAt(12_000) + new Vector2(0, 500), 12_000); // a quarter turn
        var slowest = cruising;
        for (var t = 12_050L; t <= 13_000; t += TickMs)
        {
            map.Update(t);
            slowest = Math.Min(slowest, pet.Move.Speed);
        }
        Assert.True(slowest < cruising * 0.75f, $"{slowest} of {cruising}");
        Run(map, 13_050, 20_000);
        Assert.True(pet.Move.Speed > slowest + 3f, $"{pet.Move.Speed} after {slowest}");
    }

    [Fact]
    public void FollowingPetSlowsTheMoreTheSharperItTurns()
    {
        var east = new Vector2(1, 0);
        Assert.Equal(1f, PetBrain.TurnSpeedShare(east, east), 3);
        Assert.Equal(0.72f, PetBrain.TurnSpeedShare(east, new Vector2(0, 1)), 3);
        Assert.Equal(1f, PetBrain.TurnSpeedShare(east, new Vector2(1, 0.4f)), 3); // a small correction is free
        Assert.Equal(PetBrain.SharpestTurnSpeedShare, PetBrain.TurnSpeedShare(east, -east), 3);
        Assert.True(PetBrain.TurnSpeedShare(east, new Vector2(1, 1)) > PetBrain.TurnSpeedShare(east, new Vector2(-1, 1)));
    }

    [Fact]
    public void A_pet_keeps_up_with_a_pilot_steered_with_the_button_held()
    {
        var (map, player, _) = Setup(PetModule.Defense, ShipType.Ikarus);
        HangarRules.SetPetModule(player.Hangar!, PetModule.None);
        map.LaunchPet(player, true, 0);
        var pet = map.PetOf(player)!;
        // A new target every tenth of a second, the course bending a little each time (a wide curve).
        var heading = 0f;
        var slowest = float.MaxValue;
        for (var t = 0L; t <= 20_000; t += TickMs)
        {
            if (t % 100 == 0)
            {
                heading += 0.03f;
                var position = player.PositionAt(t);
                map.MoveTo(player, position + new Vector2(MathF.Cos(heading), MathF.Sin(heading)) * 40f, t);
            }
            map.Update(t);
            if (t >= 8_000) slowest = Math.Min(slowest, pet.Move.Speed);
        }
        // It may ease off a little in the curve, but never crawls (it used to drop to 3 m/s).
        Assert.True(slowest > player.Move.Speed * 0.8f, $"{slowest} of {player.Move.Speed}");
        Assert.True(Vector2.Distance(pet.PositionAt(20_000), player.PositionAt(20_000)) < PetBrain.LostAt);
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
        Assert.True(Vector2.Distance(pet.PositionAt(12_000), player.PositionAt(12_000)) <= PetBrain.ArriveReach + 2f);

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

        // A long flight: the pet closes in, then keeps a place round the pilot, never faster than it once there.
        map.MoveTo(player, player.PositionAt(6000) + new Vector2(0, 900), 6000);
        Run(map, 6050, 30_000);
        Assert.True(pet.Move.IsMovingAt(30_000));
        Assert.True(pet.Move.Speed <= player.Move.Speed + 0.01f, $"{pet.Move.Speed} > {player.Move.Speed}");
        Assert.True(Vector2.Distance(pet.PositionAt(30_000), player.PositionAt(30_000)) <= PetBrain.TrailMaxDistance + 1f);

        Run(map, 30_050, 50_000); // the pilot has stopped; the pet comes up next to it and rests
        Assert.True(Vector2.Distance(pet.PositionAt(50_000), player.PositionAt(50_000)) <= PetBrain.ArriveReach + 2f);
        Assert.False(pet.Move.IsMovingAt(50_000));
    }

    [Fact]
    public void A_following_pet_brakes_gently_and_soon_rests_once_its_pilot_stops()
    {
        var (map, player, _) = Setup(PetModule.Defense, ShipType.Ikarus);
        HangarRules.SetPetModule(player.Hangar!, PetModule.None);
        map.LaunchPet(player, true, 0);
        var pet = map.PetOf(player)!;
        map.MoveTo(player, player.PositionAt(0) + new Vector2(0, 600), 0);
        var stopMs = player.Move.ArrivalTimeMs;
        Run(map, 50, stopMs);
        var cruising = pet.Move.Speed;
        Assert.True(cruising > player.Move.Speed * 0.9f, $"{cruising}");

        // Not all at once: a second after the pilot stopped it is still well under way...
        Run(map, stopMs + 50, stopMs + 1000);
        Assert.True(pet.Move.IsMovingAt(stopMs + 1000));
        Assert.True(pet.Move.Speed > cruising * 0.25f, $"{pet.Move.Speed} of {cruising}");
        // ...and it does not crawl for long: it rests soon after braking all the way, near the pilot.
        var restsBy = stopMs + (long)(cruising / PetBrain.ArriveBraking * 1000) + 1500;
        Run(map, stopMs + 1050, restsBy);
        Assert.False(pet.Move.IsMovingAt(restsBy));
        Assert.True(Vector2.Distance(pet.PositionAt(restsBy), player.PositionAt(restsBy)) <= PetBrain.ArriveReach + 2f);
    }

    [Fact]
    public void A_defending_pet_takes_a_new_random_place_in_range_every_few_seconds()
    {
        var (map, player, npc) = Setup(PetModule.Defense, ShipType.Korybant); // never fires, never dies here
        map.LaunchPet(player, true, 0);
        var pet = map.PetOf(player)!;
        map.SelectTarget(player, npc.Id, 0);
        map.SetAttacking(player, true, 0);
        Run(map, 0, 6000);

        // Its places as seen from the target (which drifts a little): a new one is a new side of it.
        var places = new List<Vector2>();
        var standing = 0;
        for (var t = 6050L; t <= 30_000; t += TickMs)
        {
            map.Update(t);
            var place = pet.Move.To - npc.PositionAt(t);
            if (places.Count == 0 || Vector2.Distance(places[^1], place) > 6f) places.Add(place);
            if (!pet.Move.IsMovingAt(t)) standing++;
            if (t % 1000 == 0) Assert.True(Vector2.Distance(pet.PositionAt(t), npc.PositionAt(t)) <= pet.Stats.LaserRange);
        }
        // About one place every 2.5-4.5 s, not a stream of steps round the target, and it stands at each a while.
        Assert.InRange(places.Count, 4, 12);
        Assert.True(standing > 100, $"stood {standing} ticks");
        Assert.Contains(_events.Shots, s => s.attacker == pet.Id && s.target == npc.Id);
    }

    [Fact]
    public void A_pet_sets_off_slowly_catches_up_and_then_keeps_its_pilots_speed()
    {
        var (map, player, _) = Setup(PetModule.Defense, ShipType.Ikarus);
        HangarRules.SetPetModule(player.Hangar!, PetModule.None);
        map.LaunchPet(player, true, 0);
        var pet = map.PetOf(player)!;
        Run(map, 0, 2000);
        Assert.False(pet.Move.IsMovingAt(2000));

        map.MoveTo(player, player.PositionAt(2000) + new Vector2(0, 900), 2000);
        var speeds = new List<float>();
        for (var t = 2050L; t <= 26_000; t += TickMs)
        {
            map.Update(t);
            if (pet.Move.IsMovingAt(t) && (speeds.Count == 0 || speeds[^1] != pet.Move.Speed)) speeds.Add(pet.Move.Speed);
        }
        Assert.True(speeds[0] <= PetBrain.StartSpeed + 0.01f, $"set off at {speeds[0]}");
        Assert.True(speeds.Max() > player.Move.Speed + 1f, $"never sped up past {player.Move.Speed} to catch up: {speeds.Max()}");
        Assert.True(speeds.Count >= 4); // in steps, not at once
        for (var i = 1; i < speeds.Count; i++)
            if (speeds[i] > speeds[i - 1])
                Assert.True(speeds[i] - speeds[i - 1] <= PetBrain.Acceleration * 0.5f, $"{speeds[i - 1]} -> {speeds[i]}");
        Assert.Equal(player.Move.Speed, pet.Move.Speed, 0.01f); // caught up: the pilot's speed
    }

    /// <summary>Gives the pilot a rocket launcher with rockets; it fires only those, no lasers.</summary>
    private static void RocketsOnly(Map map, ShipEntity player, ShipEntity npc)
    {
        var hangar = player.Hangar!;
        HangarRules.BuyItem(hangar, ItemType.RocketLauncher1);
        HangarRules.Equip(hangar, hangar.Items.Last().Id);
        HangarRules.BuyAmmo(hangar, AmmoType.Rocket1, 50);
        hangar.AutoRockets = false;
        map.SelectTarget(player, npc.Id, 0);
    }

    [Fact]
    public void A_defending_pet_joins_a_pilot_firing_only_rockets()
    {
        var (map, player, npc) = Setup(PetModule.Defense, ShipType.Korybant);
        RocketsOnly(map, player, npc);
        map.LaunchPet(player, true, 0);
        var pet = map.PetOf(player)!;
        map.LaunchRockets(player);
        Run(map, 0, 5000);

        Assert.False(player.Attacking);
        Assert.Contains(_events.RocketHits, h => h.attacker == player.Id);
        Assert.Contains(_events.Shots, s => s.attacker == pet.Id && s.target == npc.Id);
    }

    [Fact]
    public void A_kamikaze_pet_goes_for_a_target_hit_only_by_rockets()
    {
        var (map, player, npc) = Setup(PetModule.Kamikaze);
        RocketsOnly(map, player, npc);
        map.LaunchPet(player, true, 0);
        var pet = map.PetOf(player)!;
        map.LaunchRockets(player);
        Run(map, 0, 10_000);

        Assert.True(pet.IsDead);
        Assert.Contains(_events.RocketHits, h => h.attacker == pet.Id && h.target == npc.Id);
    }

    [Fact]
    public void A_kamikaze_pet_flies_at_full_speed_from_the_start()
    {
        var (map, player, npc) = Setup(PetModule.Kamikaze, ShipType.Korybant);
        player.Move = MoveState.Stationary(npc.PositionAt(0) + new Vector2(200, 0), 0);
        player.Stats = player.Stats with { LaserDamageMin = 0, LaserDamageMax = 0, LaserRange = 1000 };
        map.LaunchPet(player, true, 0);
        var pet = map.PetOf(player)!;
        Run(map, 0, 1000);
        map.SelectTarget(player, npc.Id, 1000);
        map.SetAttacking(player, true, 1000);
        for (var t = 1050L; t <= 10_000 && !pet.IsDead; t += TickMs)
        {
            map.Update(t);
            if (pet.Move.IsMovingAt(t)) Assert.Equal(pet.MoveSpeed, pet.Move.Speed, 0.01f);
        }
        Assert.True(pet.IsDead);
    }

    [Fact]
    public void A_kamikaze_pet_does_not_turn_back_once_it_set_off()
    {
        var (map, player, npc) = Setup(PetModule.Kamikaze);
        player.Stats = player.Stats with { LaserDamageMin = 0, LaserDamageMax = 0 };
        map.LaunchPet(player, true, 0);
        var pet = map.PetOf(player)!;
        map.SelectTarget(player, npc.Id, 0);
        map.SetAttacking(player, true, 0);
        Run(map, 0, 600);
        map.SetAttacking(player, false, 600); // the pilot stops, and even drops the target
        map.SelectTarget(player, 0, 600);

        Run(map, 650, 10_000);

        Assert.True(pet.IsDead);
        Assert.Contains(_events.RocketHits, h => h.attacker == pet.Id && h.target == npc.Id);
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
    public void The_pets_fire_does_not_draw_an_npc_to_a_gate()
    {
        // A spartakus close to a gate goes for the pilot; the pet answers it; the pilot flies into the gate's shelter.
        var gate = MapCatalog.Default.Gates[0].Position;
        var toward = Vector2.Normalize(WorldConfig.StationPosition - gate);
        var spawner = new SpawnerConfig(ShipType.Spartakus, gate + toward * 170, Radius: 1, Count: 1, RespawnDelayMs: 600_000);
        var map = new Map(_events, new Random(3), [spawner]);
        map.Update(0);
        var npc = map.AliveShips.Single();
        npc.Move = MoveState.Stationary(gate + toward * 170, 0);
        var player = map.SpawnPlayerShip("Alpha", 0, hangar: PetHangar(PetModule.Defense));
        player.Move = MoveState.Stationary(gate + toward * (NpcBrain.GateShelter + 50), 0);
        map.LaunchPet(player, true, 0);
        var pet = map.PetOf(player)!;
        map.SelectTarget(npc, player.Id, 0);
        map.SetAttacking(npc, true, 0);
        Run(map, 0, 5000);
        Assert.Contains(_events.Shots, s => s.attacker == pet.Id && s.target == npc.Id);

        map.MoveTo(player, gate, 5000);
        for (var t = 5050L; t <= 20_000; t += TickMs)
        {
            map.Update(t);
            if (t >= 10_000) Assert.NotEqual(player.Id, npc.TargetId);
            if (Vector2.Distance(player.PositionAt(t), gate) < WorldConfig.GateRange)
                Assert.True(Vector2.Distance(npc.PositionAt(t), gate) >= NpcBrain.GateKeepOut - 5);
        }
    }

    [Fact]
    public void Npcs_never_fire_at_pets_a_pets_attack_turns_them_on_its_pilot()
    {
        var (map, player, npc) = Setup(PetModule.Defense, ShipType.Ikarus);
        player.Stats = player.Stats with { LaserRange = 1 }; // the pilot never hits: only the pet does
        npc.Stats = npc.Stats with { MaxHull = 10_000_000 }; // outlives the pet's lasers
        npc.Hull = npc.Stats.MaxHull;
        map.LaunchPet(player, true, 0);
        var pet = map.PetOf(player)!;
        Assert.False(map.MayAttack(npc, pet));
        map.SelectTarget(player, npc.Id, 0);
        map.SetAttacking(player, true, 0);

        Run(map, 0, 6000);

        Assert.Contains(_events.Shots, s => s.attacker == pet.Id && s.target == npc.Id);
        Assert.DoesNotContain(_events.Shots, s => s.attacker == player.Id);
        Assert.Equal(player.Id, npc.TargetId);
        Assert.DoesNotContain(_events.Shots, s => s.attacker == npc.Id && s.target == pet.Id);
        Assert.Contains(_events.Shots, s => s.attacker == npc.Id && s.target == player.Id);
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
        Assert.True(player.Hangar.PetMaterialsHeld > 0); // into the pet's own hold
        Assert.Equal(0, player.Hangar.MaterialsHeld);
    }

    [Fact]
    public void A_collecting_pet_with_a_full_hold_leaves_the_loot_and_follows()
    {
        var (map, player, npc) = Setup(PetModule.Collect, ShipType.Ikarus);
        player.Hangar!.Pet!.Materials[MaterialType.Quartz] = player.Hangar.PetCargoCapacity;
        player.Stats = player.Stats with { LaserDamageMin = 2000, LaserDamageMax = 2000, HitChance = 1f };
        map.LaunchPet(player, true, 0);
        map.SelectTarget(player, npc.Id, 0);
        map.SetAttacking(player, true, 0);

        Run(map, 0, 20_000);

        Assert.True(npc.IsDead);
        Assert.NotEmpty(map.LootBoxes); // nobody took it
        var pet = map.PetOf(player)!;
        Assert.True(Vector2.Distance(pet.PositionAt(20_000), player.PositionAt(20_000)) <= PetBrain.StayDistance + 1f);
    }

    [Fact]
    public void A_kamikaze_pet_blows_up_on_a_moving_target_without_flying_past_it()
    {
        var (map, player, npc) = Setup(PetModule.Kamikaze, ShipType.Korybant);
        map.LaunchPet(player, true, 0);
        var pet = map.PetOf(player)!;
        Run(map, 0, 1000);
        map.MoveTo(npc, npc.PositionAt(1000) + new Vector2(300, 0), 1000); // crossing in front of it
        map.SelectTarget(player, npc.Id, 1000);
        map.SetAttacking(player, true, 1000);
        var closest = float.MaxValue;
        var turnedBack = false;
        var last = pet.Move.Direction;
        for (var t = 1050L; t <= 20_000 && !pet.IsDead; t += TickMs)
        {
            map.Update(t);
            if (pet.IsDead) break;
            closest = Math.Min(closest, Vector2.Distance(pet.PositionAt(t), npc.PositionAt(t)));
            if (pet.Move.Direction != Vector2.Zero && last != Vector2.Zero && Vector2.Dot(pet.Move.Direction, last) < 0f) turnedBack = true;
            if (pet.Move.Direction != Vector2.Zero) last = pet.Move.Direction;
        }
        Assert.True(pet.IsDead, $"never hit (closest {closest:F1} m)");
        Assert.False(turnedBack);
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
