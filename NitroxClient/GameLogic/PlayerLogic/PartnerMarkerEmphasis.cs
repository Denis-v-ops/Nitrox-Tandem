using System;
using System.Collections.Generic;

namespace NitroxClient.GameLogic.PlayerLogic;

/// <summary>
///     Draws a partner's marker at full strength while someone is down (COOP_FEATURES_SPEC D3, proposed 2026-12-11): the
///     game draws every marker at half alpha at most, shrinks it at the screen edge and shows its label and distance only
///     while you look straight at it. An emphasized marker gets full alpha, full size at the edge (where the game's arrow
///     points the way), its label and distance always, and a short pop with each distress pulse. Applied after
///     <c>uGUI_Pings.UpdatePings</c> each frame (<c>uGUI_Pings_UpdatePings_Patch</c>); <see cref="MonoBehaviours.PartnerSignal" />
///     says which markers.
/// </summary>
public static class PartnerMarkerEmphasis
{
    public const float ICON_ALPHA = 1f;
    public const float TEXT_ALPHA = 1f;

    /// <summary>
    ///     A pulse makes the marker this much bigger, shrinking back to normal over <see cref="POP_SECONDS" />.
    /// </summary>
    public const float POP_SCALE = 1.6f;

    public const float POP_SECONDS = 0.6f;

    /// <summary>
    ///     Emphasized markers by ping id, with the time (<c>Time.unscaledTime</c>) of their last pulse, or null.
    /// </summary>
    private static readonly Dictionary<string, float?> markers = [];

    public static int Count => markers.Count;

    public static bool IsEmphasized(string pingId) => markers.ContainsKey(pingId);

    public static void Set(string pingId, float? lastPulseTime) => markers[pingId] = lastPulseTime;

    public static void Clear(string pingId) => markers.Remove(pingId);

    /// <summary>
    ///     The marker's scale this long after its last pulse: <see cref="POP_SCALE" /> at the pulse, back to 1 after
    ///     <see cref="POP_SECONDS" />.
    /// </summary>
    public static float Scale(float? secondsSincePulse)
    {
        if (secondsSincePulse is not { } seconds || seconds < 0 || seconds >= POP_SECONDS)
        {
            return 1f;
        }
        return POP_SCALE + (1f - POP_SCALE) * (seconds / POP_SECONDS);
    }

    /// <summary>
    ///     After the game placed and faded the markers this frame. Only markers the game shows (beyond their
    ///     <c>minDist</c>) are touched.
    /// </summary>
    public static void Apply(IReadOnlyDictionary<string, uGUI_Ping> pings, float now)
    {
        foreach (KeyValuePair<string, float?> marker in markers)
        {
            if (!pings.TryGetValue(marker.Key, out uGUI_Ping ping) || !ping || !ping.gameObject.activeSelf)
            {
                continue;
            }
            ping.SetIconAlpha(ICON_ALPHA);
            ping.SetTextAlpha(TEXT_ALPHA);
            ping.SetScale(Scale(now - marker.Value));
        }
    }
}
