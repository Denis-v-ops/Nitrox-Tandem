using System.Threading.Tasks;
using Nitrox.Model.DataStructures;
using Nitrox.Model.DataStructures.GameLogic;
using Nitrox.Model.Subnautica.DataStructures.GameLogic;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;
using Nitrox.Model.Subnautica.Packets;
using Nitrox.Server.Subnautica.Models.GameLogic;
using Nitrox.Test.Helper.Headless;
using ServerPlayer = Nitrox.Server.Subnautica.Models.Player;

namespace Nitrox.Test.Server.Headless;

/// <summary>
///     COOP_FEATURES_SPEC T3: the other games learn what a player wears from the <see cref="PlayerMetadata" /> of the
///     player's entity, and keep it out of their copy of that player's inventory. A game whose player held the transient
///     lock on their own entity sent the player's oxygen as that entity's metadata after every health change, which
///     replaced the worn items on the server (seen in the two players' save). L2, real server and protocol.
/// </summary>
[TestClass]
[TestCategory("L2")]
public class PlayerWornItemsMetadataTest
{
    [TestMethod]
    public async Task OtherMetadata_ForAPlayerEntity_IsIgnored()
    {
        await using ServerHarness server = await ServerHarness.StartAsync("L2-WornItemsKept");
        FakePlayer alice = await server.JoinAsync("Alice");
        FakePlayer bob = await server.JoinAsync("Bob");
        NitroxId aliceId = alice.InitialSync.PlayerGameObjectId;
        NitroxId tankId = new();
        await PickUpAsync(server, alice, bob, Item(tankId, "Tank", aliceId));
        alice.Send(new EntityMetadataUpdate(aliceId, Wearing(tankId, "Tank", "Tank")));
        await bob.WaitForAsync<EntityMetadataUpdate>(packet => packet.Id == aliceId && packet.NewValue is PlayerMetadata);
        bob.ClearReceived();

        // What Alice's game sent after her health changed (LiveMixin_TakeDamage_Patch.BroadcastDefaultTookDamage), then a
        // sentinel: packets from Alice are processed in order, so a relayed oxygen update would reach Bob first.
        alice.Send(new EntityMetadataUpdate(aliceId, new OxygenMetadata(45)));
        alice.Send(new EntityMetadataUpdate(tankId, new OxygenMetadata(30)));
        EntityMetadataUpdate first = await bob.WaitForAsync<EntityMetadataUpdate>();
        first.Id.Should().Be(tankId, "the oxygen meant for Alice's entity isn't relayed");

        server.EntityRegistry.TryGetEntityById(aliceId, out PlayerEntity aliceEntity).Should().BeTrue();
        aliceEntity.Metadata.Should().BeOfType<PlayerMetadata>().Which.EquippedItems.Should().ContainSingle(item => item.Id == tankId);
        server.Get<PlayerManager>().TryGetPlayerByName("Alice", out ServerPlayer? aliceOnServer).Should().BeTrue();
        aliceOnServer!.EquippedItems.Should().Contain("Tank", tankId);

        // Who joins later is told what Alice wears
        FakePlayer carol = await server.JoinAsync("Carol");
        WornBy(carol.InitialSync.GlobalRootEntities, aliceId).Should().ContainSingle(item => item.Id == tankId && item.Slot == "Tank");
    }

    [TestMethod]
    public async Task Join_RestoresTheWornItems_OfAPlayerEntityThatLostThem()
    {
        await using ServerHarness server = await ServerHarness.StartAsync("L2-WornItemsRestored");
        FakePlayer alice = await server.JoinAsync("Alice");
        FakePlayer bob = await server.JoinAsync("Bob");
        NitroxId aliceId = alice.InitialSync.PlayerGameObjectId;
        NitroxId tankId = new();
        NitroxId finsId = new();
        await PickUpAsync(server, alice, bob, Item(tankId, "HighCapacityTank", aliceId));
        await PickUpAsync(server, alice, bob, Item(finsId, "UltraGlideFins", aliceId));
        PlayerMetadata wearing = new([new PlayerMetadata.EquippedItem(tankId, "Tank", new NitroxTechType("HighCapacityTank")),
                                      new PlayerMetadata.EquippedItem(finsId, "Foots", new NitroxTechType("UltraGlideFins"))]);
        alice.Send(new EntityMetadataUpdate(aliceId, wearing));
        await bob.WaitForAsync<EntityMetadataUpdate>(packet => packet.Id == aliceId);
        // A save from before the server ignored such updates: Alice's entity holds her oxygen instead
        server.EntityRegistry.TryGetEntityById(aliceId, out PlayerEntity aliceEntity).Should().BeTrue();
        aliceEntity.Metadata = new OxygenMetadata(45);

        await server.RestartAsync();
        server.EntityRegistry.TryGetEntityById(aliceId, out aliceEntity).Should().BeTrue();
        aliceEntity.Metadata.Should().BeOfType<OxygenMetadata>("the save kept it (the test's precondition)");

        // Bob is there first and sees Alice join; Carol joins after both
        FakePlayer bobAgain = await server.JoinAsync("Bob");
        FakePlayer aliceAgain = await server.JoinAsync("Alice");
        PlayerJoinedMultiplayerSession joined = await bobAgain.WaitForAsync<PlayerJoinedMultiplayerSession>(packet => packet.PlayerEntity.Id == aliceId);
        AssertWearing(joined.PlayerEntity.Metadata, tankId, finsId);
        AssertWearing(Find(aliceAgain.InitialSync.GlobalRootEntities, aliceId).Metadata, tankId, finsId);
        FakePlayer carol = await server.JoinAsync("Carol");
        AssertWearing(Find(carol.InitialSync.GlobalRootEntities, aliceId).Metadata, tankId, finsId);
        server.EntityRegistry.TryGetEntityById(aliceId, out aliceEntity).Should().BeTrue();
        AssertWearing(aliceEntity.Metadata, tankId, finsId);
    }

    private static void AssertWearing(EntityMetadata? metadata, NitroxId tankId, NitroxId finsId)
    {
        PlayerMetadata playerMetadata = metadata.Should().BeOfType<PlayerMetadata>().Subject;
        playerMetadata.EquippedItems.Should().HaveCount(2);
        playerMetadata.EquippedItems.Should().ContainSingle(item => item.Id == tankId && item.Slot == "Tank" && item.TechType.Name == "HighCapacityTank");
        playerMetadata.EquippedItems.Should().ContainSingle(item => item.Id == finsId && item.Slot == "Foots" && item.TechType.Name == "UltraGlideFins");
    }

    private static List<PlayerMetadata.EquippedItem> WornBy(IEnumerable<Entity> roots, NitroxId playerId)
    {
        return Find(roots, playerId).Metadata.Should().BeOfType<PlayerMetadata>().Subject.EquippedItems;
    }

    private static PlayerMetadata Wearing(NitroxId id, string slot, string techType) => new([new PlayerMetadata.EquippedItem(id, slot, new NitroxTechType(techType))]);

    private static Entity Find(IEnumerable<Entity> roots, NitroxId id)
    {
        Stack<Entity> pending = new(roots);
        while (pending.Count > 0)
        {
            Entity entity = pending.Pop();
            if (entity.Id == id)
            {
                return entity;
            }
            foreach (Entity child in entity.ChildEntities)
            {
                pending.Push(child);
            }
        }
        throw new AssertFailedException($"No entity {id} in the join payload");
    }

    /// <summary>
    ///     What a game sends when its player picks something up (<c>Items.PickedUp</c>); the partner gets the spawn.
    /// </summary>
    private static async Task PickUpAsync(ServerHarness server, FakePlayer picker, FakePlayer partner, InventoryItemEntity item)
    {
        picker.Send(new PickupItem(item));
        await partner.WaitForAsync<SpawnEntities>(packet => packet.Entities.Any(entity => entity.Id == item.Id));
        server.EntityRegistry.TryGetEntityById(item.Id, out InventoryItemEntity _).Should().BeTrue();
    }

    private static InventoryItemEntity Item(NitroxId id, string techType, NitroxId inventoryId) => new(id, $"{techType}-class-id", new NitroxTechType(techType), null, inventoryId, []);
}
