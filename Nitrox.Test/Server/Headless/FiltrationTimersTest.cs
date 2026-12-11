using System.Threading.Tasks;
using Nitrox.Model.DataStructures;
using Nitrox.Model.DataStructures.GameLogic;
using Nitrox.Model.DataStructures.Unity;
using Nitrox.Model.Subnautica.DataStructures.GameLogic;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Bases;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Bases;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;
using Nitrox.Model.Subnautica.Packets;
using Nitrox.Test.Helper.Headless;

namespace Nitrox.Test.Server.Headless;

/// <summary>
///     FIX_SPEC S22, the server side of filtration timers: only the timers of the game holding the base's lock (the
///     machine's producer, FIX_SPEC S7) are stored and relayed, capped to what the game can have, and they survive a
///     restart and reach a player who joins later. The game side (sending, applying on spawn) is the L3 restart check in
///     tools/scenarios/S7-FiltrationNoOverflow.ps1.
/// </summary>
[TestClass]
[TestCategory("L2")]
public class FiltrationTimersTest
{
    [TestMethod]
    public async Task LockHoldersTimers_AreStored_Capped_AndSurviveRestart()
    {
        await using ServerHarness server = await ServerHarness.StartAsync("L2-S22-FiltrationTimers");
        BuildEntity baseEntity = CreateBase();
        InteriorPieceEntity machine = new(new NitroxBaseFace(new NitroxInt3(0, 0, 0), 4), new NitroxTransform(NitroxVector3.Zero, NitroxQuaternion.Identity, NitroxVector3.One),
                                          GlobalRootEntity.GLOBAL_ROOT_LEVEL, "filtration-class-id", true, new NitroxId(), new NitroxTechType("BaseFiltrationMachine"), null, baseEntity.Id, []);
        baseEntity.ChildEntities.Add(machine);
        // Before anyone joins, so the first joiner gets the base's lock (EntitySimulation.AssignGlobalRootEntitiesAndGetData), as in game
        server.WorldEntityManager.AddOrUpdateGlobalRootEntity(baseEntity);
        FakePlayer alice = await server.JoinAsync("Alice");
        FakePlayer bob = await server.JoinAsync("Bob");

        // Bob's game doesn't hold the lock: its own timers are only its guess
        bob.Send(new EntityMetadataUpdate(machine.Id, new FiltrationMachineMetadata(800f, 100f)));
        // Alice's game holds it. A timer above its start value can't happen in game and is capped.
        alice.Send(new EntityMetadataUpdate(machine.Id, new FiltrationMachineMetadata(9999f, FiltrationMachineMetadata.IDLE)));
        EntityMetadataUpdate capped = await bob.WaitForAsync<EntityMetadataUpdate>(packet => packet.Id == machine.Id);
        capped.NewValue.Should().BeEquivalentTo(new FiltrationMachineMetadata(FiltrationMachineMetadata.WATER_SECONDS, FiltrationMachineMetadata.IDLE));
        alice.ReceivedOf<EntityMetadataUpdate>().Should().NotContain(packet => packet.Id == machine.Id, "Bob doesn't hold the base's lock");
        alice.Send(new EntityMetadataUpdate(machine.Id, new FiltrationMachineMetadata(512.5f, 101f)));
        await bob.WaitForAsync<EntityMetadataUpdate>(packet => packet.Id == machine.Id && ((FiltrationMachineMetadata)packet.NewValue).TimeRemainingWater == 512.5f);
        AssertStored(server, machine.Id);

        await server.RestartAsync();

        AssertStored(server, machine.Id);
        FakePlayer carol = await server.JoinAsync("Carol");
        BuildEntity sentBase = carol.InitialSync.GlobalRootEntities.OfType<BuildEntity>().Should().ContainSingle(entity => entity.Id == baseEntity.Id).Subject;
        sentBase.ChildEntities.Should().ContainSingle(entity => entity.Id == machine.Id).Which.Metadata.Should().BeEquivalentTo(new FiltrationMachineMetadata(512.5f, 101f));
    }

    private static void AssertStored(ServerHarness server, NitroxId machineId)
    {
        server.EntityRegistry.GetEntityById(machineId).Value.Metadata.Should().BeEquivalentTo(new FiltrationMachineMetadata(512.5f, 101f));
    }

    private static BuildEntity CreateBase()
    {
        BuildEntity baseEntity = BuildEntity.MakeEmpty();
        baseEntity.Id = new NitroxId();
        baseEntity.Level = GlobalRootEntity.GLOBAL_ROOT_LEVEL;
        baseEntity.SpawnedByServer = true;
        baseEntity.Transform = new NitroxTransform(new NitroxVector3(60, -26, 207), NitroxQuaternion.Identity, NitroxVector3.One);
        baseEntity.BaseData = new BaseData
        {
            BaseShape = new NitroxInt3(1, 1, 1),
            CellOffset = new NitroxInt3(0, 0, 0),
            Anchor = new NitroxInt3(0, 0, 0),
            PreCompressionSize = 1,
            Faces = [1],
            Cells = [2],
            Links = [3],
            Masks = [4],
            IsGlass = [0]
        };
        return baseEntity;
    }
}
