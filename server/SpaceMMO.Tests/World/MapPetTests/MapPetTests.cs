using System.Numerics;
using SpaceMMO.Shared.Economy;
using SpaceMMO.Shared.Progression;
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

    /// <summary>A hangar with a level 6 pet (8 for the kamikaze module), <paramref name="module"/> chosen and three LZ-3 on it.</summary>
    private static HangarState PetHangar(PetModule module)
    {
        var hangar = Hangars.VeteranWithHelpers(credits: 100_000_000).Without(SkillType.ShipBastion);
        HangarRules.BuyPet(hangar);
        HangarRules.SetShipPet(hangar, hangar.Pets[^1].Id, true);
        hangar.Skills.Set(SkillType.PetControl, module == PetModule.Kamikaze ? 4 : 3);
        HangarRules.BuyPetModule(hangar, module);
        HangarRules.FitPetModule(hangar, module, true);
        HangarRules.SetPetModule(hangar, module);
        for (var i = 0; i < 3; i++) HangarRules.BuyItem(hangar, ItemType.Laser3);
        foreach (var item in hangar.Items.Where(item => item.Type == ItemType.Laser3).ToList())
            HangarRules.EquipPet(hangar, item.Id);
        return hangar;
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
        Assert.True(Vector2.Distance(pet.PositionAt(12_000), player.PositionAt(12_000)) <= PetBrain.RestMaxDistance + PetBrain.CatchUpFrom);

        map.RemovePlayerShip(player);
        Assert.Null(map.Find(pet.Id));
        Assert.True(player.Hangar!.ActivePet!.Out); // comes out again on the next map
    }

    [Fact]
    public void Another_pet_put_with_the_ship_calls_the_one_outside_back()
    {
        var (map, player, _) = Setup(PetModule.Defense, ShipType.Ikarus);
        var hangar = player.Hangar!;
        Assert.Equal(HangarError.None, map.LaunchPet(player, true, 0));
        var first = map.PetOf(player)!;
        HangarRules.BuyPet(hangar);
        HangarRules.SetShipPet(hangar, hangar.Pets[1].Id, true);
        map.RefreshPet(player);
        Assert.Null(map.PetOf(player));
        Assert.Null(map.Find(first.Id));
        Assert.All(hangar.Pets, pet => Assert.False(pet.Out));
        Assert.Equal(HangarError.None, map.LaunchPet(player, true, 0));
        Assert.True(hangar.Pets[1].Out);

        // Another ship with the same pet: it stays out. One that takes none: it goes in.
        HangarRules.BuyShip(hangar, ShipType.Falcon);
        HangarRules.SetShipPet(hangar, hangar.Pets[1].Id, true, ShipType.Falcon);
        HangarRules.ActivateShip(hangar, ShipType.Falcon);
        map.ApplyLoadout(player, 0);
        Assert.NotNull(map.PetOf(player));
        HangarRules.ActivateShip(hangar, ShipType.Starter);
        map.ApplyLoadout(player, 0);
        Assert.Null(map.PetOf(player));
        Assert.False(hangar.Pets[1].Out);
        Assert.Equal(HangarError.PetNotOnShip, map.LaunchPet(player, true, 0));
    }

    /// <summary>Its rest spot by the pilot (as the brain keeps it now).</summary>
    private static Vector2 RestOf(ShipEntity pet, ShipEntity player, long atMs) => player.PositionAt(atMs) + pet.PetBrain!.Rest;

    [Fact]
    public void A_following_pet_goes_a_moment_after_its_pilot_and_rests_by_it_while_it_stands()
    {
        var (map, player, _) = Setup(PetModule.Defense, ShipType.Ikarus);
        HangarRules.SetPetModule(player.Hangar!, PetModule.None);
        map.LaunchPet(player, true, 0);
        var pet = map.PetOf(player)!;
        Run(map, 0, 4000);
        var west = new Vector2(-1, 0); // stays on the map (no radiation)
        var start = pet.Move;
        Assert.False(start.IsMovingAt(4000));
        map.MoveTo(player, player.PositionAt(4000) + west * 800, 4000);
        var stopMs = player.Move.ArrivalTimeMs;

        // It stays a moment, then goes after the pilot, correcting its course about once a second.
        Run(map, 4050, 4000 + PetBrain.ReactionMs - 300);
        Assert.Equal(start, pet.Move);
        var courses = 0;
        var last = pet.Move;
        for (var t = 4000 + PetBrain.ReactionMs - 250; t < stopMs; t += TickMs)
        {
            map.Update(t);
            if (pet.Move != last) courses++;
            last = pet.Move;
            var rest = pet.PetBrain!.Rest.Length();
            Assert.True(rest is >= PetBrain.RestMinDistance - 0.01f and <= PetBrain.RestMaxDistance + 0.01f, $"rest {rest}");
            if (t >= 16_000) // a second late, a quarter faster than the pilot: it has caught up by then, behind it
            {
                var from = pet.PositionAt(t) - player.PositionAt(t);
                // About a second of the ship's flight behind it (where the ship was at the last correction).
                Assert.True(from.Length() <= player.Move.Speed * PetBrain.FollowEveryMs / 1000f + 6f, $"away {from.Length()} at {t}");
                Assert.True(Vector2.Dot(from, west) < 0f, $"not behind at {t}");
            }
        }
        Assert.True(pet.Move.IsMovingAt(stopMs - 50));
        var seconds = (stopMs - 4000) / 1000f;
        Assert.True(courses <= seconds * 1000 / PetBrain.FollowEveryMs + 4, $"{courses} courses in {seconds} s");

        // The pilot stops: the pet comes to its rest spot (not on the ship) and stays there while the pilot stands.
        Run(map, stopMs, stopMs + 4000);
        var at = pet.PositionAt(stopMs + 4000);
        Assert.True(Vector2.Distance(at, RestOf(pet, player, stopMs + 4000)) <= PetBrain.CaughtUpWithin + 0.01f);
        Assert.True(Vector2.Distance(at, player.PositionAt(stopMs + 4000)) >= PetBrain.RestMinDistance - PetBrain.CaughtUpWithin);
        for (var t = stopMs + 4050; t <= stopMs + 30_000; t += TickMs)
        {
            map.Update(t);
            Assert.False(pet.Move.IsMovingAt(t), $"moving at {t}");
            Assert.Equal(at, pet.PositionAt(t));
        }
    }

    [Fact]
    public void A_following_pet_heads_for_the_ship_itself_not_where_it_turned_to()
    {
        var (map, player, _) = Setup(PetModule.Defense, ShipType.Ikarus);
        HangarRules.SetPetModule(player.Hangar!, PetModule.None);
        map.LaunchPet(player, true, 0);
        var pet = map.PetOf(player)!;
        Run(map, 0, 2000);
        map.MoveTo(player, player.PositionAt(2000) + new Vector2(-600, 0), 2000); // west, on the map
        Run(map, 2050, 12_000);
        map.MoveTo(player, player.PositionAt(12_000) + new Vector2(0, 600), 12_000); // a sharp turn: south
        var last = pet.Move;
        for (var t = 12_050L; t <= 20_000; t += TickMs)
        {
            map.Update(t);
            if (pet.Move == last) continue;
            last = pet.Move;
            // Every new course points at the ship where it is now, never ahead of it along its new way.
            var toShip = Vector2.Normalize(player.PositionAt(t) - pet.PositionAt(t));
            Assert.True(Vector2.Dot(pet.Move.Direction, toShip) > 0.999f, $"course {pet.Move.Direction} vs ship {toShip} at {t}");
        }
        Assert.True(Vector2.Distance(pet.PositionAt(20_000), player.PositionAt(20_000)) <= player.Move.Speed * PetBrain.FollowEveryMs / 1000f + 6f);
    }

    [Fact]
    public void The_radiation_zone_hurts_the_pet_too()
    {
        var (map, player, _) = Setup(PetModule.Defense, ShipType.Ikarus);
        HangarRules.SetPetModule(player.Hangar!, PetModule.None);
        player.Move = MoveState.Stationary(new Vector2(-60, 300), 0); // past the map's edge, pet with it
        map.LaunchPet(player, true, 0);
        var pet = map.PetOf(player)!;
        var hull = pet.Hull;
        Run(map, 0, WorldConfig.RadiationGraceMs - 100);
        Assert.Equal(hull, pet.Hull);
        Run(map, WorldConfig.RadiationGraceMs, WorldConfig.RadiationGraceMs + 100);
        Assert.Equal(hull - (int)(pet.Stats.MaxHull * WorldConfig.RadiationDamageShare), pet.Hull);
    }

    [Fact]
    public void A_pets_rest_spot_is_chosen_anew_each_time_its_pilot_stops()
    {
        var (map, player, _) = Setup(PetModule.Defense, ShipType.Ikarus);
        HangarRules.SetPetModule(player.Hangar!, PetModule.None);
        map.LaunchPet(player, true, 0);
        var pet = map.PetOf(player)!;
        var spots = new HashSet<Vector2>();
        var t = 0L;
        for (var trip = 0; trip < 4; trip++)
        {
            map.MoveTo(player, player.PositionAt(t) + new Vector2(trip % 2 == 0 ? 100 : -100, 0), t);
            for (var end = t + 8000; t < end; t += TickMs) map.Update(t);
            spots.Add(pet.PetBrain!.Rest);
        }
        Assert.Equal(4, spots.Count);
    }

    [Fact]
    public void A_pet_speeds_up_and_slows_down()
    {
        var (map, player, _) = Setup(PetModule.Defense, ShipType.Ikarus);
        HangarRules.SetPetModule(player.Hangar!, PetModule.None);
        map.LaunchPet(player, true, 0);
        var pet = map.PetOf(player)!;
        pet.Move = MoveState.Stationary(player.PositionAt(0) + new Vector2(0, -80), 0); // left behind
        Run(map, 0, 100);
        Assert.True(pet.Move.IsMovingAt(100));
        Assert.True(pet.Move.Accel > 0);
        Assert.True(pet.Move.SpeedAt(pet.Move.StartTimeMs + 100) < pet.Stats.Speed * 0.5f); // not at full speed at once
        Run(map, 150, 20_000);
        Assert.False(pet.Move.IsMovingAt(20_000)); // and it came to rest smoothly
    }

    [Fact]
    public void A_pet_far_behind_catches_up_at_its_own_speed()
    {
        var (map, player, _) = Setup(PetModule.Defense, ShipType.Ikarus);
        HangarRules.SetPetModule(player.Hangar!, PetModule.None);
        map.LaunchPet(player, true, 0);
        var pet = map.PetOf(player)!;
        pet.Move = MoveState.Stationary(player.PositionAt(0) + new Vector2(80, 0), 0); // left behind
        map.MoveTo(player, player.PositionAt(0) + new Vector2(-1300, 0), 0); // stays on the map
        Run(map, 0, PetBrain.ReactionMs + 300);
        Assert.Equal(pet.Stats.Speed, pet.Move.Speed, 0.01f);
        Assert.True(pet.Stats.Speed > player.Move.Speed);
        Run(map, PetBrain.ReactionMs + 350, 30_000);
        Assert.Equal(player.Move.Speed, pet.Move.Speed, 1f); // caught up: about the pilot's speed again
        var from = pet.PositionAt(30_000) - player.PositionAt(30_000); // flying west: behind is east
        Assert.True(from.X > 0 && from.Length() <= player.Move.Speed * PetBrain.FollowEveryMs / 1000f + 6f, $"{from}");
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
        var farthest = 0f;
        var courses = 0;
        var last = pet.Move;
        for (var t = 0L; t <= 20_000; t += TickMs)
        {
            if (t % 100 == 0)
            {
                heading += 0.03f;
                var position = player.PositionAt(t);
                map.MoveTo(player, position + new Vector2(MathF.Cos(heading), MathF.Sin(heading)) * 40f, t);
            }
            map.Update(t);
            if (t >= 4000)
            {
                // Never crawls: at worst it drops back a little when the curve put it ahead of its place.
                Assert.True(pet.Move.Speed >= player.Move.Speed * 0.8f - 0.01f, $"{pet.Move.Speed} of {player.Move.Speed} at {t}");
                // It set off a second late; by now it has caught up.
                if (t >= 10_000) farthest = Math.Max(farthest, Vector2.Distance(pet.PositionAt(t), player.PositionAt(t)));
                if (pet.Move != last) courses++;
            }
            last = pet.Move;
        }
        // On a curve that never ends it corrects only once a second: about a second of the ship's flight behind, never more.
        Assert.True(farthest <= player.Stats.Speed * PetBrain.FollowEveryMs / 1000f + 1f, $"{farthest} m away");
        // It does not follow each small bend (ten a second): about one course a second, and one when it catches up
        // or falls behind.
        Assert.True(courses <= 16 * 1000 / PetBrain.FollowEveryMs + 6, $"{courses} courses in 16 s");
    }

    [Fact]
    public void A_defending_pet_stays_with_its_pilot_while_the_target_is_in_its_range()
    {
        var (map, player, npc) = Setup(PetModule.Defense, ShipType.Korybant); // never fires, never dies here
        map.LaunchPet(player, true, 0);
        var pet = map.PetOf(player)!;
        Run(map, 0, 2000);
        map.SelectTarget(player, npc.Id, 2000);
        map.SetAttacking(player, true, 2000);
        Run(map, 2050, 4000);
        for (var t = 4050L; t <= 12_000; t += TickMs)
        {
            map.Update(t);
            if (t % 1000 == 0) Assert.True(Vector2.Distance(pet.PositionAt(t), npc.PositionAt(t)) <= pet.Stats.LaserRange);
        }
        Assert.Contains(_events.Shots, s => s.attacker == pet.Id && s.target == npc.Id);
    }

    /// <summary>Gives the pilot a rocket launcher with rockets; it attacks with only those, its lasers taken off.</summary>
    private static void RocketsOnly(Map map, ShipEntity player, ShipEntity npc)
    {
        var hangar = player.Hangar!;
        foreach (var laser in hangar.Items.ToList()) HangarRules.Unequip(hangar, laser.Id);
        HangarRules.BuyItem(hangar, ItemType.RocketLauncher1);
        HangarRules.Equip(hangar, hangar.Items.Last().Id);
        HangarRules.BuyAmmo(hangar, AmmoType.Rocket1, 50);
        map.SelectTarget(player, npc.Id, 0);
        map.SetRocketAttack(player, true, 0);
    }

    [Fact]
    public void A_defending_pet_joins_a_pilot_firing_only_rockets()
    {
        var (map, player, npc) = Setup(PetModule.Defense, ShipType.Korybant);
        RocketsOnly(map, player, npc);
        map.LaunchPet(player, true, 0);
        var pet = map.PetOf(player)!;
        Run(map, 0, 5000);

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
        Run(map, 0, 10_000);

        Assert.True(pet.IsDead);
        Assert.Contains(_events.RocketHits, h => h.attacker == pet.Id && h.target == npc.Id);
    }

    [Fact]
    public void A_kamikaze_pet_speeds_up_hard_and_never_slows_down()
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
            if (pet.Move.IsMovingAt(t) && t >= 1050 + 2000) // after speeding up
                Assert.True(pet.Move.SpeedAt(t) >= pet.Stats.Speed - 0.01f, $"{pet.Move.SpeedAt(t)} at {t}");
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
    public void The_pets_fire_does_not_draw_an_npc_to_a_tower()
    {
        // A spartakus close to a tower goes for the pilot; the pet answers it; the pilot flies into the tower's shelter.
        var tower = MapCatalog.Default.Towers[0].Position;
        var toward = Vector2.Normalize(MapCatalog.Default.StationPosition - tower);
        var spawner = new SpawnerConfig(ShipType.Spartakus, tower + toward * 170, Radius: 1, Count: 1, RespawnDelayMs: 600_000);
        var map = new Map(_events, new Random(3), [spawner]);
        map.Update(0);
        var npc = map.AliveShips.Single();
        npc.Move = MoveState.Stationary(tower + toward * 170, 0);
        var player = map.SpawnPlayerShip("Alpha", 0, hangar: PetHangar(PetModule.Defense));
        player.Move = MoveState.Stationary(tower + toward * (NpcBrain.ShelterEdge + 50), 0);
        map.LaunchPet(player, true, 0);
        var pet = map.PetOf(player)!;
        map.SelectTarget(npc, player.Id, 0);
        map.SetAttacking(npc, true, 0);
        Run(map, 0, 5000);
        Assert.Contains(_events.Shots, s => s.attacker == pet.Id && s.target == npc.Id);

        map.MoveTo(player, tower, 5000);
        for (var t = 5050L; t <= 20_000; t += TickMs)
        {
            map.Update(t);
            if (t >= 10_000) Assert.NotEqual(player.Id, npc.TargetId);
            if (Vector2.Distance(player.PositionAt(t), tower) < WorldConfig.ShelterRadius)
                Assert.True(Vector2.Distance(npc.PositionAt(t), tower) >= NpcBrain.ShelterKeepOut - 5);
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
        Assert.Contains(_events.RocketHits, h => h.attacker == pet.Id && h.damage == PetCatalog.MaxHull(8) * PetCatalog.KamikazeHullFactor);
        Assert.Contains($"pet lost {player.Id}", _events.Log);
        Assert.False(player.Hangar!.ActivePet!.Out);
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
        player.Hangar!.ActivePet!.Materials[MaterialType.Quartz] = player.Hangar.PetCargoCapacity;
        player.Stats = player.Stats with { LaserDamageMin = 2000, LaserDamageMax = 2000, HitChance = 1f };
        map.LaunchPet(player, true, 0);
        map.SelectTarget(player, npc.Id, 0);
        map.SetAttacking(player, true, 0);

        Run(map, 0, 20_000);

        Assert.True(npc.IsDead);
        Assert.NotEmpty(map.LootBoxes); // nobody took it
        var pet = map.PetOf(player)!;
        Assert.True(Vector2.Distance(pet.PositionAt(20_000), player.PositionAt(20_000)) <= PetBrain.RestMaxDistance + PetBrain.CatchUpFrom);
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
