using System.Threading.Tasks;
using Nitrox.Model.DataStructures;
using Nitrox.Model.DataStructures.Unity;
using Nitrox.Model.Subnautica.DataStructures.GameLogic;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;
using Nitrox.Model.Subnautica.Packets;
using Nitrox.Test.Helper.Headless;

namespace Nitrox.Test.Server.Headless;

/// <summary>
///     FIX_SPEC S21, the server side of Cyclops breaches and fires. Welding only raises a breach's health
///     (<c>LiveMixin_AddHealth_Patch</c> sends it after every weld), so a lower health from a game is a stale update and is
///     neither stored nor relayed, as with the Aurora's radiation leaks. A breach that opens again after a repair is a new
///     entity and starts over. A Cyclops fire put out is gone from the server, also after a restart.
/// </summary>
[TestClass]
[TestCategory("L2")]
public class CyclopsBreachWeldTest
{
    private const int STANDARD_MOTOR_MODE = 1;

    /// <summary><c>CyclopsDamagePoint.RestoreHealth</c>: the health of a breach that just opened.</summary>
    private const float OPENED_HEALTH = 1f;

    [TestMethod]
    public async Task StaleWeld_DoesNotPushTheBreachBack_AndAReopenedBreachStartsOver()
    {
        await using ServerHarness server = await ServerHarness.StartAsync("L2-S21-BreachWeld");
        FakePlayer alice = await server.JoinAsync("Alice");
        FakePlayer bob = await server.JoinAsync("Bob");
        NitroxId cyclopsId = await SpawnCyclopsAsync(alice, bob);
        NitroxId breachId = new();
        // Cyclops.OnCreateDamagePoint: the lock holder's game opens a breach
        alice.Send(new EntitySpawnedByClient(new CyclopsDamagePointEntity(3, breachId, new CyclopsDamagePointMetadata(OPENED_HEALTH), cyclopsId)));
        await bob.WaitForAsync<SpawnEntities>(packet => packet.Entities.Exists(entity => entity.Id == breachId));

        // Both weld. Bob's weld is further along; Alice's update with less health is from before it reached her game.
        bob.Send(new EntityMetadataUpdate(breachId, new CyclopsDamagePointMetadata(40f)));
        await alice.WaitForAsync<EntityMetadataUpdate>(packet => packet.Id == breachId && Health(packet) == 40f);
        alice.Send(new EntityMetadataUpdate(breachId, new CyclopsDamagePointMetadata(25f)));
        alice.Send(new EntityMetadataUpdate(breachId, new CyclopsDamagePointMetadata(60f)));
        // Same reliable ordered channel: once Bob has 60, he'd have had 25 before it
        await bob.WaitForAsync<EntityMetadataUpdate>(packet => packet.Id == breachId && Health(packet) == 60f);
        bob.ReceivedOf<EntityMetadataUpdate>().Should().NotContain(packet => packet.Id == breachId && Health(packet) == 25f, "a stale weld isn't relayed");
        AssertStoredHealth(server, breachId, 60f);

        await server.RestartAsync();

        AssertStoredHealth(server, breachId, 60f);
        FakePlayer aliceAgain = await server.JoinAsync("Alice");
        FakePlayer bobAgain = await server.JoinAsync("Bob");
        // Welded shut (Cyclops.OnDamagePointRepaired), then a later hit opens the same slot again (Cyclops.OnCreateDamagePoint: new id)
        bobAgain.Send(new EntityDestroyed(breachId));
        NitroxId reopenedId = new();
        aliceAgain.Send(new EntitySpawnedByClient(new CyclopsDamagePointEntity(3, reopenedId, new CyclopsDamagePointMetadata(OPENED_HEALTH), cyclopsId)));
        await bobAgain.WaitForAsync<SpawnEntities>(packet => packet.Entities.Exists(entity => entity.Id == reopenedId));
        server.EntityRegistry.TryGetEntityById(breachId, out Entity _).Should().BeFalse("the repaired breach is gone");
        AssertStoredHealth(server, reopenedId, OPENED_HEALTH);
        bobAgain.Send(new EntityMetadataUpdate(reopenedId, new CyclopsDamagePointMetadata(20f)));
        await aliceAgain.WaitForAsync<EntityMetadataUpdate>(packet => packet.Id == reopenedId && Health(packet) == 20f);
        AssertStoredHealth(server, reopenedId, 20f);
    }

    /// <summary>
    ///     What <c>Fires.OnDouse</c> sends once a Cyclops fire is out (health 0, one-shot). The fire is a child of the
    ///     Cyclops, a global root: it must be gone from the Cyclops' children too, or the next save brings it back.
    /// </summary>
    [TestMethod]
    public async Task DousedCyclopsFire_IsGone_AlsoAfterRestart()
    {
        await using ServerHarness server = await ServerHarness.StartAsync("L2-S21-CyclopsFire");
        FakePlayer alice = await server.JoinAsync("Alice");
        FakePlayer bob = await server.JoinAsync("Bob");
        NitroxId cyclopsId = await SpawnCyclopsAsync(alice, bob);
        NitroxId fireId = new();
        NitroxId burningFireId = new();
        // Fires.OnCreate
        alice.Send(new EntitySpawnedByClient(new CyclopsFireEntity(CyclopsRooms.EngineRoom, 1, fireId, cyclopsId)));
        alice.Send(new EntitySpawnedByClient(new CyclopsFireEntity(CyclopsRooms.Helm, 0, burningFireId, cyclopsId)));
        await bob.WaitForAsync<SpawnEntities>(packet => packet.Entities.Exists(entity => entity.Id == burningFireId));

        bob.Send(new FireDoused(fireId, 0f, null, 0f, true));
        await alice.WaitForAsync<FireDoused>(packet => packet.Id == fireId);
        AssertFires(server, cyclopsId, fireId, burningFireId);

        await server.RestartAsync();

        AssertFires(server, cyclopsId, fireId, burningFireId);
        FakePlayer carol = await server.JoinAsync("Carol");
        carol.InitialSync.GlobalRootEntities.Should().ContainSingle(entity => entity.Id == cyclopsId)
             .Which.ChildEntities.Should().ContainSingle(child => child is CyclopsFireEntity).Which.Id.Should().Be(burningFireId);
    }

    private static async Task<NitroxId> SpawnCyclopsAsync(FakePlayer alice, FakePlayer bob)
    {
        NitroxId cyclopsId = new();
        alice.Send(new EntitySpawnedByClient(new VehicleEntity(null, 0, new NitroxTransform(new NitroxVector3(263, -40, 64), NitroxQuaternion.Identity, NitroxVector3.One), string.Empty, false,
                                                               cyclopsId, new NitroxTechType("Cyclops"), new CyclopsMetadata(false, false, false, true, STANDARD_MOTOR_MODE, 1200, false))));
        await bob.WaitForAsync<SpawnEntities>(packet => packet.Entities.Exists(entity => entity.Id == cyclopsId));
        return cyclopsId;
    }

    private static float Health(EntityMetadataUpdate packet) => ((CyclopsDamagePointMetadata)packet.NewValue).Health;

    private static void AssertStoredHealth(ServerHarness server, NitroxId breachId, float health)
    {
        server.EntityRegistry.GetEntityById(breachId).Value.Metadata.Should().BeOfType<CyclopsDamagePointMetadata>().Which.Health.Should().Be(health);
    }

    private static void AssertFires(ServerHarness server, NitroxId cyclopsId, NitroxId dousedId, NitroxId burningId)
    {
        server.EntityRegistry.TryGetEntityById(dousedId, out Entity _).Should().BeFalse("the fire put out is gone");
        server.EntityRegistry.GetEntityById(cyclopsId).Value.ChildEntities.Should().ContainSingle(child => child is CyclopsFireEntity).Which.Id.Should().Be(burningId);
    }
}
