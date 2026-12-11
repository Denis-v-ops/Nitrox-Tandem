using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;
using Nitrox.Model.Subnautica.Packets;
using NitroxClient.Communication;
using NitroxClient.GameLogic.Spawning.Metadata.Processor.Abstract;
using UnityEngine;

namespace NitroxClient.GameLogic.Spawning.Metadata.Processor;

public class BulkheadDoorMetadataProcessor : EntityMetadataProcessor<BulkheadDoorMetadata>
{
    public override void ProcessMetadata(GameObject gameObject, BulkheadDoorMetadata metadata)
    {
        // Older builds stored the state of whichever base door was toggled last on the Base itself (FIX_SPEC S20). It doesn't
        // say which door, and opening the wrong one changes how water flows: such a base has no flood data, nothing else.
        if (gameObject.TryGetComponent(out Base _))
        {
            Log.Debug($"[{nameof(BulkheadDoorMetadataProcessor)}] Ignoring a door state stored on base {gameObject.name}");
            return;
        }

        if (!gameObject.TryGetComponent(out BulkheadDoor bulkheadDoor))
        {
            bulkheadDoor = gameObject.GetComponentInChildren<BulkheadDoor>();
        }

        if (!bulkheadDoor)
        {
            Log.Warn($"[{nameof(BulkheadDoorMetadataProcessor)}] No BulkheadDoor component found on {gameObject.name} or its children");
            return;
        }

        // The state is already known by everyone, it must not be sent back
        using (PacketSuppressor<EntityMetadataUpdate>.Suppress())
        {
            bulkheadDoor.SetState(metadata.Opened);
        }
    }
}
