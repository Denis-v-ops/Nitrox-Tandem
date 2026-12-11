using System.Collections.Generic;
using System.Threading.Tasks;
using Nitrox.Model.DataStructures;
using Nitrox.Model.DataStructures.GameLogic;
using Nitrox.Model.DataStructures.Unity;
using Nitrox.Model.Subnautica.DataStructures.GameLogic;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;
using Nitrox.Model.Subnautica.Packets;
using Nitrox.Server.Subnautica.Models.GameLogic;
using Nitrox.Test.Helper.Headless;

namespace Nitrox.Test.Server.Headless;

/// <summary>
///     FIX_SPEC S23: the server keeps a creature's health from its simulating player's reports (<see cref="CreatureHealthChanged" />,
///     MULTINAUGHTICA_SPEC M5), so a wounded creature is still wounded for a player who rejoins and after a restart. The
///     health shares the creature's one metadata slot with its other metadata (a cuddlefish's), and neither drops the
///     other. The game side (applying it on spawn) is the L3 scenario M5-CreatureHealth.ps1.
/// </summary>
[TestClass]
[TestCategory("L2")]
public class CreatureHealthPersistsTest
{
    // One level-0 cell (16 m cubes from a multiple of 16) for the creatures
    private static readonly NitroxVector3 position = new(-152, -8, 296);
    private static readonly AbsoluteEntityCell cell = new(position, 0);

    [TestMethod]
    public async Task HitFromThePlayerWhoDoesNotSimulate_IsKept_ForARejoin_AndAfterARestart()
    {
        await using ServerHarness server = await ServerHarness.StartAsync("L2-S23-CreatureHealth");
        FakePlayer alice = await server.JoinAsync("Alice");
        FakePlayer bob = await server.JoinAsync("Bob");
        WorldEntity stalker = await SpawnAsync(alice, "Stalker", null);
        await SeeAsync(alice);
        await SeeAsync(bob);

        // Bob's knife: his game forwards the hit (CreatureHealthManager.ForwardHit), Alice's game applies it and reports the health
        bob.Send(new CreatureDamageAction(stalker.Id, 25f, DamageType.Normal, NitroxVector3.Zero, Optional.Empty, 0));
        await alice.WaitForAsync<CreatureDamageAction>(packet => packet.CreatureId == stalker.Id);
        alice.Send(new CreatureHealthChanged(stalker.Id, 275f, 5f));
        await bob.WaitForAsync<CreatureHealthChanged>(packet => packet.CreatureId == stalker.Id && packet.Health == 275f);
        AssertStored(server, stalker.Id, 275f, 5f, null);

        // Bob rejoins: his game spawns the stalker with its health
        bob.Dispose();
        await ServerHarness.WaitUntilAsync(() => server.Get<PlayerManager>().GetConnectedPlayers().All(player => player.Name != "Bob"), "Bob left");
        FakePlayer bobAgain = await server.JoinAsync("Bob");
        AssertSpawnedWith(await SeeAsync(bobAgain), stalker.Id, 275f, 5f, null);

        await server.RestartAsync();

        AssertStored(server, stalker.Id, 275f, 5f, null);
        FakePlayer carol = await server.JoinAsync("Carol");
        AssertSpawnedWith(await SeeAsync(carol), stalker.Id, 275f, 5f, null);
    }

    [TestMethod]
    public async Task CuddlefishMetadataAndHealth_BothKept_InEitherOrder_AlsoAfterARestart()
    {
        await using ServerHarness server = await ServerHarness.StartAsync("L2-S23-Cuddlefish");
        FakePlayer alice = await server.JoinAsync("Alice");
        FakePlayer bob = await server.JoinAsync("Bob");
        CuddlefishMetadata following = new(true, false, null);
        CuddlefishMetadata staying = new(false, true, null);
        WorldEntity cuddlefish = await SpawnAsync(alice, "Cutefish", following);
        await SeeAsync(alice);
        await SeeAsync(bob);

        // Health after the cuddlefish's metadata
        alice.Send(new CreatureHealthChanged(cuddlefish.Id, 40f));
        await bob.WaitForAsync<CreatureHealthChanged>(packet => packet.CreatureId == cuddlefish.Id);
        AssertStored(server, cuddlefish.Id, 40f, 0f, following);

        // The cuddlefish's metadata after the health: the games get it as before, unwrapped
        alice.Send(new EntityMetadataUpdate(cuddlefish.Id, staying));
        EntityMetadataUpdate relayed = await bob.WaitForAsync<EntityMetadataUpdate>(packet => packet.Id == cuddlefish.Id);
        relayed.NewValue.Should().BeEquivalentTo(staying);
        AssertStored(server, cuddlefish.Id, 40f, 0f, staying);

        // Only the server writes the stored health: a game's attempt is ignored. Then health again: once Bob has it, the attempt was handled.
        bob.Send(new EntityMetadataUpdate(cuddlefish.Id, new CreatureHealthMetadata(9999f, 0f, following)));
        alice.Send(new CreatureHealthChanged(cuddlefish.Id, 35f, 1f));
        await bob.WaitForAsync<CreatureHealthChanged>(packet => packet.CreatureId == cuddlefish.Id && packet.Health == 35f);
        AssertStored(server, cuddlefish.Id, 35f, 1f, staying);

        await server.RestartAsync();

        AssertStored(server, cuddlefish.Id, 35f, 1f, staying);
        FakePlayer carol = await server.JoinAsync("Carol");
        AssertSpawnedWith(await SeeAsync(carol), cuddlefish.Id, 35f, 1f, staying);
    }

    private static void AssertStored(ServerHarness server, NitroxId creatureId, float health, float tempDamage, EntityMetadata? other)
    {
        AssertHealth(server.EntityRegistry.GetEntityById(creatureId).Value.Metadata, health, tempDamage, other);
    }

    private static void AssertSpawnedWith(List<Entity> spawned, NitroxId creatureId, float health, float tempDamage, EntityMetadata? other)
    {
        AssertHealth(spawned.Should().ContainSingle(entity => entity.Id == creatureId).Subject.Metadata, health, tempDamage, other);
    }

    private static void AssertHealth(EntityMetadata metadata, float health, float tempDamage, EntityMetadata? other)
    {
        CreatureHealthMetadata stored = metadata.Should().BeOfType<CreatureHealthMetadata>().Subject;
        stored.Health.Should().Be(health);
        stored.TempDamage.Should().Be(tempDamage);
        if (other == null)
        {
            stored.Metadata.Should().BeNull();
        }
        else
        {
            stored.Metadata.Should().BeEquivalentTo(other, options => options.RespectingRuntimeTypes());
        }
    }

    /// <summary>The entities the server sends when the player's game loads the creatures' cell.</summary>
    private static async Task<List<Entity>> SeeAsync(FakePlayer player)
    {
        player.ClearReceived();
        player.Send(new CellVisibilityChanged(player.SessionId, [cell], []));
        return (await player.WaitForAsync<SpawnEntities>(packet => packet.SpawnedCells.Contains(cell))).Entities;
    }

    /// <summary>
    ///     What a game sends for something it spawns (console "spawn"): the spawner gets its lock.
    /// </summary>
    private static async Task<WorldEntity> SpawnAsync(FakePlayer spawner, string techType, EntityMetadata? metadata)
    {
        WorldEntity entity = new(new NitroxTransform(position, NitroxQuaternion.Identity, NitroxVector3.One), 0, $"{techType}-class-id", false, new NitroxId(),
                                 new NitroxTechType(techType), metadata, null, []);
        spawner.Send(new EntitySpawnedByClient(entity, false, true));
        await spawner.WaitForAsync<SimulationOwnershipChange>(change => change.Entities.Any(simulated => simulated.Id == entity.Id && simulated.SessionId == spawner.SessionId));
        return entity;
    }
}
