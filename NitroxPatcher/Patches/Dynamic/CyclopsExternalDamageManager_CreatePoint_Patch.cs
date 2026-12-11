using System;
using System.Collections.Generic;
using System.Reflection;
using Nitrox.Model.DataStructures;
using NitroxClient.GameLogic;

namespace NitroxPatcher.Patches.Dynamic;

public sealed partial class CyclopsExternalDamageManager_CreatePoint_Patch : NitroxPatch, IDynamicPatch
{
    public static readonly MethodInfo TARGET_METHOD = Reflect.Method((CyclopsExternalDamageManager t) => t.CreatePoint());

    public static bool Prefix(CyclopsExternalDamageManager __instance, out List<CyclopsDamagePoint> __state)
    {
        // Block from creating points if they aren't the owner of the sub
        bool hasLock = __instance.subRoot.TryGetNitroxId(out NitroxId id) && Resolve<SimulationOwnership>().HasAnyLockType(id);

        // Save the current damage state so we can find what changed in the postfix
        __state = [.. __instance.unusedDamagePoints];

        // The Cyclops' stored damage points spawn after the Cyclops, its health and its lock, maybe frames later: a point placed
        // in between (CyclopsExternalDamageManager.Start, UpdateOvershield) would be one too many once they're in. The
        // UpdateOvershield patch places a point that is still missing once spawning is over.
        return hasLock && !Resolve<Entities>().SpawningEntities;
    }

    public static void Postfix(CyclopsExternalDamageManager __instance, List<CyclopsDamagePoint> __state, bool __runOriginal)
    {
        if (__runOriginal)
        {
            foreach (CyclopsDamagePoint damagePoint in __state)
            {
                if (!__instance.unusedDamagePoints.Contains(damagePoint))
                {
                    int index = Array.IndexOf(__instance.damagePoints, damagePoint);
                    if (index != -1)
                    {
                        Resolve<Cyclops>().OnCreateDamagePoint(__instance.subRoot, damagePoint, index);
                        return;
                    }
                }
            }
        }
    }
}
