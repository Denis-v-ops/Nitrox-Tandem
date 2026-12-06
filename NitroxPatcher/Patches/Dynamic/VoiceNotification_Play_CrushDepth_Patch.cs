using System.Reflection;
using NitroxClient.GameLogic;

namespace NitroxPatcher.Patches.Dynamic;

/// <summary>
///     FIX_SPEC S18: a vehicle's crush-depth alarm (<c>DepthAlarms.crushDepthNotification</c>, voice line and subtitle) is
///     for whoever is in that vehicle (<see cref="VehicleAudience" />). <c>DepthAlarms.Start</c> adds a condition that
///     plays it when the vehicle goes below its crush depth; it runs in every game that has the vehicle loaded, so the
///     partner got it too, wherever they were. Only that one voice line of each vehicle is gated here: the Cyclops' other
///     lines go through <c>VoiceNotificationManager</c>, which has its own audience.
/// </summary>
public sealed partial class VoiceNotification_Play_CrushDepth_Patch : NitroxPatch, IDynamicPatch
{
    public static readonly MethodInfo TARGET_METHOD = Reflect.Method((VoiceNotification t) => t.Play(default(object[])));

    public static bool Prefix(VoiceNotification __instance, ref bool __result)
    {
        // DepthAlarms sits on the vehicle's root next to its crushDepthNotification (Seamoth, Prawn and Cyclops prefabs, read in game)
        if (!__instance.TryGetComponent(out DepthAlarms depthAlarms) || depthAlarms.crushDepthNotification != __instance ||
            VehicleAudience.IsLocalPlayerAboard(depthAlarms))
        {
            return true;
        }

        __result = false;
        return false;
    }
}
