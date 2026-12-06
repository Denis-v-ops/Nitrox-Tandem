using System.Reflection;
using NitroxClient.Communication.Packets.Processors;
using NitroxClient.GameLogic;
using Nitrox.Model.DataStructures;

namespace NitroxPatcher.Patches.Dynamic;

/// <summary>
/// Hook onto <see cref="SubRoot.OnTakeDamage(DamageInfo)"/>. It'd be nice if this were the only hook needed, but both damage points and fires are created in a separate
/// class that doesn't necessarily finish running after OnTakeDamage finishes. Since that's the case, this is used only to stop phantom damage alerts that the owner didn't register
/// </summary>
internal sealed partial class SubRoot_OnTakeDamage_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = Reflect.Method((SubRoot t) => t.OnTakeDamage(default));

    public static bool Prefix(SubRoot __instance, DamageInfo damageInfo, out float __state)
    {
        // The hull fraction the game compares this hit with (COOP_FEATURES_SPEC T6)
        __state = __instance.oldHPPercent;

        // This is a whitelisted type of damage from CyclopsDestroyedProcessor
        if (damageInfo.type == EntityDestroyedProcessor.DAMAGE_TYPE_RUN_ORIGINAL)
        {
            return true;
        }

        if (!__instance.TryGetNitroxId(out NitroxId id))
        {
            Log.Error($"[SubRoot_OnTakeDamage_Patch.Prefix()] Couldn't find an id on {__instance.gameObject.GetFullHierarchyPath()}");
            return true;
        }

        return Resolve<SimulationOwnership>().HasAnyLockType(id);
    }

    /// <summary>
    /// COOP_FEATURES_SPEC T6: the hit's creature and hull warnings also go to the sub's crew outside it (only the lock
    /// holder's game sends them, <see cref="CyclopsAlerts" /> checks the lock). Not for the replay of a destruction that
    /// happened in another game (<see cref="EntityDestroyedProcessor" />, health already 0): its abandon ship went out when
    /// the hull gave out there, and this game may hold the lock by now.
    /// </summary>
    public static void Postfix(SubRoot __instance, DamageInfo damageInfo, float __state, bool __runOriginal)
    {
        if (__runOriginal && damageInfo.type != EntityDestroyedProcessor.DAMAGE_TYPE_RUN_ORIGINAL)
        {
            Resolve<CyclopsAlerts>().OnSubDamaged(__instance, damageInfo, __state);
        }
    }
}
