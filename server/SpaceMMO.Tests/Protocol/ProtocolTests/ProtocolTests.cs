using System.Numerics;
using LiteNetLib.Utils;
using SpaceMMO.Shared.Economy;
using SpaceMMO.Shared.Gameplay;
using SpaceMMO.Shared.Movement;
using SpaceMMO.Shared.Net;
using SpaceMMO.Shared.Progression;
using SpaceMMO.Shared.Protocol;
using SpaceMMO.Shared.Social;
using SpaceMMO.Shared.World;

using SpaceMMO.ZoneServer;

namespace SpaceMMO.Tests;

public class ProtocolTests
{
    private static NetDataReader RoundTrip<T>(T packet, PacketType expectedType) where T : IPacket
    {
        var writer = PacketIO.Write(new NetDataWriter(), packet);
        var reader = new NetDataReader(writer.CopyData());
        Assert.True(PacketIO.TryReadType(reader, out var type));
        Assert.Equal(expectedType, type);
        return reader;
    }

    [Fact]
    public void Storage_commands_round_trip()
    {
        var sent = new StoragePacket(false, Place.AtStation(210), Place.InShip(ShipType.Bastion), [5, 9000], [new Goods(GoodsKind.Material, (int)MaterialType.Iron, 40),
            new Goods(GoodsKind.PetModule, (int)PetModule.Collect, 0)]);
        var read = StoragePacket.Read(RoundTrip(sent, PacketType.Storage));
        Assert.Equal((sent.Sell, sent.From, sent.To), (read.Sell, read.From, read.To));
        Assert.Equal(sent.Ids, read.Ids);
        Assert.Equal(sent.Goods, read.Goods);
    }

    [Fact]
    public void Hello_round_trips()
    {
        var sent = new HelloPacket(7, "eyJhbGciOiJIUzI1NiJ9.eyJzdWIiOiIxIn0.c2lnbmF0dXJl");
        Assert.Equal(sent, HelloPacket.Read(RoundTrip(sent, PacketType.Hello)));
    }

    [Fact]
    public void Welcome_round_trips()
    {
        var sent = new WelcomePacket(3, 4, 20, 123_456_789_012L, "Kaptan_Şule", Faction.Kestrel, 9_000_000_000L, 42);
        Assert.Equal(sent, WelcomePacket.Read(RoundTrip(sent, PacketType.Welcome)));
    }

    [Fact]
    public void Jump_transfer_and_notice_round_trip()
    {
        var jump = new JumpPacket(401);
        Assert.Equal(jump, JumpPacket.Read(RoundTrip(jump, PacketType.Jump)));

        var transfer = new TransferPacket("10.0.0.7", 7778, "eyJhbGciOiJIUzI1NiJ9.eyJzdWIiOiIxIn0.c2ln");
        Assert.Equal(transfer, TransferPacket.Read(RoundTrip(transfer, PacketType.Transfer)));

        var notice = new NoticePacket("Ferrum şu an kapalı.");
        Assert.Equal(notice, NoticePacket.Read(RoundTrip(notice, PacketType.Notice)));
    }

    [Fact]
    public void Warp_packets_round_trip()
    {
        var warp = new WarpPacket(2103, TowerSide.Right);
        Assert.Equal(warp, WarpPacket.Read(RoundTrip(warp, PacketType.Warp)));

        RoundTrip(new WarpCancelPacket(), PacketType.WarpCancel);

        foreach (var tower in new TowerSide?[] { TowerSide.Left, TowerSide.Right, null })
        {
            var state = new WarpStatePacket(WarpPhase.Preparing, new WarpTarget(105, tower), 123_456_789_012L, 123_456_796_012L);
            Assert.Equal(state, WarpStatePacket.Read(RoundTrip(state, PacketType.WarpState)));
        }

        var sign = new WarpSignPacket(77, WarpSign.Arriving);
        Assert.Equal(sign, WarpSignPacket.Read(RoundTrip(sign, PacketType.WarpSign)));
    }

    [Fact]
    public void Chat_and_social_packets_round_trip()
    {
        var send = new ChatSendPacket(ChatChannel.Private, "Kaptan_Şule", "selam, gruba gel");
        Assert.Equal(send, ChatSendPacket.Read(RoundTrip(send, PacketType.ChatSend)));

        var message = new ChatMessagePacket(ChatChannel.Global, "Ayşe", Faction.Helion, "", "merhaba herkes");
        Assert.Equal(message, ChatMessagePacket.Read(RoundTrip(message, PacketType.ChatMessage)));

        var action = new SocialActionPacket(SocialActionType.ClanCreate, "Demir Kartallar", "DK");
        Assert.Equal(action, SocialActionPacket.Read(RoundTrip(action, PacketType.SocialAction)));

        var invite = new InvitePacket(InviteKind.Clan, "Ayşe", "Demir Kartallar");
        Assert.Equal(invite, InvitePacket.Read(RoundTrip(invite, PacketType.Invite)));

        var tag = new PilotTagPacket(17, "DK");
        Assert.Equal(tag, PilotTagPacket.Read(RoundTrip(tag, PacketType.PilotTag)));
    }

    [Fact]
    public void SocialState_round_trips()
    {
        var sent = new SocialState
        {
            GroupLeader = "Ayşe",
            Group = { new SocialMember("Ayşe", true, 401), new SocialMember("Ali", false, 0) },
            ClanName = "Demir Kartallar",
            ClanTag = "DK",
            ClanRole = ClanRole.Leader,
            Clan = { new SocialMember("Ayşe", true, 4, ClanRole.Leader), new SocialMember("Veli", true, 1) },
            Friends = { new SocialMember("Zeynep", false, 0) },
        };
        var read = SocialStatePacket.Read(RoundTrip(new SocialStatePacket(sent), PacketType.SocialState)).State;
        Assert.Equal(sent.GroupLeader, read.GroupLeader);
        Assert.Equal(sent.Group, read.Group);
        Assert.Equal(sent.ClanName, read.ClanName);
        Assert.Equal(sent.ClanTag, read.ClanTag);
        Assert.Equal(sent.ClanRole, read.ClanRole);
        Assert.Equal(sent.Clan, read.Clan);
        Assert.Equal(sent.Friends, read.Friends);

        var empty = SocialStatePacket.Read(RoundTrip(new SocialStatePacket(new SocialState()), PacketType.SocialState)).State;
        Assert.False(empty.InGroup);
        Assert.False(empty.InClan);
    }

    [Fact]
    public void Error_round_trips()
    {
        var sent = new ErrorPacket(ErrorCode.InvalidName, "bad name");
        Assert.Equal(sent, ErrorPacket.Read(RoundTrip(sent, PacketType.Error)));
    }

    [Fact]
    public void MoveTo_round_trips()
    {
        var sent = new MoveToPacket(12.5f, -3.25f);
        Assert.Equal(sent, MoveToPacket.Read(RoundTrip(sent, PacketType.MoveTo)));
    }

    [Fact]
    public void TimeSync_round_trips()
    {
        var request = new TimeSyncRequestPacket(98765.4321);
        Assert.Equal(request, TimeSyncRequestPacket.Read(RoundTrip(request, PacketType.TimeSyncRequest)));

        var response = new TimeSyncResponsePacket(98765.4321, 5_000_000_000L);
        Assert.Equal(response, TimeSyncResponsePacket.Read(RoundTrip(response, PacketType.TimeSyncResponse)));
    }

    [Fact]
    public void Entity_packets_round_trip()
    {
        var move = new MoveState(new Vector2(1, 2), new Vector2(300, 400), 30f, 4_000_000_000L);

        var spawn = new EntitySpawnPacket(7, EntityKind.Npc, ShipType.Spartakus, "Spartakus", move, 1500, 300, 3200, 1800, 0);
        Assert.Equal(spawn, EntitySpawnPacket.Read(RoundTrip(spawn, PacketType.EntitySpawn)));
        spawn = new EntitySpawnPacket(9, EntityKind.Npc, ShipType.UberKorybant, "Uber Korybant", move, 1, 2, 3, 4, 0);
        Assert.Equal(spawn, EntitySpawnPacket.Read(RoundTrip(spawn, PacketType.EntitySpawn)));
        var smooth = new MoveState(new Vector2(1, 2), new Vector2(30, 40), 50f, 1234, StartSpeed: 12.5f, Accel: 25f);
        spawn = new EntitySpawnPacket(10, EntityKind.Pet, ShipType.Pet, "Kaptan · Pet", smooth, 1, 2, 3, 4, Faction.Helion,
            OwnerId: 8);
        Assert.Equal(spawn, EntitySpawnPacket.Read(RoundTrip(spawn, PacketType.EntitySpawn)));

        spawn = new EntitySpawnPacket(8, EntityKind.PlayerShip, ShipType.Lancer, "Kaptan", move, 8000, 2000, 8000, 2000,
            Faction.Vanta, "NOX", DroneLook.Pack([new OwnedDrone { Type = DroneType.Spark }, new OwnedDrone { Type = DroneType.Sentinel }]));
        Assert.Equal(spawn, EntitySpawnPacket.Read(RoundTrip(spawn, PacketType.EntitySpawn)));
        Assert.Equal([DroneType.Spark, DroneType.Sentinel], DroneLook.Unpack(spawn.Drones));
        var look = DroneLook.Pack(Enumerable.Range(0, 10).Select(_ => new OwnedDrone { Type = DroneType.Sentinel }),
            FormationType.Heart);
        Assert.Equal(10, DroneLook.Unpack(look).Count(type => type == DroneType.Sentinel));
        Assert.Equal(FormationType.Heart, DroneLook.Formation(look));
        var mixed = DroneLook.Pack(new[] { 3, 1, 2, 3, 3, 1, 2, 2, 1, 3 }.Select(type => new OwnedDrone { Type = (DroneType)type }), FormationType.Wall);
        Assert.Equal([3, 1, 2, 3, 3, 1, 2, 2, 1, 3], DroneLook.Unpack(mixed).Select(type => (int)type));
        Assert.Equal(FormationType.Wall, DroneLook.Formation(mixed));
        Assert.Equal(FormationType.Default, DroneLook.Formation(spawn.Drones));

        var moved = new EntityMovePacket(7, move);
        Assert.Equal(moved, EntityMovePacket.Read(RoundTrip(moved, PacketType.EntityMove)));

        var despawn = new EntityDespawnPacket(7);
        Assert.Equal(despawn, EntityDespawnPacket.Read(RoundTrip(despawn, PacketType.EntityDespawn)));
    }

    [Fact]
    public void Hangar_packets_round_trip()
    {
        var action = new HangarActionPacket(HangarActionType.BuyAmmo, (int)AmmoType.Plasma, 500);
        Assert.Equal(action, HangarActionPacket.Read(RoundTrip(action, PacketType.HangarAction)));
        var equipDrone = new HangarActionPacket(HangarActionType.EquipDrone, 12, 2, 40);
        Assert.Equal(equipDrone, HangarActionPacket.Read(RoundTrip(equipDrone, PacketType.HangarAction)));
        var eter = new HangarActionPacket(HangarActionType.DevGrantEter, 1_000_000);
        Assert.Equal(eter, HangarActionPacket.Read(RoundTrip(eter, PacketType.HangarAction)));
        var formation = new HangarActionPacket(HangarActionType.SelectFormation, (int)FormationType.Heart);
        Assert.Equal(formation, HangarActionPacket.Read(RoundTrip(formation, PacketType.HangarAction)));
        var unequipAll = new HangarActionPacket(HangarActionType.UnequipAll, 0, 0, 0, ShipType.Falcon);
        Assert.Equal(unequipAll, HangarActionPacket.Read(RoundTrip(unequipAll, PacketType.HangarAction)));
        var edited = new HangarActionPacket(HangarActionType.EquipDrone, 7, 2, 3, ShipType.Admiral);
        Assert.Equal(edited, HangarActionPacket.Read(RoundTrip(edited, PacketType.HangarAction)));

        var state = Hangars.VeteranWithHelpers(123_456_789_012L);
        HangarRules.BuyShip(state, ShipType.Lancer);
        HangarRules.BuyItem(state, ItemType.Laser1);
        state.Ammo[AmmoType.Dense] = 777;
        state.SelectedAmmo = AmmoType.Dense;
        state.SelectedRocket = AmmoType.Rocket3;
        state.Ammo[AmmoType.Rocket3] = 55;
        HangarRules.BuyPet(state);
        HangarRules.SetShipPet(state, state.Pets[^1].Id, true);
        HangarRules.BuyPet(state); // a second one, waiting in the hangar with what it holds
        state.Pets[^1].Materials[MaterialType.Iron] = 3;
        HangarRules.BuyPetModule(state, PetModule.Collect);
        HangarRules.BuyPetModule(state, PetModule.Kamikaze, 2);
        HangarRules.FitPetModule(state, PetModule.Collect, true);
        HangarRules.SetPetModule(state, PetModule.Collect);
        state.ActivePet!.Out = true;
        state.ActivePet.Materials[MaterialType.Quartz] = 12;
        HangarRules.EquipPet(state, state.Items[2].Id);
        state.Items[0].FitTo(ShipType.Lancer, order: 7);
        HangarRules.BuyDrone(state, DroneType.Sentinel);
        HangarRules.SetShipDrone(state, 0, true);
        state.Items[1].FitTo(ShipType.Bastion, state.Drones[0].Id);
        state.Keep(name: "Avcı dizilimi");
        state.Notice = new MoveNotice { Station = 110, OnlyIndustry = true, Ships = [new EmptiedShip(ShipType.Lancer, 3)] };
        state.Here().Ammo[AmmoType.Plasma] = 9;
        state.FindShip(ShipType.Lancer)!.Refill = new() { [AmmoType.Plasma] = 2_500 };
        state.Items[^1].Free = true;
        var sent = new HangarPacket(HangarError.NoFreeSlot, state);
        var read = HangarPacket.Read(RoundTrip(sent, PacketType.Hangar));
        Assert.Equal(HangarError.NoFreeSlot, read.Error);
        read.State.Station = state.Station; // each side knows where the ship is
        Assert.Equal(AmmoType.Rocket3, read.State.SelectedRocket);
        Assert.Equal(55, read.State.AmmoCount(AmmoType.Rocket3));
        Assert.Equal(777, read.State.FindShip(ShipType.Bastion)!.Hold.Count(AmmoType.Dense));
        Assert.Equal(9, read.State.Here().Count(AmmoType.Plasma));
        Assert.Null(read.State.FindShip(ShipType.Bastion)!.Refill);
        Assert.Equal(2_500, read.State.FindShip(ShipType.Lancer)!.Refill![AmmoType.Plasma]);
        Assert.Equal([state.Items[^1].Id], read.State.Items.Where(item => item.Free).Select(item => item.Id));
        Assert.NotNull(read.State.ActivePet);
        Assert.Equal(10, read.State.PetLevel);
        Assert.Equal(2, read.State.Here().PetModules[PetModule.Kamikaze]);
        Assert.Equal([state.Pets[0].Id, state.Pets[1].Id], read.State.Pets.Select(pet => pet.Id));
        Assert.Equal(3, read.State.Pets[1].Materials[MaterialType.Iron]);
        Assert.Equal([PetModule.Collect], read.State.ActivePet.Fitted);
        Assert.Equal(PetModule.Collect, read.State.ActivePet.ActiveModule);
        Assert.True(read.State.ActivePet.Out);
        Assert.Equal(12, read.State.PetMaterialCount(MaterialType.Quartz));
        Assert.True(read.State.Items[2].IsOnPet(ShipType.Bastion));
        Assert.Null(HangarPacket.Read(RoundTrip(new HangarPacket(HangarError.None, Hangars.Veteran()), PacketType.Hangar)).State.ActivePet);
        Assert.Equal((ShipId)ShipType.Lancer, read.State.Items[0].Fit?.Ship);
        Assert.Equal(7, read.State.Items[0].FitOn(ShipType.Lancer)!.Order); // which items are online depends on it
        Assert.Equal((ShipId)ShipType.Bastion, read.State.Items[1].Fit?.Ship);
        Assert.Equal(state.Drones[0].Id, read.State.Items[1].DroneIn(ShipType.Bastion));
        Assert.Equal(DroneType.Sentinel, read.State.Drones[0].Type);
        SameFitting(state.Fittings[0], Assert.Single(read.State.Fittings));
        Assert.Equal((110, true, 3), (read.State.Notice!.Station, read.State.Notice.OnlyIndustry, read.State.Notice.Ships.Single().Things));
        Assert.Equal(Bytes(sent), Bytes(read));
        Assert.Equal(state.NextItemId, read.State.NextItemId);

        var ammo = new AmmoPacket(AmmoType.Standard, AmmoType.Plasma, 12, AmmoType.Rocket3);
        Assert.Equal(ammo, AmmoPacket.Read(RoundTrip(ammo, PacketType.Ammo)));

        var changed = new ShipChangedPacket(9, ShipType.Bastion, 16000, 9000, 15000, 100, 0x53);
        Assert.Equal(changed, ShipChangedPacket.Read(RoundTrip(changed, PacketType.ShipChanged)));
    }

    private static byte[] Bytes<T>(T packet) where T : IPacket => PacketIO.Write(new NetDataWriter(), packet).CopyData();

    [Fact]
    public void Combat_packets_round_trip()
    {
        var select = new SelectTargetPacket(12);
        Assert.Equal(select, SelectTargetPacket.Read(RoundTrip(select, PacketType.SelectTarget)));

        var attack = new AttackPacket(true, Rockets: true);
        Assert.Equal(attack, AttackPacket.Read(RoundTrip(attack, PacketType.Attack)));

        var shot = new ShotPacket(3, 12, 117, true);
        Assert.Equal(shot, ShotPacket.Read(RoundTrip(shot, PacketType.Shot)));

        var rockets = new RocketPacket(3, 12, 6, 54321);
        Assert.Equal(rockets, RocketPacket.Read(RoundTrip(rockets, PacketType.Rocket)));

        var rocketHit = new RocketHitPacket(3, 12, 474);
        Assert.Equal(rocketHit, RocketHitPacket.Read(RoundTrip(rocketHit, PacketType.RocketHit)));

        var health = new HealthPacket(12, 450, 0);
        Assert.Equal(health, HealthPacket.Read(RoundTrip(health, PacketType.Health)));

        var death = new DeathPacket(12, 3);
        Assert.Equal(death, DeathPacket.Read(RoundTrip(death, PacketType.Death)));

        var reward = new RewardPacket(50, 220, 10_000_000_000L, 20_000_000_000L);
        Assert.Equal(reward, RewardPacket.Read(RoundTrip(reward, PacketType.Reward)));

        var state = new CombatStatePacket(12, false, RocketAttack: true, MineOreId: 70_000, Weapons: [3, WeaponsPacket.Drones]);
        Assert.Equal(state, CombatStatePacket.Read(RoundTrip(state, PacketType.CombatState)));
    }

    [Fact]
    public void Batch_carries_packets_back_to_back()
    {
        var move = new EntityMovePacket(7, new MoveState(new Vector2(1, 2), new Vector2(30, 40), 30f, 1234));
        var health = new HealthPacket(7, 100, 50);
        var despawn = new EntityDespawnPacket(9);

        var batch = new NetDataWriter();
        PacketBatch.Begin(batch);
        PacketBatch.Append(batch, move);
        PacketBatch.AppendWritten(batch, PacketIO.Write(new NetDataWriter(), health));
        PacketBatch.Append(batch, despawn);

        var reader = new NetDataReader(batch.CopyData());
        Assert.True(PacketIO.TryReadType(reader, out var type));
        Assert.Equal(PacketType.Batch, type);

        Assert.True(PacketIO.TryReadType(reader, out type));
        Assert.Equal(PacketType.EntityMove, type);
        Assert.Equal(move, EntityMovePacket.Read(reader));
        Assert.True(PacketIO.TryReadType(reader, out type));
        Assert.Equal(PacketType.Health, type);
        Assert.Equal(health, HealthPacket.Read(reader));
        Assert.True(PacketIO.TryReadType(reader, out type));
        Assert.Equal(PacketType.EntityDespawn, type);
        Assert.Equal(despawn, EntityDespawnPacket.Read(reader));
        Assert.Equal(0, reader.AvailableBytes);
    }

    [Fact]
    public void Writer_is_reset_between_packets()
    {
        var writer = new NetDataWriter();
        PacketIO.Write(writer, new HelloPacket(1, "First_Long_Name"));
        PacketIO.Write(writer, new HelloPacket(1, "Abc"));
        var reader = new NetDataReader(writer.CopyData());
        Assert.True(PacketIO.TryReadType(reader, out _));
        Assert.Equal("Abc", HelloPacket.Read(reader).Ticket);
        Assert.True(reader.EndOfData);
    }

    [Theory]
    [InlineData(new byte[0])]
    [InlineData(new byte[] { 0 })]
    [InlineData(new byte[] { 250 })]
    public void Unknown_or_missing_type_is_rejected(byte[] data)
    {
        Assert.False(PacketIO.TryReadType(new NetDataReader(data), out _));
    }

    [Fact]
    public void Overlong_ticket_reads_as_empty()
    {
        var reader = RoundTrip(new HelloPacket(1, new string('x', NetConfig.MaxTicketLength + 1)), PacketType.Hello);
        Assert.Equal("", HelloPacket.Read(reader).Ticket);
    }

    [Fact]
    public void Expansion_packets_round_trip()
    {
        var reward = new RewardPacket(10, 40, 1000, 5000, 4, 120);
        Assert.Equal(reward, RewardPacket.Read(RoundTrip(reward, PacketType.Reward)));
        var loot = new LootPacket(7, 123.5f, 456f, Blueprint: true);
        Assert.Equal(loot, LootPacket.Read(RoundTrip(loot, PacketType.Loot)));
        var gone = new LootGonePacket(7, true);
        Assert.Equal(gone, LootGonePacket.Read(RoundTrip(gone, PacketType.LootGone)));
        var wreck = new WreckPacket(8, "Ömer", ShipType.Titan, -12.5f, 3f);
        Assert.Equal(wreck, WreckPacket.Read(RoundTrip(wreck, PacketType.Wreck)));
        var unlock = new UnlockSellingPacket("token");
        Assert.Equal(unlock, UnlockSellingPacket.Read(RoundTrip(unlock, PacketType.UnlockSelling)));
        var collect = new CollectLootPacket(12);
        Assert.Equal(collect, CollectLootPacket.Read(RoundTrip(collect, PacketType.CollectLoot)));
        var weapons = new WeaponsPacket(true, 70_000, [4, 1200, WeaponsPacket.Drones]);
        Assert.Equal(weapons, WeaponsPacket.Read(RoundTrip(weapons, PacketType.Weapons)));

        var launchers = new LauncherPacket(3000, [new LauncherLoad(4, 123_456_789_012), new LauncherLoad(5, 0)]);
        Assert.Equal(launchers, LauncherPacket.Read(RoundTrip(launchers, PacketType.Launcher)));
        var sellLock = new SellLockPacket(true);
        Assert.Equal(sellLock, SellLockPacket.Read(RoundTrip(sellLock, PacketType.SellLock)));
        var bulk = new HangarBulkPacket(HangarActionType.PutOn, LoadoutRules.ShipItself, [3, 4, -2], ShipType.Falcon);
        Assert.Equal(bulk, HangarBulkPacket.Read(RoundTrip(bulk, PacketType.HangarBulk)));

        var state = Hangars.Veteran();
        state.Materials[MaterialType.Lumen] = 12;
        state.RocketBoostRounds = 9;
        state.BoostEndsMs[MaterialType.Aegit] = HangarState.UtcNowMs() + 50_000;
        state.BoostEndsMs[MaterialType.Velox] = HangarState.UtcNowMs() - 1; // over: not sent
        state.LaserBoostRounds = 4;
        var read = MaterialsPacket.Read(RoundTrip(new MaterialsPacket(state), PacketType.Materials)).State;
        Assert.Equal(12, read.MaterialCount(MaterialType.Lumen));
        Assert.Equal(9, read.RocketBoostRounds);
        Assert.InRange(read.BoostLeft(MaterialType.Aegit), 45_000, 50_000);
        Assert.False(read.BoostEndsMs.ContainsKey(MaterialType.Velox));
        Assert.Equal(4, read.LaserBoostRounds);
    }

    [Fact]
    public void Skills_quests_and_ship_levels_round_trip()
    {
        var state = Hangars.Veteran(credits: 10_000_000);
        HangarRules.BuyShip(state, ShipType.Titan);
        state.Skills.Mastery[ItemType.Laser3] = 77.25;
        state.Skills.Xp[SkillType.Launcher] = 12_345.6789;
        state.Skills.FreeXp = 70.5;
        state.Skills.Lines = [SkillLine.Launchers, SkillLine.Pet];
        state.Skills.AllLinesOpen = true;
        QuestRules.Accept(state.Quests, 2);
        QuestRules.Progress(state.Quests, QuestGoal.CollectMaterials, 0, 9);
        state.Quests.Done.Add(5);

        var progress = ProgressPacket.Read(RoundTrip(new ProgressPacket(state.Skills, state.Quests), PacketType.Progress));
        Assert.Equal(12_345.6789, progress.Skills.XpIn(SkillType.Launcher));
        Assert.Equal(3, progress.Skills.Level(SkillType.Launcher));
        Assert.Equal(70.5, progress.Skills.FreeXp);
        Assert.Equal([SkillLine.Launchers, SkillLine.Pet], progress.Skills.Lines);
        Assert.True(progress.Skills.AllLinesOpen);
        Assert.Equal(9, progress.Quests.ProgressOf(2));
        Assert.Equal([5], progress.Quests.Done);

        var read = HangarPacket.Read(RoundTrip(new HangarPacket(HangarError.None, state), PacketType.Hangar)).State;
        Assert.Equal(state.Skills.Mastery, read.Skills.Mastery);
        Assert.Equal(state.Skills.Xp, read.Skills.Xp);
        Assert.Equal(9, read.Quests.ProgressOf(2));

        var json = HangarJson.Read(HangarJson.Write(state), 0);
        Assert.Equal(state.Skills.Mastery, json.Skills.Mastery);
        Assert.Equal(state.Skills.Xp, json.Skills.Xp);
        Assert.Equal(70.5, json.Skills.FreeXp);
        Assert.Equal([SkillLine.Launchers, SkillLine.Pet], json.Skills.Lines);
        Assert.False(json.Skills.AllLinesOpen); // never saved
        Assert.Equal(9, json.Quests.ProgressOf(2));
        Assert.True(json.Quests.IsDone(5));

        var invest = new HangarActionPacket(HangarActionType.InvestXp, (int)SkillType.Looting, 1_000_000);
        Assert.Equal(invest, HangarActionPacket.Read(RoundTrip(invest, PacketType.HangarAction)));

        var refused = HangarPacket.Read(RoundTrip(new HangarPacket(HangarError.SkillTooLow, state, new Requirement(SkillType.Laser, 4)), PacketType.Hangar));
        Assert.Equal(new Requirement(SkillType.Laser, 4), refused.Missing);
        Assert.Equal(state.Credits, refused.State.Credits);
    }

    [Fact]
    public void Ore_packets_and_the_hangars_pirate_materials_and_energy_round_trip()
    {
        var ore = new OrePacket(77, MaterialType.Iridium, 1000.5f, 330.25f, 7);
        Assert.Equal(ore, OrePacket.Read(RoundTrip(ore, PacketType.Ore)));
        var rock = new OrePacket(78, MaterialType.Iron, 10, 20, 200, Rock: true);
        Assert.Equal(rock, OrePacket.Read(RoundTrip(rock, PacketType.Ore)));
        var mining = new MiningPacket(5, 78, 4000);
        Assert.Equal(mining, MiningPacket.Read(RoundTrip(mining, PacketType.Mining)));
        var gone = new OreGonePacket(77, 12);
        Assert.Equal(gone, OreGonePacket.Read(RoundTrip(gone, PacketType.OreGone)));
        var collect = new CollectOrePacket(77);
        Assert.Equal(collect, CollectOrePacket.Read(RoundTrip(collect, PacketType.CollectOre)));
        var sell = new HangarActionPacket(HangarActionType.SellMaterials, (int)MaterialType.Quartz, 12);
        Assert.Equal(sell, HangarActionPacket.Read(RoundTrip(sell, PacketType.HangarAction)));

        var state = Hangars.VeteranWithHelpers();
        state.Energy = 4321;
        state.Materials[MaterialType.Quartz] = 15;
        state.Materials[MaterialType.Tritium] = 2;
        var read = HangarPacket.Read(RoundTrip(new HangarPacket(HangarError.None, state), PacketType.Hangar)).State;
        Assert.Equal(4321, read.Energy);
        Assert.Equal(15, read.MaterialCount(MaterialType.Quartz));
        Assert.Equal(2, read.MaterialCount(MaterialType.Tritium));
        var materials = MaterialsPacket.Read(RoundTrip(new MaterialsPacket(state), PacketType.Materials)).State;
        Assert.Equal(15, materials.MaterialCount(MaterialType.Quartz));

        // The pet's hold goes with the materials, and a transfer asks for it.
        state.Credits = 10_000_000;
        HangarRules.BuyPet(state);
        HangarRules.SetShipPet(state, state.Pets[^1].Id, true);
        state.ActivePet!.Materials[MaterialType.Amethyst] = 6;
        materials = MaterialsPacket.Read(RoundTrip(new MaterialsPacket(state), PacketType.Materials)).State;
        Assert.Equal(6, materials.ActivePet!.Materials[MaterialType.Amethyst]);
        Assert.Equal(15, materials.MaterialCount(MaterialType.Quartz));
        var transfer = new HangarActionPacket(HangarActionType.PetTransfer, (int)MaterialType.Quartz, 5, 1);
        Assert.Equal(transfer, HangarActionPacket.Read(RoundTrip(transfer, PacketType.HangarAction)));

        // The station depot and the parts go with the whole hangar.
        state.Here().Materials[MaterialType.Iron] = 1_000_000;
        state.Here().Parts[Shared.Industry.PartType.ReactorCore] = 9;
        state.JobSpeed = 60;
        state.Blueprints.Add(new Shared.Industry.OwnedBlueprint { Id = 501, Product = ItemType.Laser6, MaterialLevel = 4, TimeLevel = 10, At = Hangars.Home });
        for (var i = 0; i < 300; i++) state.Blueprints.Add(new Shared.Industry.OwnedBlueprint { Id = 600 + i, Product = ItemType.Laser6, RunsLeft = i });
        state.Jobs.Add(new Shared.Industry.IndustryJob
        {
            Id = 502, Station = 110, Kind = Shared.Industry.JobKind.Copy, Blueprint = 501, Product = ItemType.Laser6, Runs = 3, Count = 3, DurationMs = 7_200_000,
            EndsMs = HangarState.UtcNowMs() + 3_600_000, Parts = { [Shared.Industry.PartType.FocusLens] = 270 },
        });
        read = HangarPacket.Read(RoundTrip(new HangarPacket(HangarError.None, state), PacketType.Hangar)).State;
        read.Station = state.Station;
        Assert.Equal(1_000_000, read.DepotCount(MaterialType.Iron));
        Assert.Equal(9, read.PartCount(Shared.Industry.PartType.ReactorCore));
        Assert.Equal(60, read.JobSpeed);
        var original = read.BlueprintFor(ItemType.Laser6)!;
        Assert.Equal((501, false, 4, 10), (original.Id, original.IsCopy, original.MaterialLevel, original.TimeLevel));
        Assert.Equal(Enumerable.Range(0, 300), read.Blueprints.Skip(1).Select(copy => copy.RunsLeft!.Value));
        var job = Assert.Single(read.Jobs);
        Assert.Equal((Shared.Industry.JobKind.Copy, 110), (job.Kind, job.Station));
        Assert.Equal(Hangars.Home, original.At);
        Assert.Equal((502, 501, (Shared.Industry.Product)ItemType.Laser6, 3, 3, 7_200_000L), (job.Id, job.Blueprint, job.Product, job.Runs, job.Count, job.DurationMs));
        Assert.InRange(job.LeftMs, 3_590_000, 3_600_000);
        Assert.Equal(270, job.Parts[Shared.Industry.PartType.FocusLens]);
        Assert.Equal(state.Skills.Xp.Count, read.Skills.Xp.Count); // what follows them is still read right
    }

    [Fact]
    public void A_named_fitting_goes_whole()
    {
        var fitting = new SavedFitting
        {
            Id = 7, Name = "Maden, ağır", Ship = ShipType.Falcon, Weapons = [ItemType.MiningLaser3, ItemType.Laser5], Pet = true, PetLasers = [ItemType.Laser2],
            Drones = [new FittedDrone { Type = DroneType.Guardian, Lasers = [ItemType.Laser3, ItemType.Laser3] }, new FittedDrone { Type = DroneType.Spark }],
            Modules = [PetModule.Collect, PetModule.Defense],
        };
        SameFitting(fitting, SaveFittingPacket.Read(RoundTrip(new SaveFittingPacket(fitting), PacketType.SaveFitting)).Fitting);
    }

    private static void SameFitting(SavedFitting a, SavedFitting b)
    {
        Assert.Equal((a.Id, a.Name, a.Ship, a.Pet), (b.Id, b.Name, b.Ship, b.Pet));
        Assert.Equal(a.Weapons, b.Weapons);
        Assert.Equal(a.Drones.Select(drone => drone.Type), b.Drones.Select(drone => drone.Type));
        Assert.Equal(a.Drones.Select(drone => drone.Lasers), b.Drones.Select(drone => drone.Lasers));
        Assert.Equal(a.PetLasers, b.PetLasers);
        Assert.Equal(a.Modules, b.Modules);
    }

    [Fact]
    public void Hangar_with_eter_materials_drone_levels_and_many_items_round_trips()
    {
        var state = Hangars.VeteranWithHelpers(credits: 100_000_000);
        state.Eter = 321;
        HangarRules.BuyItem(state, ItemType.Laser1, 100);
        HangarRules.BuyItem(state, ItemType.Laser1, 100);
        HangarRules.BuyItem(state, ItemType.Laser1, 100); // more than a byte can count
        HangarRules.BuyDrone(state, DroneType.Sentinel);
        HangarRules.SetShipDrone(state, 0, true);
        state.Materials[MaterialType.Pyrox] = 5;
        HangarRules.BuyFormation(state, FormationType.Ring);
        state.Eter += FormationCatalog.Get(FormationType.Wall).Price;
        HangarRules.BuyFormation(state, FormationType.Wall);
        HangarRules.SelectFormation(state, FormationType.Ring);
        for (var i = 0; i < SavedFittingRules.MaxFittings; i++) state.Keep(name: $"Dizilim {i}");
        var read = HangarPacket.Read(RoundTrip(new HangarPacket(HangarError.None, state), PacketType.Hangar)).State;
        Assert.Equal(321, read.Eter);
        Assert.Equal(state.Items.Count, read.Items.Count);
        Assert.Equal(5, read.MaterialCount(MaterialType.Pyrox));
        Assert.Equal(state.Fittings.Select(fitting => fitting.Name), read.Fittings.Select(fitting => fitting.Name));
        Assert.Equal(state.NextItemId, read.NextItemId);
        Assert.Equal([FormationType.Ring, FormationType.Wall], read.Formations);
        Assert.Equal(FormationType.Ring, read.ActiveFormation);
    }
}
