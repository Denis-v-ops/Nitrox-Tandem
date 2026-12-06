using Nitrox.Model.Subnautica.DataStructures.GameLogic;
using NitroxClient.GameLogic;

namespace Nitrox.Test.Client.GameLogic;

/// <summary>
///     COOP_FEATURES_SPEC T6: which hits on a Cyclops raise which critical warning in the lock holder's game, the same as
///     the game decides it for the players aboard (L1).
/// </summary>
[TestClass]
public class CyclopsAlertRulesTest
{
    private const float MAX_HEALTH = 1500f;

    private static CyclopsAlertKind? Hull(float oldFraction, float newFraction) => CyclopsAlertRules.HullAlert(oldFraction, newFraction, newFraction * MAX_HEALTH);

    [TestMethod]
    public void CreatureAttack_IsNormalOrElectricalDamageThatGotThrough()
    {
        CyclopsAlertRules.IsCreatureAttack(DamageType.Normal, 20).Should().BeTrue("a bite");
        CyclopsAlertRules.IsCreatureAttack(DamageType.Electrical, 20).Should().BeTrue("an ampeel's shock: game:SubFire.OnTakeDamage counts it too");
        CyclopsAlertRules.IsCreatureAttack(DamageType.Normal, 0).Should().BeFalse("the shield took it all");
        CyclopsAlertRules.IsCreatureAttack(DamageType.Normal, -20).Should().BeFalse("a health sync from the lock holder (LiveMixinManager.SyncRemoteHealth)");
        foreach (DamageType type in new[] { DamageType.Collide, DamageType.Fire, DamageType.Pressure, DamageType.Heat, DamageType.Explosive })
        {
            CyclopsAlertRules.IsCreatureAttack(type, 20).Should().BeFalse($"{type} damage isn't a creature attack for the helm");
        }
    }

    [TestMethod]
    public void HullWarnings_AtTheGamesThresholds()
    {
        Hull(0.9f, 0.6f).Should().BeNull("above 50 % the hull says nothing (the 80 % reminder is the helm's own)");
        Hull(0.55f, 0.49f).Should().Be(CyclopsAlertKind.HullLow);
        Hull(0.49f, 0.4f).Should().BeNull("already below 50 %");
        Hull(0.3f, 0.24f).Should().Be(CyclopsAlertKind.HullCritical);
        Hull(0.24f, 0.1f).Should().BeNull("already below 25 %");
        Hull(0.1f, 0f).Should().Be(CyclopsAlertKind.AbandonShip);
    }

    [TestMethod]
    public void OneHitGivesOneHullWarning_TheFirstOfTheGamesChain()
    {
        Hull(0.6f, 0.2f).Should().Be(CyclopsAlertKind.HullLow, "game:SubRoot.OnTakeDamage is an else-if chain");
        Hull(0.3f, 0f).Should().Be(CyclopsAlertKind.HullCritical, "the game says only \"hull critical\" for a hit from above 25 % to 0");
        Hull(1f, 0f).Should().Be(CyclopsAlertKind.HullLow);
    }
}
