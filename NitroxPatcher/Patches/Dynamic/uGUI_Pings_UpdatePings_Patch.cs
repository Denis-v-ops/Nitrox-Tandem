using System.Reflection;
using NitroxClient.GameLogic.PlayerLogic;
using UnityEngine;

namespace NitroxPatcher.Patches.Dynamic;

/// <summary>
///     Draws a downed partner's marker, and a downed player's view of their partners, at full strength (COOP_FEATURES_SPEC
///     D3, <see cref="PartnerMarkerEmphasis" />). <see cref="uGUI_Pings.UpdatePings" /> sets every marker's alpha, size and
///     text each frame, so this runs right after it.
/// </summary>
public sealed partial class uGUI_Pings_UpdatePings_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = Reflect.Method((uGUI_Pings t) => t.UpdatePings());

    public static void Postfix(uGUI_Pings __instance)
    {
        // Hidden while the PDA is open, sitting, in a cinematic (uGUI_Pings.IsVisibleNow): UpdatePings returned early
        if (__instance.visible && PartnerMarkerEmphasis.Count > 0)
        {
            PartnerMarkerEmphasis.Apply(__instance.pings, Time.unscaledTime);
        }
    }
}
