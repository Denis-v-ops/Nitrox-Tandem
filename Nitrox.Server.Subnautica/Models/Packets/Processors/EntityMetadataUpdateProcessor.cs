using System.Collections.Concurrent;
using System.Collections.Generic;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Subnautica.DataStructures.GameLogic;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Bases;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;
using Nitrox.Server.Subnautica.Models.GameLogic;
using Nitrox.Server.Subnautica.Models.GameLogic.Entities;
using Nitrox.Server.Subnautica.Models.Packets.Core;

namespace Nitrox.Server.Subnautica.Models.Packets.Processors;

internal sealed class EntityMetadataUpdateProcessor(PlayerManager playerManager, EntityRegistry entityRegistry, SimulationOwnershipData simulationOwnershipData, ILogger<EntityMetadataUpdateProcessor> logger)
    : IAuthPacketProcessor<EntityMetadataUpdate>
{
    private readonly PlayerManager playerManager = playerManager;
    private readonly EntityRegistry entityRegistry = entityRegistry;
    private readonly SimulationOwnershipData simulationOwnershipData = simulationOwnershipData;
    private readonly ILogger<EntityMetadataUpdateProcessor> logger = logger;
    private readonly ConcurrentDictionary<NitroxId, byte> playerEntitiesWithIgnoredMetadata = new();

    public async Task Process(AuthProcessorContext context, EntityMetadataUpdate packet)
    {
        if (!entityRegistry.TryGetEntityById(packet.Id, out Entity entity))
        {
            logger.ZLogError($"Entity metadata {packet.NewValue.GetType()} updated on an entity unknown to the server {packet.Id}");
            return;
        }

        EntityMetadata? previous = entity.Metadata;
        if (TryProcessMetadata(context.Sender, entity, packet.NewValue, out EntityMetadata stored, out EntityMetadata relayed))
        {
            // A rocket report is one player's whole view of the rocket: two players acting within one round trip each lack
            // the other's action, so it's merged into what the server has (MULTINAUGHTICA_SPEC M2). The games only ever add
            // stages and checks, so relaying the report as it is lets both converge.
            entity.Metadata = stored is RocketMetadata rocketMetadata ? RocketMetadata.Merge(entity.Metadata as RocketMetadata, rocketMetadata) : stored;
            // A creature's stored health (FIX_SPEC S23) shares its one metadata slot with the update: both are kept
            entity.Metadata = CreatureHealthMetadata.KeepHealth(previous, entity.Metadata);
            await SendUpdateToVisiblePlayersAsync(context, ReferenceEquals(relayed, packet.NewValue) ? packet : new EntityMetadataUpdate(packet.Id, relayed), entity);
        }
    }

    private async Task SendUpdateToVisiblePlayersAsync(AuthProcessorContext context, EntityMetadataUpdate packet, Entity entity)
    {
        foreach (Player player in playerManager.GetConnectedPlayers())
        {
            bool updateVisibleToPlayer = player.CanSee(entity);
            if (player != context.Sender && updateVisibleToPlayer)
            {
                await context.SendAsync(packet, player.SessionId);
            }
        }
    }

    /// <param name="stored">What the entity keeps (saved, sent to players who load it later).</param>
    /// <param name="relayed">What the other players get now.</param>
    private bool TryProcessMetadata(Player sendingPlayer, Entity entity, EntityMetadata metadata, out EntityMetadata stored, out EntityMetadata relayed)
    {
        stored = metadata;
        relayed = metadata;
        // A player's entity carries what they wear, which the other games need (COOP_FEATURES_SPEC T3). A game whose player
        // holds the transient lock on their own entity (the first to join takes it, AssignGlobalRootEntitiesAndGetData)
        // reads the player's GameObject generically after every health change (the LiveMixin patches) and sends the first
        // metadata it finds there: the oxygen. That repeats (every 10 s in a test run), so it's logged once per entity.
        if (entity is PlayerEntity && metadata is not PlayerMetadata)
        {
            if (playerEntitiesWithIgnoredMetadata.TryAdd(entity.Id, 0))
            {
                logger.ZLogDebug($"Ignoring {metadata.GetType().Name} from {sendingPlayer.Name} for player entity {entity.Id} (logged once)");
            }
            return false;
        }
        switch (metadata)
        {
            case PlayerMetadata playerMetadata:
                return ProcessPlayerMetadata(sendingPlayer, entity, playerMetadata);

            case PowerSourceMetadata:
                return IsPowerProducer(sendingPlayer, entity);

            // A filtration machine's timers (FIX_SPEC S22) run in every game; the producer is the one holding the base's lock,
            // as for its items (S7) and the base's power
            case FiltrationMachineMetadata filtrationMachineMetadata:
                stored = relayed = filtrationMachineMetadata.Capped();
                return IsPowerProducer(sendingPlayer, entity);

            case ThermalPlantMetadata thermalPlantMetadata:
                return ProcessThermalPlantMetadata(sendingPlayer, entity, thermalPlantMetadata, out stored, out relayed);

            case EscapePodMetadata escapePodMetadata:
                stored = relayed = MergeEscapePodMetadata(sendingPlayer, entity, escapePodMetadata);
                return true;

            // a radiation leak only gains health: a stale update (two players welding one leak) must not make it leak again
            // and reset its fix time (MULTINAUGHTICA_SPEC M2)
            case RadiationMetadata radiationMetadata:
                return entity.Metadata is not RadiationMetadata currentRadiation || RadiationMetadata.IsProgress(currentRadiation.Health, radiationMetadata.Health);

            // Same for a Cyclops breach: two welders must not push it backwards (FIX_SPEC S21)
            case CyclopsDamagePointMetadata damagePointMetadata:
                return entity.Metadata is not CyclopsDamagePointMetadata currentDamagePoint || CyclopsDamagePointMetadata.IsProgress(currentDamagePoint.Health, damagePointMetadata.Health);

            // A base's single metadata slot holds its flood levels (S5b). Builds before FIX_SPEC S20 sent the state of any door
            // built into the base there, which wiped them; doors in wrecks carry their own entity and keep their state.
            case BulkheadDoorMetadata when entity is BuildEntity:
                logger.ZLogDebug($"Ignoring a bulkhead door state from {sendingPlayer.Name} sent to base {entity.Id}");
                return false;

            // Only the server writes a creature's stored health, from its simulating player's reports (CreatureHealthChangedProcessor)
            case CreatureHealthMetadata:
                return false;

            // Allow metadata updates from any player by default
            default:
                return true;
        }
    }

    /// <summary>
    ///     Base power (COOP_FEATURES_SPEC B3) and filtration timers (FIX_SPEC S22) come from the game holding the lock on the
    ///     module's base, or on the module itself when it stands alone (client: <c>BasePowerSync.IsLocalProducer</c>,
    ///     <c>BaseModuleSimulation</c>). Every game simulates its own copy, so a value from another game would only be that
    ///     game's guess.
    /// </summary>
    private bool IsPowerProducer(Player sendingPlayer, Entity entity)
    {
        if (simulationOwnershipData.TryGetLock(entity.ParentId ?? entity.Id, out SimulationOwnershipData.PlayerLock playerLock) && playerLock.Player == sendingPlayer)
        {
            return true;
        }
        logger.ZLogDebug($"Ignoring the power or timers of {entity.Id} from {sendingPlayer.Name}, who doesn't hold the lock on {entity.ParentId ?? entity.Id}");
        return false;
    }

    /// <summary>
    ///     The temperature is a ratchet (see <c>ThermalPlant.QueryTemperature</c>'s <c>Mathf.Max</c>), and every client near
    ///     the plant reports the same rise: only a higher one is news. The power (B3, null in temperature-only updates) is
    ///     taken from the lock holder only and kept when an update has none.
    /// </summary>
    private bool ProcessThermalPlantMetadata(Player sendingPlayer, Entity entity, ThermalPlantMetadata metadata, out EntityMetadata stored, out EntityMetadata relayed)
    {
        ThermalPlantMetadata? current = entity.Metadata as ThermalPlantMetadata;
        bool temperatureRose = current == null || metadata.Temperature > current.Temperature;
        float? power = metadata.Power.HasValue && IsPowerProducer(sendingPlayer, entity) ? metadata.Power : null;
        float temperature = current == null ? metadata.Temperature : Math.Max(current.Temperature, metadata.Temperature);

        stored = new ThermalPlantMetadata(temperature, power ?? current?.Power);
        relayed = new ThermalPlantMetadata(temperature, power);
        return temperatureRose || power.HasValue;
    }

    /// <summary>
    ///     Each game reports only whether its own player has opened each hatch (upstream #2859, COOP_FEATURES_SPEC R1b): a
    ///     non-empty list means the sender did. The server adds the sender's name to the players kept so far, so a game can
    ///     neither mark nor clear anyone else, and a rejoin under a new session id keeps the flags.
    /// </summary>
    private static EscapePodMetadata MergeEscapePodMetadata(Player sendingPlayer, Entity entity, EscapePodMetadata incoming)
    {
        EscapePodMetadata? existing = entity.Metadata as EscapePodMetadata;
        return new EscapePodMetadata(incoming.PodRepaired, incoming.RadioRepaired,
                                     MergeHatchUse(existing?.PlayersWithBottomHatchUsed, incoming.PlayersWithBottomHatchUsed.Count > 0, sendingPlayer.Name),
                                     MergeHatchUse(existing?.PlayersWithTopHatchUsed, incoming.PlayersWithTopHatchUsed.Count > 0, sendingPlayer.Name));

        static List<string> MergeHatchUse(List<string>? usedBy, bool usedBySender, string sender)
        {
            List<string> merged = usedBy == null ? [] : [.. usedBy];
            if (usedBySender && !merged.Contains(sender))
            {
                merged.Add(sender);
            }
            return merged;
        }
    }

    private bool ProcessPlayerMetadata(Player sendingPlayer, Entity entity, PlayerMetadata metadata)
    {
        if (sendingPlayer.GameObjectId == entity.Id)
        {
            sendingPlayer.EquippedItems.Clear();
            foreach (PlayerMetadata.EquippedItem item in metadata.EquippedItems)
            {
                sendingPlayer.EquippedItems.Add(item.Slot, item.Id);
            }

            return true;
        }

        logger.ZLogWarningOnce($"Player {sendingPlayer.Name} tried updating metadata of another player's entity {entity.Id}");
        return false;
    }
}
