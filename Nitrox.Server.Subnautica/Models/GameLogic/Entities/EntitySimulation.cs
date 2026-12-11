using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using Nitrox.Model.Core;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Subnautica.DataStructures.GameLogic;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;
using Nitrox.Server.Subnautica.Models.AppEvents;
using Nitrox.Server.Subnautica.Models.Packets.Core;

namespace Nitrox.Server.Subnautica.Models.GameLogic.Entities;

internal sealed class EntitySimulation : ISessionCleaner
{
    private const SimulationLockType DEFAULT_ENTITY_SIMULATION_LOCKTYPE = SimulationLockType.TRANSIENT;
    private readonly EntityRegistry entityRegistry;
    private readonly ILogger<EntitySimulation> logger;

    private readonly IPacketSender packetSender;
    private readonly PlayerManager playerManager;
    private readonly SimulationOwnershipData simulationOwnershipData;
    private readonly WorldEntityManager worldEntityManager;

    public EntitySimulation(IPacketSender packetSender, EntityRegistry entityRegistry, WorldEntityManager worldEntityManager, SimulationOwnershipData simulationOwnershipData, PlayerManager playerManager, ILogger<EntitySimulation> logger)
    {
        this.packetSender = packetSender;
        this.entityRegistry = entityRegistry;
        this.worldEntityManager = worldEntityManager;
        this.simulationOwnershipData = simulationOwnershipData;
        this.playerManager = playerManager;
        this.logger = logger;
    }

    public IEnumerable<SimulatedEntity> GetSimulationChangesForCell(Player player, AbsoluteEntityCell cell)
    {
        foreach (WorldEntity entity in GetPlayerSimulatedEntities(player, cell))
        {
            bool doesEntityMove = ShouldSimulateEntityMovement(entity);
            yield return new SimulatedEntity(entity.Id, player.SessionId, doesEntityMove, DEFAULT_ENTITY_SIMULATION_LOCKTYPE);
        }
    }

    public void FillWithRemovedCells(Player player, AbsoluteEntityCell removedCell, List<SimulatedEntity> ownershipChanges)
    {
        AssignEntitiesToOtherPlayers(player.SessionId, GetEntitiesToRevoke(player, removedCell), ownershipChanges);
        return;

        IEnumerable<WorldEntity> GetEntitiesOfCell(AbsoluteEntityCell cell)
        {
            foreach (WorldEntity entity in worldEntityManager.GetEntities(cell))
            {
                yield return entity;
                foreach (WorldEntity child in GetSimulatableChildren(entity))
                {
                    yield return child;
                }
            }
        }

        IEnumerable<WorldEntity> GetEntitiesToRevoke(Player simulatingPlayer, AbsoluteEntityCell cell)
        {
            foreach (WorldEntity entity in GetEntitiesOfCell(cell))
            {
                if (player.CanSee(entity) || FollowsItsHolder(entity))
                {
                    continue;
                }
                if (!simulationOwnershipData.RevokeIfOwner(entity.Id, simulatingPlayer))
                {
                    continue;
                }

                yield return entity;
            }
        }
    }

    /// <summary>
    ///     COOP_FEATURES_SPEC P1: a cuddlefish that follows a player stays with the player whose game simulates it (who played
    ///     with it last) when it drops out of their loaded cells, e.g. behind a fast vehicle. Their game keeps it loaded and
    ///     warps it back to them (<c>CuteFish.WarpToPlayer</c>); otherwise the partner, or nobody, would take it over and it
    ///     would follow the wrong player or stay behind. A cuddlefish told to stay is an ordinary creature of its cell.
    /// </summary>
    private static bool FollowsItsHolder(WorldEntity entity)
    {
        return TechType.Cutefish.ToDto().Equals(entity.TechType) && CreatureHealthMetadata.Unwrap(entity.Metadata) is not CuddlefishMetadata { FollowingPlayer: false };
    }

    private IEnumerable<WorldEntity> GetSimulatableChildren(WorldEntity entity)
    {
        return entity.ChildEntities.OfType<WorldEntity>().Where(ShouldSimulateEntity);
    }

    private IEnumerable<WorldEntity> GetPlayerSimulatedEntities(Player simulatingPlayer, AbsoluteEntityCell cell)
    {
        foreach (WorldEntity entity in worldEntityManager.GetEntities(cell))
        {
            if (!simulatingPlayer.CanSee(entity))
            {
                continue;
            }
            if (!ShouldSimulateEntity(entity))
            {
                continue;
            }
            if (!simulationOwnershipData.TryToAcquire(entity.Id, simulatingPlayer, DEFAULT_ENTITY_SIMULATION_LOCKTYPE) &&
                !TryTakeOverFromBlindOwner(entity, simulatingPlayer))
            {
                continue;
            }

            yield return entity;
            foreach (WorldEntity child in GetSimulatableChildren(entity))
            {
                if (simulationOwnershipData.TryToAcquire(child.Id, simulatingPlayer, DEFAULT_ENTITY_SIMULATION_LOCKTYPE))
                {
                    yield return child;
                }
            }
        }
    }

    public void BroadcastSimulationChanges(List<SimulatedEntity> ownershipChanges)
    {
        if (ownershipChanges.Count > 0)
        {
            SimulationOwnershipChange ownershipChange = new(ownershipChanges);
            packetSender.SendPacketToAllAsync(ownershipChange);
        }
    }

    public bool TryAssignEntityToPlayer(Entity entity, Player player, bool shouldEntityMove, [NotNullWhen(true)] out SimulatedEntity? simulatedEntity)
    {
        if (simulationOwnershipData.TryToAcquire(entity.Id, player, DEFAULT_ENTITY_SIMULATION_LOCKTYPE))
        {
            bool doesEntityMove = shouldEntityMove && entity is WorldEntity worldEntity && ShouldSimulateEntityMovement(worldEntity);
            simulatedEntity = new(entity.Id, player.SessionId, doesEntityMove, DEFAULT_ENTITY_SIMULATION_LOCKTYPE);
            return true;
        }

        simulatedEntity = null;
        return false;
    }

    public List<SimulatedEntity> AssignGlobalRootEntitiesAndGetData(Player player)
    {
        List<SimulatedEntity> simulatedEntities = new();
        foreach (GlobalRootEntity entity in worldEntityManager.GetGlobalRootEntities())
        {
            simulationOwnershipData.TryToAcquire(entity.Id, player, SimulationLockType.TRANSIENT);
            if (!simulationOwnershipData.TryGetLock(entity.Id, out SimulationOwnershipData.PlayerLock playerLock))
            {
                continue;
            }
            bool doesEntityMove = ShouldSimulateEntityMovement(entity);
            SimulatedEntity simulatedEntity = new(entity.Id, playerLock.Player.SessionId, doesEntityMove, playerLock.LockType);
            simulatedEntities.Add(simulatedEntity);
        }

        // Cinematic locks (upstream #2859, COOP_FEATURES_SPEC R1b) are on ids that aren't entities, such as a bed side
        // (the client's BedLockId). A player who lies in a bed holds that side's lock: the joiner's game poses them from it
        // (BedSleepInitialSyncProcessor). The other players' simulations of real entities come with their cells.
        foreach (KeyValuePair<NitroxId, SimulationOwnershipData.PlayerLock> exclusiveLock in simulationOwnershipData.GetExclusiveLocks())
        {
            if (exclusiveLock.Value.Player != player && !entityRegistry.TryGetEntityById(exclusiveLock.Key, out Entity _))
            {
                simulatedEntities.Add(new SimulatedEntity(exclusiveLock.Key, exclusiveLock.Value.Player.SessionId, false, SimulationLockType.EXCLUSIVE));
            }
        }
        return simulatedEntities;
    }

    public bool TryAssignEntityToPlayers(List<Player> players, Entity entity, [NotNullWhen(true)] out SimulatedEntity? simulatedEntity)
    {
        NitroxId id = entity.Id;

        foreach (Player player in players)
        {
            if (player.CanSee(entity) && simulationOwnershipData.TryToAcquire(id, player, DEFAULT_ENTITY_SIMULATION_LOCKTYPE))
            {
                bool doesEntityMove = entity is WorldEntity worldEntity && ShouldSimulateEntityMovement(worldEntity);

                logger.ZLogTrace($"Player {player.Name} has taken over simulating {id}");
                simulatedEntity = new(id, player.SessionId, doesEntityMove, DEFAULT_ENTITY_SIMULATION_LOCKTYPE);
                return true;
            }
        }

        simulatedEntity = null;
        return false;
    }

    /// <summary>
    ///     FIX_SPEC S16: an entity that moved out of its simulating player's loaded cells (a leviathan swimming away from
    ///     them) goes to a player who has its cell loaded. The lock otherwise only moves when the simulating player's own
    ///     cells unload (<see cref="FillWithRemovedCells" />), which misses an entity that left those cells first. The
    ///     simulating game then either puts it to sleep with an unloaded cell (it freezes for the partner) or, when its
    ///     batch isn't loaded there at all, keeps running it as an <c>OutOfCellEntity</c>: hundreds of metres away, at the
    ///     lowest level of detail and without terrain colliders, while the partner who is next to it only watches. If
    ///     nobody has its cell loaded, the owner keeps it.
    ///     A following cuddlefish (<see cref="FollowsItsHolder" />, COOP_FEATURES_SPEC P1) stays with its holder.
    /// </summary>
    public bool TryHandOverFromBlindOwner(WorldEntity entity, Player owner, [NotNullWhen(true)] out SimulatedEntity? simulatedEntity)
    {
        simulatedEntity = null;
        if (entity is GlobalRootEntity || FollowsItsHolder(entity) || owner.HasCellLoaded(entity.AbsoluteEntityCell) ||
            !simulationOwnershipData.TryGetLock(entity.Id, out SimulationOwnershipData.PlayerLock playerLock) ||
            playerLock.Player != owner || playerLock.LockType != SimulationLockType.TRANSIENT)
        {
            return false;
        }
        List<Player> loadingPlayers = playerManager.GetConnectedPlayersExcept(owner).Where(player => player.HasCellLoaded(entity.AbsoluteEntityCell)).ToList();
        if (loadingPlayers.Count == 0 || !simulationOwnershipData.RevokeIfOwner(entity.Id, owner))
        {
            return false;
        }
        logger.ZLogDebug($"{entity.Id} ({entity.TechType}) left {owner.Name}'s loaded cells, handing its simulation over");
        return TryAssignEntityToPlayers(loadingPlayers, entity, out simulatedEntity);
    }

    /// <summary>
    ///     FIX_SPEC S16: a player who loads the cell of an entity whose transient lock is held by someone who doesn't have
    ///     that cell loaded (it moved there while nobody else had it) takes it over.
    /// </summary>
    private bool TryTakeOverFromBlindOwner(WorldEntity entity, Player newOwner)
    {
        if (entity is GlobalRootEntity || FollowsItsHolder(entity) ||
            !simulationOwnershipData.TryGetLock(entity.Id, out SimulationOwnershipData.PlayerLock playerLock) ||
            playerLock.Player == newOwner || playerLock.LockType != SimulationLockType.TRANSIENT ||
            playerLock.Player.HasCellLoaded(entity.AbsoluteEntityCell) || !newOwner.HasCellLoaded(entity.AbsoluteEntityCell) ||
            !simulationOwnershipData.RevokeIfOwner(entity.Id, playerLock.Player))
        {
            return false;
        }
        logger.ZLogDebug($"{newOwner.Name} takes over {entity.Id} ({entity.TechType}), which left {playerLock.Player.Name}'s loaded cells");
        return simulationOwnershipData.TryToAcquire(entity.Id, newOwner, DEFAULT_ENTITY_SIMULATION_LOCKTYPE);
    }

    public bool ShouldSimulateEntity(WorldEntity entity)
    {
        return SimulationWhitelist.UtilityWhitelist.Contains(entity.TechType) || ShouldSimulateEntityMovement(entity);
    }

    public bool ShouldSimulateEntityMovement(WorldEntity entity)
    {
        return !entity.SpawnedByServer || SimulationWhitelist.MovementWhitelist.Contains(entity.TechType);
    }

    public bool ShouldSimulateEntityMovement(NitroxId entityId)
    {
        return entityRegistry.TryGetEntityById(entityId, out WorldEntity worldEntity) && ShouldSimulateEntityMovement(worldEntity);
    }

    public void EntityDestroyed(NitroxId id)
    {
        simulationOwnershipData.RevokeOwnerOfId(id);
    }

    public async Task OnEventAsync(ISessionCleaner.Args args)
    {
        List<SimulatedEntity> ownershipChanges = CalculateSimulationChangesFromPlayerDisconnect(args.Session.Id);
        if (ownershipChanges.Count > 0)
        {
            SimulationOwnershipChange ownershipChange = new(ownershipChanges);
            await packetSender.SendPacketToAllAsync(ownershipChange);
        }
    }

    private List<SimulatedEntity> CalculateSimulationChangesFromPlayerDisconnect(SessionId sessionId)
    {
        List<SimulatedEntity> ownershipChanges = new();

        List<NitroxId> revokedEntityIds = simulationOwnershipData.RevokeAllForOwner(sessionId);
        List<Entity> revokedEntities = entityRegistry.GetEntities(revokedEntityIds);

        AssignEntitiesToOtherPlayers(sessionId, revokedEntities, ownershipChanges);

        return ownershipChanges;
    }

    private void AssignEntitiesToOtherPlayers(SessionId oldSessionId, IEnumerable<Entity> entities, List<SimulatedEntity> ownershipChanges)
    {
        List<Player> otherPlayers = playerManager.GetConnectedPlayersExcept(oldSessionId);
        foreach (Entity entity in entities)
        {
            if (TryAssignEntityToPlayers(otherPlayers, entity, out SimulatedEntity simulatedEntity))
            {
                ownershipChanges.Add(simulatedEntity);
            }
        }
    }
}
