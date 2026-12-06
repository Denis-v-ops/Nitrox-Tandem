using System.Threading.Tasks;
using Microsoft.Extensions.Options;
using Nitrox.Model.Configuration;
using Nitrox.Model.DataStructures;
using Nitrox.Model.DataStructures.Unity;
using Nitrox.Model.Subnautica.DataStructures.GameLogic;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities;
using Nitrox.Model.Subnautica.Packets;
using Nitrox.Server.Subnautica.Models.GameLogic;
using Nitrox.Test.Helper.Headless;
using ServerPlayer = Nitrox.Server.Subnautica.Models.Player;

namespace Nitrox.Test.Server.Headless;

/// <summary>
///     COOP_FEATURES_SPEC T6: a Cyclops' critical warnings reach its crew outside it (L2, real server and protocol). The
///     lock holder's game sends <see cref="CyclopsAlert" />; the server passes it on to the players who last stood in that
///     Cyclops, aren't in it and are within <see cref="SubnauticaServerOptions.CyclopsAlertRange" />, the sender included.
///     Nobody aboard, nobody far away, nobody who was never aboard; only from the lock holder; one per sub and kind in 5 s;
///     the crew survives a restart. Each "never received" is proven by a later alert of another kind
///     that does arrive. Without <c>CyclopsAlertProcessor</c> the default processor would relay every alert to everyone
///     else, aboard and far away included.
/// </summary>
[TestClass]
[TestCategory("L2")]
public class CyclopsAlertsOutsideTest
{
    private static readonly NitroxVector3 cyclopsPosition = new(263, -60, 64);
    private static readonly NitroxVector3 hundredMetersAway = cyclopsPosition + new NitroxVector3(100, 0, 0);
    private static readonly NitroxVector3 sixHundredMetersAway = cyclopsPosition + new NitroxVector3(0, 0, 600);

    [TestMethod]
    public async Task Alert_ReachesTheCrewOutside_InRange_AndNobodyElse()
    {
        await using ServerHarness server = await ServerHarness.StartAsync("L2-CyclopsAlerts");
        FakePlayer alice = await server.JoinAsync("Alice");
        FakePlayer bob = await server.JoinAsync("Bob");
        FakePlayer carol = await server.JoinAsync("Carol");
        NitroxId cyclopsId = await BobSpawnsACyclopsAsync(server, bob, alice);

        // Bob is aboard; Alice was aboard and swam 100 m away; Carol is 100 m away too, but was never aboard
        await EnterAsync(server, bob, cyclopsId);
        await EnterAsync(server, alice, cyclopsId);
        await LeaveAsync(server, alice);
        Player(server, "Alice").LastCyclopsId.Should().Be(cyclopsId, "leaving keeps Alice in the crew");
        await MoveAsync(server, alice, hundredMetersAway);
        await MoveAsync(server, carol, hundredMetersAway);
        Player(server, "Carol").LastCyclopsId.Should().BeNull();

        bob.Send(new CyclopsAlert(cyclopsId, CyclopsAlertKind.CreatureAttack));
        CyclopsAlert received = await alice.WaitForAsync<CyclopsAlert>();
        received.CyclopsId.Should().Be(cyclopsId);
        received.Kind.Should().Be(CyclopsAlertKind.CreatureAttack);

        // 600 m away: nothing; back within range: the next one arrives
        await MoveAsync(server, alice, sixHundredMetersAway);
        bob.Send(new CyclopsAlert(cyclopsId, CyclopsAlertKind.HullLow));
        await alice.AssertNotReceivedAsync<CyclopsAlert>(p => p.Kind == CyclopsAlertKind.HullLow, TimeSpan.FromMilliseconds(300));
        await MoveAsync(server, alice, hundredMetersAway);
        bob.Send(new CyclopsAlert(cyclopsId, CyclopsAlertKind.HullCritical));
        await alice.WaitForAsync<CyclopsAlert>(p => p.Kind == CyclopsAlertKind.HullCritical);
        alice.ReceivedOf<CyclopsAlert>().Should().NotContain(p => p.Kind == CyclopsAlertKind.HullLow, "Alice was 600 m away");

        // Carol, never aboard, and Bob, aboard, got none of it: Carol becomes crew and Bob leaves, then each gets the next one
        await EnterAsync(server, carol, cyclopsId);
        await LeaveAsync(server, carol);
        await LeaveAsync(server, bob);
        await MoveAsync(server, bob, cyclopsPosition + new NitroxVector3(0, 30, 0));
        bob.Send(new CyclopsAlert(cyclopsId, CyclopsAlertKind.Fire));
        await carol.WaitForAsync<CyclopsAlert>(p => p.Kind == CyclopsAlertKind.Fire);
        // The lock holder outside is crew too: its own alert comes back
        await bob.WaitForAsync<CyclopsAlert>(p => p.Kind == CyclopsAlertKind.Fire);
        await alice.WaitForAsync<CyclopsAlert>(p => p.Kind == CyclopsAlertKind.Fire);
        carol.ReceivedOf<CyclopsAlert>().Should().ContainSingle("Carol wasn't crew before");
        bob.ReceivedOf<CyclopsAlert>().Should().ContainSingle("Bob was aboard: the game's own lines play for him");
    }

    [TestMethod]
    public async Task Alert_OnlyFromTheLockHolder_OncePer5sPerKind_AndTheOptionTurnsItOff()
    {
        await using ServerHarness server = await ServerHarness.StartAsync("L2-CyclopsAlertsRules");
        FakePlayer alice = await server.JoinAsync("Alice");
        FakePlayer bob = await server.JoinAsync("Bob");
        NitroxId cyclopsId = await BobSpawnsACyclopsAsync(server, bob, alice);
        await EnterAsync(server, alice, cyclopsId);
        await LeaveAsync(server, alice);
        await MoveAsync(server, alice, hundredMetersAway);

        // The server's clock stands still unless the test moves it
        CyclopsAlertService service = server.Get<CyclopsAlertService>();
        long now = 1_000_000;
        service.TickCount = () => now;

        // Alice (crew, outside, no lock) reports a fire: dropped, her game doesn't simulate the sub
        alice.Send(new CyclopsAlert(cyclopsId, CyclopsAlertKind.Fire));
        bob.Send(new CyclopsAlert(cyclopsId, CyclopsAlertKind.CreatureAttack));
        await alice.WaitForAsync<CyclopsAlert>(p => p.Kind == CyclopsAlertKind.CreatureAttack);
        await alice.AssertNotReceivedAsync<CyclopsAlert>(p => p.Kind == CyclopsAlertKind.Fire, TimeSpan.FromMilliseconds(300));

        // A long creature attack: one alert per 5 s; other kinds aren't held back
        now += CyclopsAlertService.COOLDOWN_MS - 1;
        bob.Send(new CyclopsAlert(cyclopsId, CyclopsAlertKind.CreatureAttack));
        bob.Send(new CyclopsAlert(cyclopsId, CyclopsAlertKind.HullLow));
        await alice.WaitForAsync<CyclopsAlert>(p => p.Kind == CyclopsAlertKind.HullLow);
        alice.ReceivedOf<CyclopsAlert>().Should().ContainSingle(p => p.Kind == CyclopsAlertKind.CreatureAttack, "the second bite came within 5 s");
        now += 1;
        bob.Send(new CyclopsAlert(cyclopsId, CyclopsAlertKind.CreatureAttack));
        await ServerHarness.WaitUntilAsync(() => alice.ReceivedOf<CyclopsAlert>().Count(p => p.Kind == CyclopsAlertKind.CreatureAttack) == 2, "a bite 5 s after the first is sent again");

        // Abandon ship too: a sub gives out once, a second one within 5 s is a copy
        bob.Send(new CyclopsAlert(cyclopsId, CyclopsAlertKind.AbandonShip));
        bob.Send(new CyclopsAlert(cyclopsId, CyclopsAlertKind.AbandonShip));
        await alice.WaitForAsync<CyclopsAlert>(p => p.Kind == CyclopsAlertKind.AbandonShip);

        // The option off: nothing; on again: the next one arrives
        IOptions<SubnauticaServerOptions> options = server.Get<IOptions<SubnauticaServerOptions>>();
        options.Value.CyclopsAlertRange = 0;
        bob.Send(new CyclopsAlert(cyclopsId, CyclopsAlertKind.HullCritical));
        await alice.AssertNotReceivedAsync<CyclopsAlert>(p => p.Kind == CyclopsAlertKind.HullCritical, TimeSpan.FromMilliseconds(300));
        options.Value.CyclopsAlertRange = 500;
        bob.Send(new CyclopsAlert(cyclopsId, CyclopsAlertKind.Fire));
        await alice.WaitForAsync<CyclopsAlert>(p => p.Kind == CyclopsAlertKind.Fire);
        alice.ReceivedOf<CyclopsAlert>().Should().NotContain(p => p.Kind == CyclopsAlertKind.HullCritical, "the option was off");
        alice.ReceivedOf<CyclopsAlert>().Should().ContainSingle(p => p.Kind == CyclopsAlertKind.AbandonShip, "the second abandon ship came within 5 s");

        // Not a Cyclops: dropped
        NitroxId seamothId = new();
        bob.Send(new EntitySpawnedByClient(new VehicleEntity(null, 0, new NitroxTransform(cyclopsPosition, NitroxQuaternion.Identity, NitroxVector3.One), string.Empty, false, seamothId,
                                                             new NitroxTechType("Seamoth"), null)));
        await ServerHarness.WaitUntilAsync(() => server.EntityRegistry.TryGetEntityById(seamothId, out VehicleEntity _), "the server has the Seamoth");
        (await server.Get<CyclopsAlertService>().RelayAsync(Player(server, "Bob"), new CyclopsAlert(seamothId, CyclopsAlertKind.CreatureAttack)))
            .Should().Be(CyclopsAlertService.AlertResult.NotACyclops);
    }

    [TestMethod]
    public async Task Crew_SurvivesARestart_AndAnotherCyclopsTakesThePlayerOver()
    {
        await using ServerHarness server = await ServerHarness.StartAsync("L2-CyclopsAlertsRestart");
        FakePlayer alice = await server.JoinAsync("Alice");
        FakePlayer bob = await server.JoinAsync("Bob");
        NitroxId cyclopsId = await BobSpawnsACyclopsAsync(server, bob, alice);
        await EnterAsync(server, alice, cyclopsId);
        await LeaveAsync(server, alice);
        await MoveAsync(server, alice, hundredMetersAway);

        await server.RestartAsync();
        // Bob joins first: the first player takes the transient lock on the global roots, the Cyclops among them
        FakePlayer bobAgain = await server.JoinAsync("Bob");
        FakePlayer aliceAgain = await server.JoinAsync("Alice");
        await ServerHarness.WaitUntilAsync(() => server.Get<SimulationOwnershipData>().GetPlayerForLock(cyclopsId)?.Name == "Bob", "Bob simulates the Cyclops after the restart");
        Player(server, "Alice").LastCyclopsId.Should().Be(cyclopsId, "the crew is saved");
        await MoveAsync(server, aliceAgain, hundredMetersAway);

        bobAgain.Send(new CyclopsAlert(cyclopsId, CyclopsAlertKind.Fire));
        await aliceAgain.WaitForAsync<CyclopsAlert>(p => p.Kind == CyclopsAlertKind.Fire && p.CyclopsId == cyclopsId);

        // Standing in another Cyclops makes Alice its crew; a base doesn't
        NitroxId secondCyclopsId = await SpawnCyclopsAsync(server, bobAgain, hundredMetersAway + new NitroxVector3(20, 0, 0));
        await EnterAsync(server, aliceAgain, secondCyclopsId);
        NitroxId baseId = new();
        NitroxTransform baseTransform = new(hundredMetersAway, NitroxQuaternion.Identity, NitroxVector3.One);
        bobAgain.Send(new EntitySpawnedByClient(new WorldEntity(baseTransform, 0, "Base-class-id", false, baseId, new NitroxTechType("Base"), null, null, []), false, false));
        await ServerHarness.WaitUntilAsync(() => server.EntityRegistry.TryGetEntityById(baseId, out WorldEntity? _), "the server knows the base");
        aliceAgain.Send(new SubRootChanged(aliceAgain.SessionId, Optional.Of(baseId)));
        await ServerHarness.WaitUntilAsync(() => Player(server, "Alice").SubRootId.OrNull() == baseId, "the server has Alice in the base");
        Player(server, "Alice").LastCyclopsId.Should().Be(secondCyclopsId);
    }

    /// <summary>
    ///     A Cyclops a player's game spawned: the server gives that player its lock (as for any new vehicle).
    /// </summary>
    private static async Task<NitroxId> BobSpawnsACyclopsAsync(ServerHarness server, FakePlayer bob, FakePlayer other)
    {
        NitroxId cyclopsId = await SpawnCyclopsAsync(server, bob, cyclopsPosition);
        await other.WaitForAsync<SimulationOwnershipChange>(p => p.Entities.Exists(e => e.Id == cyclopsId && e.SessionId == bob.SessionId));
        server.Get<SimulationOwnershipData>().GetPlayerForLock(cyclopsId)!.Name.Should().Be("Bob");
        return cyclopsId;
    }

    private static async Task<NitroxId> SpawnCyclopsAsync(ServerHarness server, FakePlayer spawner, NitroxVector3 position)
    {
        NitroxId id = new();
        VehicleEntity cyclops = new(null, 0, new NitroxTransform(position, NitroxQuaternion.Identity, NitroxVector3.One), string.Empty, false, id, new NitroxTechType("Cyclops"), null);
        spawner.Send(new EntitySpawnedByClient(cyclops));
        await ServerHarness.WaitUntilAsync(() => server.EntityRegistry.TryGetEntityById(id, out VehicleEntity _), "the server has the Cyclops");
        return id;
    }

    private static async Task EnterAsync(ServerHarness server, FakePlayer player, NitroxId subId)
    {
        player.Send(new SubRootChanged(player.SessionId, Optional.Of(subId)));
        await ServerHarness.WaitUntilAsync(() => Player(server, player.Name).SubRootId.OrNull() == subId, $"the server has {player.Name} aboard");
    }

    private static async Task LeaveAsync(ServerHarness server, FakePlayer player)
    {
        player.Send(new SubRootChanged(player.SessionId, Optional.Empty));
        await ServerHarness.WaitUntilAsync(() => !Player(server, player.Name).SubRootId.HasValue, $"the server has {player.Name} outside");
    }

    private static async Task MoveAsync(ServerHarness server, FakePlayer player, NitroxVector3 position)
    {
        player.Send(new PlayerMovement(player.SessionId, position, NitroxVector3.Zero, NitroxQuaternion.Identity, NitroxQuaternion.Identity));
        await ServerHarness.WaitUntilAsync(() => Player(server, player.Name).Position == position, $"the server has {player.Name}'s position");
    }

    private static ServerPlayer Player(ServerHarness server, string name)
    {
        server.Get<PlayerManager>().TryGetPlayerByName(name, out ServerPlayer? player).Should().BeTrue();
        return player!;
    }
}
