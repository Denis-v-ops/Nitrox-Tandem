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
///     FIX_SPEC S20, proper fix: each bulkhead door built into a base gets its own <see cref="BulkheadDoorEntity" /> under the
///     base (<see cref="BulkheadDoorRegistered" />, sent by <c>BulkheadDoorManager</c> on the door's first toggle), whose
///     metadata is the door's state. The base keeps its flood levels; two doors keep their own states through a restart and
///     reach a late joiner; a second registration of one door gets the first; a deconstructed bulkhead takes its door along.
/// </summary>
[TestClass]
[TestCategory("L2")]
public class BulkheadDoorEntityTest
{
    private static readonly NitroxInt3 gridSize = new(3, 1, 1);
    private static readonly NitroxBaseFace firstFace = new(new NitroxInt3(0, 0, 0), 2);
    private static readonly NitroxBaseFace secondFace = new(new NitroxInt3(1, 0, 0), 2);

    [TestMethod]
    public async Task TwoDoors_KeepTheirStates_NextToTheFloodLevels_AfterARestart()
    {
        await using ServerHarness server = await ServerHarness.StartAsync("L2-S20-DoorEntities");
        BuildEntity baseEntity = CreateBase(new BaseFloodMetadata(gridSize, [0f, 0.5f, 0f]));
        server.WorldEntityManager.AddOrUpdateGlobalRootEntity(baseEntity);
        FakePlayer alice = await server.JoinAsync("Alice");
        FakePlayer bob = await server.JoinAsync("Bob");

        // First toggles: each game registers the door it opened or closed (BulkheadDoorManager.OnDoorStateChanged)
        BulkheadDoorEntity first = new(new NitroxId(), baseEntity.Id, firstFace, new BulkheadDoorMetadata(true));
        BulkheadDoorEntity second = new(new NitroxId(), baseEntity.Id, secondFace, new BulkheadDoorMetadata(true));
        alice.Send(new BulkheadDoorRegistered(first));
        await bob.WaitForAsync<BulkheadDoorRegistered>(packet => packet.Entity.Id == first.Id);
        bob.Send(new BulkheadDoorRegistered(second));
        await alice.WaitForAsync<BulkheadDoorRegistered>(packet => packet.Entity.Id == second.Id);
        // Later toggles are metadata updates on the door's own id: Bob closes the second door
        bob.Send(new EntityMetadataUpdate(second.Id, new BulkheadDoorMetadata(false)));
        await alice.WaitForAsync<EntityMetadataUpdate>(packet => packet.Id == second.Id);
        AssertStored(server, baseEntity.Id, first.Id, second.Id);

        await server.RestartAsync();

        AssertStored(server, baseEntity.Id, first.Id, second.Id);
        FakePlayer carol = await server.JoinAsync("Carol");
        BuildEntity sentBase = carol.InitialSync.GlobalRootEntities.OfType<BuildEntity>().Should().ContainSingle(entity => entity.Id == baseEntity.Id).Subject;
        sentBase.Metadata.Should().BeOfType<BaseFloodMetadata>();
        sentBase.ChildEntities.OfType<BulkheadDoorEntity>().Should().ContainSingle(door => door.Id == first.Id).Which.Metadata.Should().BeEquivalentTo(new BulkheadDoorMetadata(true));
        sentBase.ChildEntities.OfType<BulkheadDoorEntity>().Should().ContainSingle(door => door.Id == second.Id).Which.Metadata.Should().BeEquivalentTo(new BulkheadDoorMetadata(false));
    }

    [TestMethod]
    public async Task SecondRegistrationOfADoor_IsAnsweredWithTheFirst_AndARebuiltBulkheadGetsANewDoor()
    {
        await using ServerHarness server = await ServerHarness.StartAsync("L2-S20-DoorRegistration");
        BuildEntity baseEntity = CreateBase(null);
        server.WorldEntityManager.AddOrUpdateGlobalRootEntity(baseEntity);
        FakePlayer alice = await server.JoinAsync("Alice");
        FakePlayer bob = await server.JoinAsync("Bob");

        // Both toggle the same door before either knows the other's id
        BulkheadDoorEntity alices = new(new NitroxId(), baseEntity.Id, firstFace, new BulkheadDoorMetadata(true));
        BulkheadDoorEntity bobs = new(new NitroxId(), baseEntity.Id, firstFace, new BulkheadDoorMetadata(false));
        alice.Send(new BulkheadDoorRegistered(alices));
        await bob.WaitForAsync<BulkheadDoorRegistered>(packet => packet.Entity.Id == alices.Id);
        bob.ClearReceived();
        bob.Send(new BulkheadDoorRegistered(bobs));
        BulkheadDoorRegistered answer = await bob.WaitForAsync<BulkheadDoorRegistered>(packet => packet.Entity.Id == alices.Id);
        answer.Entity.Face.Should().Be(firstFace);
        server.EntityRegistry.GetEntityById(baseEntity.Id).Value.ChildEntities.OfType<BulkheadDoorEntity>().Should().ContainSingle().Which.Id.Should().Be(alices.Id);
        server.EntityRegistry.TryGetEntityById(bobs.Id, out Entity _).Should().BeFalse();

        // Alice deconstructs the bulkhead: its ghost takes the door's id (BaseDeconstructable_Deconstruct_Patch), so the door goes with it
        GhostEntity ghost = GhostEntity.MakeEmpty();
        ghost.Id = alices.Id;
        ghost.ParentId = baseEntity.Id;
        ghost.Transform = new NitroxTransform(NitroxVector3.Zero, NitroxQuaternion.Identity, NitroxVector3.One);
        ghost.TechType = new NitroxTechType("BaseBulkhead");
        ghost.BaseData = baseEntity.BaseData;
        alice.Send(new PieceDeconstructed(baseEntity.Id, alices.Id, default, ghost, baseEntity.BaseData, 1));
        await bob.WaitForAsync<PieceDeconstructed>(packet => packet.PieceId == alices.Id);
        await ServerHarness.WaitUntilAsync(() => server.EntityRegistry.GetEntityById(baseEntity.Id).Value.ChildEntities.OfType<BulkheadDoorEntity>().Count() == 0, "the door went with its bulkhead");

        // Built again, the bulkhead's door is a new one
        BulkheadDoorEntity rebuilt = new(new NitroxId(), baseEntity.Id, firstFace, new BulkheadDoorMetadata(false));
        bob.ClearReceived();
        bob.Send(new BulkheadDoorRegistered(rebuilt));
        await alice.WaitForAsync<BulkheadDoorRegistered>(packet => packet.Entity.Id == rebuilt.Id);
        server.EntityRegistry.GetEntityById(baseEntity.Id).Value.ChildEntities.OfType<BulkheadDoorEntity>().Should().ContainSingle().Which.Id.Should().Be(rebuilt.Id);
        bob.ReceivedOf<BulkheadDoorRegistered>().Should().BeEmpty("nothing to correct");
    }

    private static void AssertStored(ServerHarness server, NitroxId baseId, NitroxId firstId, NitroxId secondId)
    {
        server.EntityRegistry.GetEntityById(baseId).Value.Metadata.Should().BeEquivalentTo(new BaseFloodMetadata(gridSize, [0f, 0.5f, 0f]));
        server.EntityRegistry.GetEntityById(firstId).Value.Should().BeOfType<BulkheadDoorEntity>().Which.Metadata.Should().BeEquivalentTo(new BulkheadDoorMetadata(true));
        server.EntityRegistry.GetEntityById(secondId).Value.Should().BeOfType<BulkheadDoorEntity>().Which.Metadata.Should().BeEquivalentTo(new BulkheadDoorMetadata(false));
        server.EntityRegistry.GetEntityById(baseId).Value.ChildEntities.OfType<BulkheadDoorEntity>().Should().HaveCount(2);
    }

    private static BuildEntity CreateBase(EntityMetadata? metadata)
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
