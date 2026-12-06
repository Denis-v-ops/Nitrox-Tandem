namespace Nitrox.Model.Subnautica.DataStructures.GameLogic;

/// <summary>
///     The Cyclops' critical warnings that reach its crew outside (COOP_FEATURES_SPEC T6). Each is one of the sub's own
///     voice lines (<c>SubRoot</c>'s <c>VoiceNotification</c> fields); the receiving game plays it with the sub's name.
/// </summary>
public enum CyclopsAlertKind : byte
{
    /// <summary>"Creature attack": the sub took normal or electrical damage (as the helm's creature warning).</summary>
    CreatureAttack,

    /// <summary>"Fire detected": a fire broke out aboard.</summary>
    Fire,

    /// <summary>"Hull integrity low": the hull fell below 50 %.</summary>
    HullLow,

    /// <summary>"Hull integrity critical": the hull fell below 25 %.</summary>
    HullCritical,

    /// <summary>"Abandon ship": the hull is gone, the sub explodes in 18 s.</summary>
    AbandonShip
}
