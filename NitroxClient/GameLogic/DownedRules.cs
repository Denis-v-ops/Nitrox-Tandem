using System;
using System.Collections.Generic;

namespace NitroxClient.GameLogic;

/// <summary>
///     What the local player's game knows when a kill reaches the player (COOP_FEATURES_SPEC T1). Plain values, so the
///     decision stays testable without the game.
/// </summary>
/// <param name="FeatureOn">The server's <c>RescueWindowSeconds</c> is above 0.</param>
/// <param name="AlreadyDowned">The player is down (or waiting for the server's answer to going down).</param>
/// <param name="OxygenAvailable">The player's oxygen (<c>Player.GetOxygenAvailable</c>).</param>
/// <param name="SubDestroyed">The player's sub is being destroyed (the Cyclops explosion kills everyone aboard).</param>
public readonly record struct DownedKillContext(bool FeatureOn, bool AlreadyDowned, float OxygenAvailable, bool SubDestroyed, DamageType DamageType);

/// <summary>
///     A partner as a downed player's countdown sees them: how far away, and whether they are down too.
/// </summary>
public readonly record struct PartnerDistance(string Name, float Distance, bool Downed);

/// <summary>
///     The rescue window's rules on the game side (COOP_FEATURES_SPEC T1). The window's length is the server's
///     (<c>RescueService</c>); the game only decides which kills go through at once.
/// </summary>
public static class DownedRules
{
    /// <summary>
    ///     Hold time for a revive by hand.
    /// </summary>
    public const float HAND_REVIVE_SECONDS = 6f;

    /// <summary>
    ///     Hold time for a revive when the rescuer carries a first aid kit.
    /// </summary>
    public const float KIT_REVIVE_SECONDS = 2f;

    /// <summary>
    ///     A player who went down and hears nothing from the server for this long dies (the server would have answered
    ///     within a frame or two).
    /// </summary>
    public const float NO_ANSWER_SECONDS = 10f;

    /// <summary>
    ///     A downed player still down this long after their window should have ended dies, in case the server's expiry got
    ///     lost.
    /// </summary>
    public const float EXPIRY_GRACE_SECONDS = 10f;

    /// <summary>
    ///     Less oxygen than this (one second of air in the shallows) counts as out of air: the game starts suffocating at
    ///     exactly 0 (<c>Player.SuffocationUpdate</c>), so a player this low would drown in the window anyway.
    /// </summary>
    public const float OUT_OF_AIR = 1f;

    /// <summary>
    ///     True if this kill puts the player down instead of killing them. Kills go through when the feature is off, the
    ///     player is already down (drowning, the timer, lava while down), out of air, in a sub that is being destroyed, or
    ///     burnt by lava or heat (<see cref="DamageType.Heat" />, what <c>TemperatureDamage</c> deals).
    /// </summary>
    public static bool GoesDown(in DownedKillContext context)
    {
        if (!context.FeatureOn || context.AlreadyDowned || context.SubDestroyed)
        {
            return false;
        }
        if (context.OxygenAvailable < OUT_OF_AIR)
        {
            return false;
        }
        return context.DamageType != DamageType.Heat;
    }

    /// <summary>
    ///     Seconds until the player's air runs out, or <c>PlayerDowned.NO_AIR_LIMIT</c> (-1) where they don't lose air. The
    ///     game takes <c>breathPeriod * n</c> every <c>breathPeriod</c> seconds (<c>Player.GetOxygenPerBreath</c>), so the
    ///     player loses <c>n</c> per second: 1, 1.5 at the unsafe depth class (2), 2 at the crush depth class (3), and 1 at
    ///     any depth with a rebreather.
    /// </summary>
    /// <param name="oxygen"><c>Player.GetOxygenAvailable</c>.</param>
    /// <param name="losesAir">Underwater and not breathing (<c>!Player.CanBreathe()</c>) in a game mode that needs oxygen.</param>
    /// <param name="depthClass"><c>(int)Player.GetDepthClass()</c>.</param>
    /// <param name="hasRebreather">A rebreather is equipped.</param>
    public static float AirSeconds(float oxygen, bool losesAir, int depthClass, bool hasRebreather)
    {
        if (!losesAir)
        {
            return -1;
        }
        float perSecond = hasRebreather ? 1f : depthClass switch
        {
            2 => 1.5f,
            3 => 2f,
            _ => 1f
        };
        return Math.Max(0, oxygen) / perSecond;
    }

    /// <summary>
    ///     Seconds left until a downed player dies unless revived: the window, or their air if it runs out first.
    /// </summary>
    /// <param name="airSeconds">Seconds of air left, or a negative value for no air limit.</param>
    public static float DeadlineSeconds(float windowSeconds, float airSeconds) => airSeconds < 0 ? windowSeconds : Math.Min(windowSeconds, airSeconds);

    /// <summary>
    ///     The hold a revive needs.
    /// </summary>
    public static float ReviveSeconds(bool withKit) => withKit ? KIT_REVIVE_SECONDS : HAND_REVIVE_SECONDS;

    /// <summary>
    ///     The partner a downed player waits for, named in their countdown: the nearest one who is up, or null if nobody is.
    /// </summary>
    public static PartnerDistance? NearestHelper(IEnumerable<PartnerDistance> partners)
    {
        PartnerDistance? nearest = null;
        foreach (PartnerDistance partner in partners)
        {
            if (!partner.Downed && (nearest is not { } best || partner.Distance < best.Distance))
            {
                nearest = partner;
            }
        }
        return nearest;
    }

    /// <summary>
    ///     A distance in whole metres, for the texts.
    /// </summary>
    public static int Meters(float distance) => Math.Max(0, (int)Math.Round(distance));
}
