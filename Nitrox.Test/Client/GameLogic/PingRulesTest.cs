using Nitrox.Model.Subnautica.DataStructures.GameLogic;

namespace NitroxClient.GameLogic;

/// <summary>
///     COOP_FEATURES_SPEC F2: what a ping says, how long it lasts, and its price (§2.2).
/// </summary>
[TestClass]
public class PingRulesTest
{
    [TestMethod]
    public void AggressiveCreatureIsDanger_EvenWhenItCouldBePickedUp()
    {
        PingRules.SelectKind(isAggressiveCreature: true, isLoot: false).Should().Be(PingKind.Danger);
        PingRules.SelectKind(isAggressiveCreature: true, isLoot: true).Should().Be(PingKind.Danger);
    }

    [TestMethod]
    public void LootIsLook_AnythingElseIsComeHere()
    {
        PingRules.SelectKind(isAggressiveCreature: false, isLoot: true).Should().Be(PingKind.Look);
        PingRules.SelectKind(isAggressiveCreature: false, isLoot: false).Should().Be(PingKind.ComeHere);
    }

    [TestMethod]
    public void APartnerIsLook_NotComeHere()
    {
        // MULTINAUGHTICA_SPEC M9: "come here" at the partner's body would end at once, they're already there
        PingRules.SelectKind(isAggressiveCreature: false, isLoot: false, isPartner: true).Should().Be(PingKind.Look);
    }

    [TestMethod]
    public void CreatureIsAggressiveWhileAliveAndHuntingPlayersOrVehicles()
    {
        PingRules.IsAggressive(isAlive: true, huntsPlayer: true, attacksPilotedVehicles: false, isCrashfish: false).Should().BeTrue();
        PingRules.IsAggressive(isAlive: true, huntsPlayer: false, attacksPilotedVehicles: true, isCrashfish: false).Should().BeTrue();
        PingRules.IsAggressive(isAlive: true, huntsPlayer: false, attacksPilotedVehicles: false, isCrashfish: true).Should().BeTrue();
        PingRules.IsAggressive(isAlive: true, huntsPlayer: false, attacksPilotedVehicles: false, isCrashfish: false).Should().BeFalse("a peaceful creature");
        PingRules.IsAggressive(isAlive: false, huntsPlayer: true, attacksPilotedVehicles: true, isCrashfish: false).Should().BeFalse("a dead one bites no more");
    }

    [TestMethod]
    public void LifetimePerKind()
    {
        PingRules.Lifetime(PingKind.Danger).Should().Be(15f);
        PingRules.Lifetime(PingKind.Look).Should().Be(10f);
        PingRules.Lifetime(PingKind.ComeHere).Should().Be(30f);
    }

    [TestMethod]
    public void WithoutInterferencePingsShowAtAnyDistance()
    {
        PingRules.ShowsForReceiver(receiverInterfered: false, senderInterfered: false, distanceToSender: 240f).Should().BeTrue();
    }

    [TestMethod]
    public void InterferenceOnEitherSideLimitsPingsToNearTheSender()
    {
        PingRules.ShowsForReceiver(receiverInterfered: true, senderInterfered: false, distanceToSender: 49f).Should().BeTrue();
        PingRules.ShowsForReceiver(receiverInterfered: true, senderInterfered: false, distanceToSender: 50f).Should().BeTrue();
        PingRules.ShowsForReceiver(receiverInterfered: true, senderInterfered: false, distanceToSender: 51f).Should().BeFalse();
        PingRules.ShowsForReceiver(receiverInterfered: false, senderInterfered: true, distanceToSender: 51f).Should().BeFalse();
        PingRules.ShowsForReceiver(receiverInterfered: true, senderInterfered: true, distanceToSender: 120f).Should().BeFalse();
        PingRules.ShowsForReceiver(receiverInterfered: false, senderInterfered: true, distanceToSender: 10f).Should().BeTrue();
    }

    [TestMethod]
    public void DangerPulsesFastest_APlaceSlowest()
    {
        PingRules.PulsePeriod(PingKind.Danger).Should().BeLessThan(PingRules.PulsePeriod(PingKind.Look));
        PingRules.PulsePeriod(PingKind.Look).Should().BeLessThan(PingRules.PulsePeriod(PingKind.ComeHere));
    }

    [TestMethod]
    public void PulseRepeats()
    {
        PingRules.PulsePhase(0f, 2f).Should().Be(0f);
        PingRules.PulsePhase(1f, 2f).Should().BeApproximately(0.5f, 0.001f);
        PingRules.PulsePhase(5f, 2f).Should().BeApproximately(0.5f, 0.001f, "the third pulse, halfway");
        PingRules.PulsePhase(-1f, 2f).Should().Be(0f);
    }

    [TestMethod]
    public void RingGrowsAndFadesWithinAPulse()
    {
        PingRules.PulseDiameter(0f, 10f).Should().Be(PingRules.PULSE_START_DIAMETER);
        PingRules.PulseDiameter(1f, 10f).Should().Be(PingRules.PULSE_END_DIAMETER);
        PingRules.PulseDiameter(0.5f, 10f).Should().BeGreaterThan((PingRules.PULSE_START_DIAMETER + PingRules.PULSE_END_DIAMETER) / 2f, "it grows fast, then slows");
        PingRules.PulseStrength(0f).Should().Be(1f);
        PingRules.PulseStrength(1f).Should().Be(0f);
    }

    [TestMethod]
    public void FarRingKeepsItsSizeOnScreen()
    {
        float near = PingRules.PulseDiameter(1f, PingRules.PULSE_REFERENCE_DISTANCE);
        PingRules.PulseDiameter(1f, 1f).Should().Be(near, "up close it has its size in metres");
        PingRules.PulseDiameter(1f, PingRules.PULSE_REFERENCE_DISTANCE * 4f).Should().BeApproximately(near * 4f, 0.001f);
    }

    [TestMethod]
    public void SoundPlaysTowardThePing_CloseToTheListener()
    {
        PingRules.SoundDistanceFromListener(2f).Should().Be(2f, "a close ping sounds from where it is");
        PingRules.SoundDistanceFromListener(200f).Should().Be(PingRules.SOUND_DISTANCE, "a far one from its side, still heard");
    }

    [TestMethod]
    public void SoundIsSoft_SofterFarAway_LouderForDanger()
    {
        foreach (PingKind kind in new[] { PingKind.ComeHere, PingKind.Look, PingKind.Danger })
        {
            PingRules.SoundVolume(kind, 0f).Should().BeLessThanOrEqualTo(0.6f, "soft");
            PingRules.SoundVolume(kind, PingRules.SOUND_FAR_DISTANCE).Should().BeLessThan(PingRules.SoundVolume(kind, 0f));
            PingRules.SoundVolume(kind, PingRules.SOUND_FAR_DISTANCE * 2f).Should().Be(PingRules.SoundVolume(kind, PingRules.SOUND_FAR_DISTANCE));
        }
        PingRules.SoundVolume(PingKind.Danger, 50f).Should().BeGreaterThan(PingRules.SoundVolume(PingKind.Look, 50f));
    }
}
