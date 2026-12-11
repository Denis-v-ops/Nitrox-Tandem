using NitroxClient.GameLogic;

namespace Nitrox.Test.Client.GameLogic;

/// <summary>
///     COOP_FEATURES_SPEC T1: which kills of the local player put them down and which go through (L1).
/// </summary>
[TestClass]
public class DownedRulesTest
{
    private static bool GoesDown(bool featureOn = true, bool alreadyDowned = false, float oxygen = 30, bool subDestroyed = false, DamageType type = DamageType.Normal) =>
        DownedRules.GoesDown(new DownedKillContext(featureOn, alreadyDowned, oxygen, subDestroyed, type));

    [TestMethod]
    public void LethalDamage_PutsThePlayerDown()
    {
        foreach (DamageType type in new[] { DamageType.Normal, DamageType.Puncture, DamageType.Electrical, DamageType.Poison, DamageType.Cold, DamageType.Explosive, DamageType.Fire, DamageType.Starve })
        {
            GoesDown(type: type).Should().BeTrue($"{type} damage gives a rescue window");
        }
    }

    [TestMethod]
    public void TheseKillsGoThrough()
    {
        GoesDown(featureOn: false).Should().BeFalse("RescueWindowSeconds 0 turns the feature off");
        GoesDown(alreadyDowned: true).Should().BeFalse("drowning and the timer kill a downed player");
        GoesDown(oxygen: 0).Should().BeFalse("out of air: drowning kills");
        GoesDown(oxygen: 0.4f).Should().BeFalse("less than a second of air counts as out of air");
        GoesDown(subDestroyed: true).Should().BeFalse("the Cyclops explosion kills everyone aboard");
        GoesDown(type: DamageType.Heat).Should().BeFalse("lava and heat (TemperatureDamage deals Heat) kill");
    }

    [TestMethod]
    public void AirSeconds_FollowTheGamesDrainRate()
    {
        // Player.GetOxygenPerBreath: 1 per second, 1.5 at depth class 2, 2 at class 3, 1 anywhere with a rebreather
        DownedRules.AirSeconds(30, losesAir: true, depthClass: 1, hasRebreather: false).Should().Be(30);
        DownedRules.AirSeconds(30, losesAir: true, depthClass: 2, hasRebreather: false).Should().Be(20);
        DownedRules.AirSeconds(30, losesAir: true, depthClass: 3, hasRebreather: false).Should().Be(15);
        DownedRules.AirSeconds(30, losesAir: true, depthClass: 3, hasRebreather: true).Should().Be(30);
        DownedRules.AirSeconds(30, losesAir: false, depthClass: 3, hasRebreather: false).Should().Be(-1, "at the surface or in a base the air doesn't run out");
    }

    [TestMethod]
    public void Deadline_IsTheWindow_OrTheAirIfItRunsOutFirst()
    {
        DownedRules.DeadlineSeconds(60, 21).Should().Be(21);
        DownedRules.DeadlineSeconds(30, 45).Should().Be(30);
        DownedRules.DeadlineSeconds(60, -1).Should().Be(60, "no air limit");
    }

    [TestMethod]
    public void TheCountdownNamesTheNearestPartnerWhoIsUp()
    {
        DownedRules.NearestHelper([]).Should().BeNull();
        DownedRules.NearestHelper([new PartnerDistance("Bob", 85, false)]).Should().Be(new PartnerDistance("Bob", 85, false));
        DownedRules.NearestHelper([new PartnerDistance("Bob", 85, false), new PartnerDistance("Carol", 20, true), new PartnerDistance("Dave", 40, false)])
                   ?.Name.Should().Be("Dave", "Carol is closer but down too");
        DownedRules.NearestHelper([new PartnerDistance("Carol", 20, true)]).Should().BeNull("nobody who is up");
        DownedRules.Meters(84.6f).Should().Be(85);
        DownedRules.Meters(-0.4f).Should().Be(0);
    }

    [TestMethod]
    public void ReviveHoldTimes()
    {
        DownedRules.ReviveSeconds(withKit: false).Should().Be(6);
        DownedRules.ReviveSeconds(withKit: true).Should().Be(2);
    }
}
