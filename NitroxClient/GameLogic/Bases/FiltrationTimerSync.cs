using System.Collections.Generic;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;
using NitroxClient.MonoBehaviours;
using UnityEngine;

namespace NitroxClient.GameLogic.Bases;

/// <summary>
///     Keeps the timers of water filtration machines the same in every game and on the server (FIX_SPEC S22). Before, the
///     server never heard of them, so a restart or both players rejoining started the water (840 s) and salt (420 s) over.
/// </summary>
/// <remarks>
///     Every game keeps running its own timers (<c>FiltrationMachine.UpdateFiltering</c>); only the game holding the base's
///     lock makes the items (<see cref="BaseModuleSimulation" />, FIX_SPEC S7) and sends its timers, and the other games
///     overwrite theirs with them. It sends at once when a timer starts, stops or starts over (an item was made, one was
///     taken out), otherwise when they changed and the last send is <see cref="BasePowerSync.MIN_INTERVAL_SECONDS" /> old,
///     like base power. The server keeps only the lock holder's timers (<c>EntityMetadataUpdateProcessor</c>).
/// </remarks>
public class FiltrationTimerSync
{
    private readonly BaseModuleSimulation baseModuleSimulation;
    private readonly Entities entities;
    private readonly Dictionary<NitroxId, Sent> lastSentById = [];

    public FiltrationTimerSync(BaseModuleSimulation baseModuleSimulation, Entities entities)
    {
        this.baseModuleSimulation = baseModuleSimulation;
        this.entities = entities;
    }

    /// <summary>
    ///     Called after every <c>FiltrationMachine.UpdateFiltering</c> (once a second, game 83031).
    /// </summary>
    public void Tick(FiltrationMachine machine)
    {
        if (!machine.TryGetNitroxId(out NitroxId id))
        {
            return;
        }
        if (!baseModuleSimulation.IsLocalProducer(machine))
        {
            // When this game gets the lock later, its first tick sends its timers
            lastSentById.Remove(id);
            return;
        }
        // The stored timers must be in place before this game's own are worth sending
        if (!Multiplayer.Main || !Multiplayer.Main.InitialSyncCompleted || (BuildingHandler.Main && BuildingHandler.Main.Resyncing))
        {
            return;
        }

        FiltrationMachineMetadata timers = new(machine.timeRemainingWater, machine.timeRemainingSalt);
        float now = Time.unscaledTime;
        if (lastSentById.TryGetValue(id, out Sent last) && !ShouldSend(last.Timers, timers, now - last.Time))
        {
            return;
        }
        lastSentById[id] = new Sent(timers, now);
        entities.BroadcastMetadataUpdate(id, timers);
    }

    public static bool ShouldSend(FiltrationMachineMetadata last, FiltrationMachineMetadata current, float secondsSinceLast)
    {
        if (StartedStoppedOrRestarted(last.TimeRemainingWater, current.TimeRemainingWater) || StartedStoppedOrRestarted(last.TimeRemainingSalt, current.TimeRemainingSalt))
        {
            return true;
        }
        bool changed = current.TimeRemainingWater != last.TimeRemainingWater || current.TimeRemainingSalt != last.TimeRemainingSalt;
        return changed && secondsSinceLast >= BasePowerSync.MIN_INTERVAL_SECONDS;
    }

    // The game counts a running timer down to 0, sets it to -1 and starts it over when there's room for another item
    private static bool StartedStoppedOrRestarted(float last, float current) => IsRunning(last) != IsRunning(current) || current > last;

    private static bool IsRunning(float timeRemaining) => timeRemaining > 0f;

    private readonly record struct Sent(FiltrationMachineMetadata Timers, float Time);
}
