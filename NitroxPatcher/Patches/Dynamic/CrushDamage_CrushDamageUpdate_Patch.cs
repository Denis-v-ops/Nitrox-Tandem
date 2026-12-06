using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using NitroxClient.GameLogic;
using NitroxClient.GameLogic.FMOD;

namespace NitroxPatcher.Patches.Dynamic;

/// <summary>
///     FIX_SPEC S18: the creak of crush damage (<c>CrushDamage.soundOnDamage</c>, Seamoth and Prawn) is for whoever is in
///     that vehicle (<see cref="VehicleAudience" />). Every game runs <c>CrushDamageUpdate</c> for every loaded vehicle. The
///     damage is applied once, by the game that simulates the vehicle (<see cref="LiveMixin_TakeDamage_Patch" />), but each
///     game played the creak and relayed it to the others, so the pilot heard two per crush and the partner heard them
///     wherever they were. Now the creak plays only in the game of a player aboard, and isn't relayed. The damage is
///     unchanged, also for a vehicle nobody is in.
/// </summary>
public sealed partial class CrushDamage_CrushDamageUpdate_Patch : NitroxPatch, IDynamicPatch
{
    public static readonly MethodInfo TARGET_METHOD = Reflect.Method((CrushDamage t) => t.CrushDamageUpdate());

    /*
     * liveMixin.TakeDamage(damagePerCrush, transform.position, DamageType.Pressure);
     * if ((bool)soundOnDamage)
     * {
     *     soundOnDamage.Play();          <---- PlayForOccupants(soundOnDamage, this);
     * }
     */
    public static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
    {
        return new CodeMatcher(instructions).MatchStartForward(new CodeMatch(OpCodes.Callvirt, Reflect.Method((FMOD_CustomEmitter t) => t.Play())))
                                            .ThrowIfInvalid("FMOD_CustomEmitter.Play call not found in CrushDamage.CrushDamageUpdate")
                                            .InsertAndAdvance(new CodeInstruction(OpCodes.Ldarg_0))
                                            .Set(OpCodes.Call, Reflect.Method(() => PlayForOccupants(default, default)))
                                            .InstructionEnumeration();
    }

    public static void PlayForOccupants(FMOD_CustomEmitter sound, CrushDamage crushDamage)
    {
        if (!VehicleAudience.IsLocalPlayerAboard(crushDamage))
        {
            return;
        }

        // Each game with a player aboard plays its own creak (its own CrushDamageUpdate), so it isn't sent to the others
        using (FMODSystem.SuppressSendingSounds())
        {
            sound.Play();
        }
    }
}
