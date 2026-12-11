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
///     FIX_SPEC S20 stopgap: a bulkhead door built into a base has no entity of its own, so builds before the fix sent its
///     state (<c>BulkheadDoor_SetState_Patch</c>) as the Base's metadata, which replaced the base's flood levels
///     (<see cref="BaseFloodMetadata" />, S5b). The game no longer sends it; the server also refuses it and drops one stored
///     by an older build on load. A door in a wreck has its own entity and keeps its state.
/// </summary>
[TestClass]
[TestCategory("L2")]
public class BulkheadDoorOnBaseTest
{
    private static readonly NitroxInt3 gridSize = new(1, 1, 1);

    [TestMethod]
    public async Task DoorState_SentToBase_KeepsFloodLevels_AlsoAfterRestart()
    {
        await using ServerHarness server = await ServerHarness.StartAsync("L2-S20-DoorOnBase");
        BuildEntity baseEntity = CreateBase(new BaseFloodMetadata(gridSize, [0.25f]));
        GlobalRootEntity wreckDoor = new(new NitroxTransform(new NitroxVector3(-50, -40, 300), NitroxQuaternion.Identity, NitroxVector3.One), GlobalRootEntity.GLOBAL_ROOT_LEVEL,
                                         "wreck-door-class-id", true, new NitroxId(), NitroxTechType.None, null, null, []);
        // Before anyone joins, so the first joiner gets the base's lock (EntitySimulation.AssignGlobalRootEntitiesAndGetData), as in game
        server.WorldEntityManager.AddOrUpdateGlobalRootEntity(baseEntity);
        server.WorldEntityManager.AddOrUpdateGlobalRootEntity(wreckDoor);
        FakePlayer alice = await server.JoinAsync("Alice");
        FakePlayer bob = await server.JoinAsync("Bob");

        // What builds before the fix sent when Alice opened a door in her base
        alice.Send(new EntityMetadataUpdate(baseEntity.Id, new BulkheadDoorMetadata(true)));
        // Then her flood levels change (BaseFlooding, lock holder). Same reliable ordered channel: once Bob has this, he'd have the door state too.
        alice.Send(new EntityMetadataUpdate(baseEntity.Id, new BaseFloodMetadata(gridSize, [0.5f])));
        await bob.WaitForAsync<EntityMetadataUpdate>(packet => packet.Id == baseEntity.Id && packet.NewValue is BaseFloodMetadata);
        bob.ReceivedOf<EntityMetadataUpdate>().Should().NotContain(packet => packet.NewValue is BulkheadDoorMetadata, "a door state isn't the base's metadata");
        // A door state alone, last: the flood levels stay
        alice.Send(new EntityMetadataUpdate(baseEntity.Id, new BulkheadDoorMetadata(false)));
        alice.Send(new EntityMetadataUpdate(wreckDoor.Id, new BulkheadDoorMetadata(true)));
        await bob.WaitForAsync<EntityMetadataUpdate>(packet => packet.Id == wreckDoor.Id);
        bob.ReceivedOf<EntityMetadataUpdate>().Should().NotContain(packet => packet.Id == baseEntity.Id && packet.NewValue is BulkheadDoorMetadata);
        AssertStored(server, baseEntity.Id, wreckDoor.Id);

        await server.RestartAsync();

        AssertStored(server, baseEntity.Id, wreckDoor.Id);
        FakePlayer carol = await server.JoinAsync("Carol");
        carol.InitialSync.GlobalRootEntities.Should().ContainSingle(entity => entity.Id == baseEntity.Id)
             .Which.Metadata.Should().BeEquivalentTo(new BaseFloodMetadata(gridSize, [0.5f]));
    }

    /// <summary>
    ///     A save from a build before the fix: the base's metadata is a door state. It loads as a base without flood data
    ///     (the lock holder's game sends its levels again), not as a door state that a game would apply to the wrong door.
    /// </summary>
    [TestMethod]
    public async Task DoorStateStoredOnBase_ByOlderBuild_IsDroppedOnLoad()
    {
        await using ServerHarness server = await ServerHarness.StartAsync("L2-S20-OldSave");
        BuildEntity baseEntity = CreateBase(new BulkheadDoorMetadata(true));
        server.WorldEntityManager.AddOrUpdateGlobalRootEntity(baseEntity);

        await server.RestartAsync();

        server.EntityRegistry.GetEntityById(baseEntity.Id).Value.Metadata.Should().BeNull();
        FakePlayer alice = await server.JoinAsync("Alice");
        alice.InitialSync.GlobalRootEntities.Should().ContainSingle(entity => entity.Id == baseEntity.Id).Which.Metadata.Should().BeNull();
        alice.Send(new EntityMetadataUpdate(baseEntity.Id, new BaseFloodMetadata(gridSize, [0.75f])));
        await ServerHarness.WaitUntilAsync(() => server.EntityRegistry.GetEntityById(baseEntity.Id).Value.Metadata is BaseFloodMetadata, "the lock holder's flood levels are stored");
    }

    private static void AssertStored(ServerHarness server, NitroxId baseId, NitroxId wreckDoorId)
    {
        server.EntityRegistry.GetEntityById(baseId).Value.Metadata.Should().BeEquivalentTo(new BaseFloodMetadata(gridSize, [0.5f]));
        server.EntityRegistry.GetEntityById(wreckDoorId).Value.Metadata.Should().BeEquivalentTo(new BulkheadDoorMetadata(true));
    }

    private static BuildEntity CreateBase(EntityMetadata metadata)
    {
        BuildEntity baseEntity = BuildEntity.MakeEmpty();
        baseEntity.Id = new NitroxId();
        baseEntity.Level = GlobalRootEntity.GLOBAL_ROOT_LEVEL;
        baseEntity.SpawnedByServer = true;
        baseEntity.Transform = new NitroxTransform(new NitroxVector3(60, -26, 207), NitroxQuaternion.Identity, NitroxVector3.One);
        baseEntity.Metadata = metadata;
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
