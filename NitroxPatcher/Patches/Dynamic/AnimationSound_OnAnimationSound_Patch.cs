using System.Reflection;
using NitroxClient.GameLogic;
using NitroxClient.GameLogic.FMOD;
using NitroxClient.GameLogic.PlayerLogic;

namespace NitroxPatcher.Patches.Dynamic;

/// <summary>
///     FIX_SPEC S19 (upstream #2549): a 2D sound that a vehicle's or a Cyclops' animation starts is for the people in it
///     (<see cref="VehicleAudience" />). The Cyclops' launch bay animator (<c>cyclops_launch_bay_launch_cin</c>) plays
///     <c>event:/sub/seamoth/dock</c> and <c>event:/sub/seamoth/undock</c>, both 2D, from animation events
///     (<c>AnimationSound.OnAnimationSound</c>). Nitrox replays a partner's docking on the bay in every game, so a player
///     anywhere heard it as if in the bay. 3D animation sounds (e.g. the Prawn's claw) stay positional for everyone, and
///     sounds of the partner's body animations aren't touched.
/// </summary>
public sealed partial class AnimationSound_OnAnimationSound_Patch : NitroxPatch, IDynamicPatch
{
    public static readonly MethodInfo TARGET_METHOD = Reflect.Method((AnimationSound t) => t.OnAnimationSound(default));

    public static bool Prefix(AnimationSound __instance, int soundNum)
    {
        if (soundNum < 0 || soundNum >= __instance.sounds.Length)
        {
            return true;
        }
        FMODAsset sound = __instance.sounds[soundNum];
        if (!sound || FMODEventDescriptions.Is3D(sound.path) != false)
        {
            return true;
        }
        if (__instance.GetComponentInParent<RemotePlayerIdentifier>())
        {
            return true;
        }
        // Vehicles and the Cyclops only, what was measured: a base's animations (moonpool, hatches) keep the game's behaviour
        SubRoot subRoot = __instance.GetComponentInParent<SubRoot>();
        if (!__instance.GetComponentInParent<Vehicle>() && !(subRoot && subRoot.isCyclops))
        {
            return true;
        }
        return VehicleAudience.IsLocalPlayerAboard(__instance);
    }
}
