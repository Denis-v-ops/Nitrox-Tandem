using System.Collections.Generic;
using System.Linq;
using Nitrox.Model.DataStructures;
using Nitrox.Model.DataStructures.Unity;
using Nitrox.Model.Subnautica.DataStructures.GameLogic;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities;
using Nitrox.Model.Subnautica.Packets;
using Nitrox.Server.Subnautica.Models.GameLogic.Entities;
using Nitrox.Server.Subnautica.Models.Packets.Core;

namespace Nitrox.Server.Subnautica.Models.GameLogic;

/// <summary>
///     Cyclops alerts outside (COOP_FEATURES_SPEC T6): a Cyclops' critical warnings reach its crew who are outside it.
///     <list type="bullet">
///         <item>
///             The crew of a Cyclops are the players who last stood in it (<see cref="Player.LastCyclopsId" />, kept
///             here from <see cref="SubRootChanged" /> and saved): leaving it for the water, a vehicle or a base keeps
///             them crew, standing in another Cyclops moves them over.
///         </item>
///         <item>
///             Only the game holding the sub's lock applies damage to it and starts its fires, so that game sends
///             <see cref="CyclopsAlert" />. The server takes it only from the lock holder, at most once per sub and kind
///             in <see cref="COOLDOWN_MS" /> (abandon ship always), and sends it to every online crew member who isn't
///             in the sub and is within <see cref="SubnauticaServerOptions.CyclopsAlertRange" /> of it by the server's
///             positions, the sender included. Players aboard hear the game's own line.
///         </item>
///     </list>
/// </summary>
internal sealed class CyclopsAlertService(IPacketSender packetSender, PlayerManager playerManager, EntityRegistry entityRegistry, SimulationOwnershipData simulationOwnershipData,
                                          IOptions<SubnauticaServerOptions> options, ILogger<CyclopsAlertService> logger)
{
    public const string CYCLOPS_TECH_TYPE = "Cyclops";

    /// <summary>
    ///     A sub's warning of one kind goes out at most this often. The receiving games also keep the game's own interval of
    ///     each voice line (<c>VoiceNotification.minInterval</c>); this one spares the packets of a long creature attack
    ///     (one per bite). The game spaces its voice lines 5 s apart (<c>VoiceNotificationManager.voSpacing</c>).
    /// </summary>
    public const int COOLDOWN_MS = 5000;

    private readonly IPacketSender packetSender = packetSender;
    private readonly PlayerManager playerManager = playerManager;
    private readonly EntityRegistry entityRegistry = entityRegistry;
    private readonly SimulationOwnershipData simulationOwnershipData = simulationOwnershipData;
    private readonly IOptions<SubnauticaServerOptions> options = options;
    private readonly ILogger<CyclopsAlertService> logger = logger;
    private readonly Lock gate = new();
    private readonly Dictionary<(NitroxId CyclopsId, CyclopsAlertKind Kind), long> lastSent = [];

    public enum AlertResult
    {
        Sent,
        Disabled,
        NotACyclops,
        NotTheLockHolder,
        TooSoon
    }

    /// <summary>
    ///     Milliseconds of a steady clock; tests replace it.
    /// </summary>
    internal Func<long> TickCount { get; set; } = () => Environment.TickCount64;

    /// <summary>
    ///     The player's sub changed from <paramref name="previous" /> to <paramref name="current" />: standing in a Cyclops
    ///     makes them its crew. Leaving one also counts, for a player who was in it before the server knew this (a save
    ///     from before T6 that put them aboard).
    /// </summary>
    public void OnSubRootChanged(Player player, Optional<NitroxId> previous, Optional<NitroxId> current)
    {
        if (current.HasValue && IsCyclops(current.Value, out _))
        {
            player.LastCyclopsId = current.Value;
        }
        else if (previous.HasValue && IsCyclops(previous.Value, out _))
        {
            player.LastCyclopsId = previous.Value;
        }
    }

    public async Task<AlertResult> RelayAsync(Player sender, CyclopsAlert alert)
    {
        AlertResult result = Check(sender, alert, out VehicleEntity? cyclops);
        if (result != AlertResult.Sent)
        {
            logger.ZLogDebug($"Cyclops alert {alert.Kind} of {alert.CyclopsId} from {sender.Name} not sent: {result}");
            return result;
        }

        List<Player> crewOutside = GetCrewOutside(alert.CyclopsId, cyclops!.Transform.Position);
        logger.ZLogDebug($"Cyclops alert {alert.Kind} of {alert.CyclopsId} from {sender.Name} goes to {crewOutside.Count} player(s) outside: {string.Join(", ", crewOutside.Select(p => p.Name))}");
        foreach (Player player in crewOutside)
        {
            await packetSender.SendPacketAsync(alert, player.SessionId);
        }
        return result;
    }

    /// <summary>
    ///     Online players whose last Cyclops is <paramref name="cyclopsId" />, who aren't in it and are within range of
    ///     <paramref name="cyclopsPosition" />.
    /// </summary>
    public List<Player> GetCrewOutside(NitroxId cyclopsId, NitroxVector3 cyclopsPosition)
    {
        float range = options.Value.CyclopsAlertRange;
        return playerManager.GetConnectedPlayers()
                            .Where(player => cyclopsId.Equals(player.LastCyclopsId) &&
                                             !(player.SubRootId.HasValue && cyclopsId.Equals(player.SubRootId.Value)) &&
                                             NitroxVector3.Distance(player.Position, cyclopsPosition) <= range)
                            .ToList();
    }

    private AlertResult Check(Player sender, CyclopsAlert alert, out VehicleEntity? cyclops)
    {
        cyclops = null;
        if (options.Value.CyclopsAlertRange <= 0)
        {
            return AlertResult.Disabled;
        }
        if (!IsCyclops(alert.CyclopsId, out cyclops))
        {
            return AlertResult.NotACyclops;
        }
        // Only the lock holder's game applies the sub's damage and starts its fires: an alert from another game would be a
        // second copy (or one that never happened)
        if (simulationOwnershipData.GetPlayerForLock(alert.CyclopsId) != sender)
        {
            return AlertResult.NotTheLockHolder;
        }
        if (alert.Kind == CyclopsAlertKind.AbandonShip)
        {
            return AlertResult.Sent;
        }
        long now = TickCount();
        lock (gate)
        {
            if (lastSent.TryGetValue((alert.CyclopsId, alert.Kind), out long last) && now - last < COOLDOWN_MS)
            {
                return AlertResult.TooSoon;
            }
            lastSent[(alert.CyclopsId, alert.Kind)] = now;
        }
        return AlertResult.Sent;
    }

    private bool IsCyclops(NitroxId id, out VehicleEntity? cyclops)
    {
        if (entityRegistry.TryGetEntityById(id, out VehicleEntity vehicle) && vehicle.TechType.Name == CYCLOPS_TECH_TYPE)
        {
            cyclops = vehicle;
            return true;
        }
        cyclops = null;
        return false;
    }
}
