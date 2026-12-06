using Nitrox.Model.Subnautica.DataStructures.GameLogic;

namespace NitroxClient.GameLogic;

/// <summary>
///     When the Cyclops' critical warnings go off in the game that holds its lock (COOP_FEATURES_SPEC T6), as the game
///     decides them for the players aboard.
/// </summary>
public static class CyclopsAlertRules
{
    /// <summary>
    ///     As game:SubFire.OnTakeDamage, whose <c>OnTakeCreatureDamage</c> message turns on the helm's creature warning (and
    ///     its voice line): normal or electrical damage that got through (not while the shield is up, which takes it all).
    /// </summary>
    public static bool IsCreatureAttack(DamageType type, float damage)
    {
        return damage > 0f && type is DamageType.Normal or DamageType.Electrical;
    }

    /// <summary>
    ///     The hull warning of a hit, as game:SubRoot.OnTakeDamage plays it: one else-if chain, so a hit gives at most one
    ///     (a hit from 60 % to 20 % only says "hull low", and one from 30 % to 0 only "hull critical").
    /// </summary>
    /// <param name="oldFraction">The hull's health fraction after the previous hit (<c>SubRoot.oldHPPercent</c>).</param>
    /// <param name="newFraction">The health fraction after this hit.</param>
    /// <param name="health">The health after this hit.</param>
    public static CyclopsAlertKind? HullAlert(float oldFraction, float newFraction, float health)
    {
        if (newFraction < 0.5f && oldFraction >= 0.5f)
        {
            return CyclopsAlertKind.HullLow;
        }
        if (newFraction < 0.25f && oldFraction >= 0.25f)
        {
            return CyclopsAlertKind.HullCritical;
        }
        if (health <= 0f)
        {
            return CyclopsAlertKind.AbandonShip;
        }
        return null;
    }

    /// <summary>
    ///     The sub's own voice line for an alert (prefab fields of <see cref="SubRoot" />).
    /// </summary>
    public static VoiceNotification GetNotification(SubRoot subRoot, CyclopsAlertKind kind)
    {
        return kind switch
        {
            CyclopsAlertKind.CreatureAttack => subRoot.creatureAttackNotification,
            CyclopsAlertKind.Fire => subRoot.fireNotification,
            CyclopsAlertKind.HullLow => subRoot.hullLowNotification,
            CyclopsAlertKind.HullCritical => subRoot.hullCriticalNotification,
            CyclopsAlertKind.AbandonShip => subRoot.abandonShipNotification,
            _ => null
        };
    }
}
