using System;
using Nitrox.Model.Subnautica.DataStructures.GameLogic;

namespace NitroxClient.GameLogic;

/// <summary>
///     The rules of the context pings (COOP_FEATURES_SPEC F2) as pure functions. <see cref="PingTarget" /> reads the facts
///     from the game.
/// </summary>
internal static class PingRules
{
    /// <summary>When the sender or the receiver is in interference, a ping only shows within this distance of the sender.</summary>
    public const float INTERFERENCE_RANGE = 50f;

    /// <summary>A "come here" ping is done when the partner is this close to it.</summary>
    public const float ARRIVAL_DISTANCE = 4f;

    /// <summary>The ring's diameter, in metres, at the start and at the end of one pulse, seen from up to <see cref="PULSE_REFERENCE_DISTANCE" />.</summary>
    public const float PULSE_START_DIAMETER = 0.4f;
    public const float PULSE_END_DIAMETER = 2.5f;

    /// <summary>Beyond this distance from the camera the ring grows with the distance, so it keeps its size on screen.</summary>
    public const float PULSE_REFERENCE_DISTANCE = 25f;

    /// <summary>Closer to the camera than this (a ping on the player's own body), a ping shows no ring and no light.</summary>
    public const float PULSE_MIN_CAMERA_DISTANCE = 2.5f;

    /// <summary>The ping sound plays this far from the listener toward the ping: heard at any range, from the ping's side.</summary>
    public const float SOUND_DISTANCE = 4f;

    /// <summary>The distance at which the ping sound is softest (the ping's reach).</summary>
    public const float SOUND_FAR_DISTANCE = 250f;

    /// <summary>
    ///     A live aggressive creature is a danger; something to pick up, break or drill is worth a look, and so is a
    ///     partner (MULTINAUGHTICA_SPEC M9; "come here" at them would end at once, they are already there); anything else
    ///     (ground, a wall, a peaceful creature) means "come here".
    /// </summary>
    public static PingKind SelectKind(bool isAggressiveCreature, bool isLoot, bool isPartner = false)
    {
        if (isPartner)
        {
            return PingKind.Look;
        }
        if (isAggressiveCreature)
        {
            return PingKind.Danger;
        }
        return isLoot ? PingKind.Look : PingKind.ComeHere;
    }

    /// <summary>
    ///     A creature is aggressive while it lives and either hunts what the player is to it (an
    ///     <c>AggressiveWhenSeeTarget</c> aimed at the player's eco target type, or <c>AggressiveWhenSeePlayer</c>), attacks
    ///     piloted vehicles, or is a crashfish (which explodes at the player without either).
    /// </summary>
    public static bool IsAggressive(bool isAlive, bool huntsPlayer, bool attacksPilotedVehicles, bool isCrashfish)
    {
        return isAlive && (huntsPlayer || attacksPilotedVehicles || isCrashfish);
    }

    /// <summary>Seconds a ping lasts. A "come here" ping also ends when the partner arrives (<see cref="ARRIVAL_DISTANCE" />).</summary>
    public static float Lifetime(PingKind kind)
    {
        return kind switch
        {
            PingKind.Danger => 15f,
            PingKind.Look => 10f,
            _ => 30f
        };
    }

    /// <summary>
    ///     The price of a ping (COOP_FEATURES_SPEC §2.2): pings travel like the partner signal. When the sender or the
    ///     receiver is in interference, the receiver only shows a ping while within <see cref="INTERFERENCE_RANGE" /> of
    ///     the sender.
    /// </summary>
    public static bool ShowsForReceiver(bool receiverInterfered, bool senderInterfered, float distanceToSender)
    {
        return !(receiverInterfered || senderInterfered) || distanceToSender <= INTERFERENCE_RANGE;
    }

    /// <summary>Seconds between two pulses of the ring and the light: quick for danger, slow for a place.</summary>
    public static float PulsePeriod(PingKind kind)
    {
        return kind switch
        {
            PingKind.Danger => 0.8f,
            PingKind.Look => 1.4f,
            _ => 2f
        };
    }

    /// <summary>How far through its current pulse (0 to 1) a ping is, <paramref name="age" /> seconds after it appeared.</summary>
    public static float PulsePhase(float age, float period)
    {
        if (age <= 0f || period <= 0f)
        {
            return 0f;
        }
        return age % period / period;
    }

    /// <summary>
    ///     The ring's diameter in metres: it grows fast, then slows (ease out). From beyond
    ///     <see cref="PULSE_REFERENCE_DISTANCE" /> it is scaled with the distance, so a far ping is still seen.
    /// </summary>
    public static float PulseDiameter(float phase, float cameraDistance)
    {
        float eased = 1f - (1f - phase) * (1f - phase);
        float diameter = PULSE_START_DIAMETER + (PULSE_END_DIAMETER - PULSE_START_DIAMETER) * eased;
        return diameter * Math.Max(1f, cameraDistance / PULSE_REFERENCE_DISTANCE);
    }

    /// <summary>The ring's and the light's strength (0 to 1): full as a pulse starts, gone as it ends.</summary>
    public static float PulseStrength(float phase)
    {
        return 1f - phase;
    }

    /// <summary>How far from the listener the ping sound plays: at the ping when it is close, else <see cref="SOUND_DISTANCE" /> toward it.</summary>
    public static float SoundDistanceFromListener(float distanceToPing)
    {
        return Math.Min(distanceToPing, SOUND_DISTANCE);
    }

    /// <summary>The ping sound's volume: soft, softer for a far ping, a little louder for danger.</summary>
    public static float SoundVolume(PingKind kind, float distanceToPing)
    {
        float near = kind == PingKind.Danger ? 0.6f : 0.45f;
        float far = near * 0.5f;
        float t = Math.Max(0f, Math.Min(1f, distanceToPing / SOUND_FAR_DISTANCE));
        return near + (far - near) * t;
    }
}
