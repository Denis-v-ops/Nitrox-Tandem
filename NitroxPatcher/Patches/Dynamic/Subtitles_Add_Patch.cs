#if DEBUG
using System.Reflection;
using NitroxClient.Debuggers.Bridge;

namespace NitroxPatcher.Patches.Dynamic;

/// <summary>
///     Dev bridge <c>sounds</c> (<see cref="BridgeSounds" />): records the subtitle lines added by key (voice notifications
///     such as a vehicle's alarms call <c>Subtitles.Add</c>), with source <c>Subtitles.Add</c> and the language key as path.
/// </summary>
public sealed partial class Subtitles_Add_Patch : NitroxPatch, IDynamicPatch
{
    public static readonly MethodInfo TARGET_METHOD = Reflect.Method(() => Subtitles.Add(default, default));

    public static void Postfix(string key)
    {
        BridgeSounds.Record("Subtitles.Add", key, Player.main ? Player.main.transform.position : (UnityEngine.Vector3?)null);
    }
}
#endif
