using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;
using NitroxClient.GameLogic.Spawning.Metadata.Processor.Abstract;
using UnityEngine;

namespace NitroxClient.GameLogic.Spawning.Metadata.Processor;

/// <summary>
///     The timers sent by the game holding the base's lock (<see cref="NitroxClient.GameLogic.Bases.FiltrationTimerSync" />),
///     or the stored ones when the machine spawns. Replaces this game's own.
/// </summary>
/// <remarks>
///     On spawn this runs before <c>FiltrationMachine.DelayedStart</c> (0.5 s after its <c>Start</c> has loaded the
///     prefabs), whose <c>TryFilterWater</c>/<c>TryFilterSalt</c> only start a timer that isn't running (game 83031).
/// </remarks>
public class FiltrationMachineMetadataProcessor : EntityMetadataProcessor<FiltrationMachineMetadata>
{
    public override void ProcessMetadata(GameObject gameObject, FiltrationMachineMetadata metadata)
    {
        if (!gameObject.TryGetComponent(out FiltrationMachine machine))
        {
            Log.Error($"[{nameof(FiltrationMachineMetadataProcessor)}] Could not find a FiltrationMachine on {gameObject.name}");
            return;
        }

        machine.timeRemainingWater = metadata.TimeRemainingWater;
        machine.timeRemainingSalt = metadata.TimeRemainingSalt;
        // The model shows whether it works (BaseFiltrationMachineGeometry)
        BaseFiltrationMachineGeometry model = machine.GetModel();
        if (model)
        {
            model.SetDirty();
        }
    }
}
