using System.Reflection;
using NitroxClient.GameLogic.Bases;

namespace NitroxPatcher.Patches.Dynamic;

/// <summary>
/// Sends a water filtration machine's timers from the game holding the base's lock (FIX_SPEC S22); see
/// <see cref="FiltrationTimerSync" /> for when.
/// </summary>
/// <remarks>
/// <c>FiltrationMachine.Start</c> (game 83031) runs <c>UpdateFiltering</c> once a second with <c>InvokeRepeating</c>.
/// </remarks>
public sealed partial class FiltrationMachine_UpdateFiltering_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = Reflect.Method((FiltrationMachine t) => t.UpdateFiltering());

    public static void Postfix(FiltrationMachine __instance)
    {
        Resolve<FiltrationTimerSync>().Tick(__instance);
    }
}
