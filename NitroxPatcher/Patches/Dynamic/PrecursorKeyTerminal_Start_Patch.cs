using System.Reflection;

namespace NitroxPatcher.Patches.Dynamic;

/// <summary>
///     FIX_SPEC S24, ported from Nitrox-AI (fdf9162b): a door opened by a story goal tells its tablet terminals so
///     (<c>PrecursorGlobalKeyActivator.OnEnable</c> broadcasts <c>ToggleDoor</c>, which sets <c>PrecursorKeyTerminal.slotted</c>),
///     but in multiplayer the terminals are child entities of the door's root and spawn after it: they miss the message and
///     offer an empty slot after a join. A terminal whose door is already open here is slotted.
/// </summary>
/// <remarks>
///     Only this game's own door state counts (<c>PrecursorGlobalKeyActivator.isOpen</c>), so nothing opens for a partner
///     walking in; the terminals' other paths (and the G1 story gate) are untouched.
/// </remarks>
public sealed partial class PrecursorKeyTerminal_Start_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = Reflect.Method((PrecursorKeyTerminal t) => t.Start());

    public static void Postfix(PrecursorKeyTerminal __instance)
    {
        PrecursorGlobalKeyActivator activator = __instance.GetComponentInParent<PrecursorGlobalKeyActivator>();
        if (activator && activator.isOpen)
        {
            __instance.slotted = true;
        }
    }
}
