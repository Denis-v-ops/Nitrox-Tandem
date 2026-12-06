using Nitrox.Model.DataStructures;
using Nitrox.Server.Subnautica.Models.GameLogic;
using Nitrox.Server.Subnautica.Models.GameLogic.Entities;
using Nitrox.Server.Subnautica.Models.Packets.Core;

namespace Nitrox.Server.Subnautica.Models.Packets.Processors;

internal sealed class SubRootChangedPacketProcessor(EntityRegistry entityRegistry, CyclopsAlertService cyclopsAlerts) : IAuthPacketProcessor<SubRootChanged>
{
    private readonly EntityRegistry entityRegistry = entityRegistry;
    private readonly CyclopsAlertService cyclopsAlerts = cyclopsAlerts;

    public async Task Process(AuthProcessorContext context, SubRootChanged packet)
    {
        Optional<NitroxId> previous = context.Sender.SubRootId;
        // "No sub root" at the end of a respawn in the escape pod must not take the player out of it (PlayerParentRules)
        if (!PlayerParentRules.KeepsEscapePodParent(packet.SubRootId, PlayerParentRules.GetParent(entityRegistry, context.Sender.GameObjectId)))
        {
            entityRegistry.ReparentEntity(context.Sender.GameObjectId, packet.SubRootId.OrNull());
            context.Sender.SubRootId = packet.SubRootId;
        }
        // COOP_FEATURES_SPEC T6: the last Cyclops a player stood in keeps telling them its critical warnings
        cyclopsAlerts.OnSubRootChanged(context.Sender, previous, packet.SubRootId);
        await context.SendToOthersAsync(packet);
    }
}
