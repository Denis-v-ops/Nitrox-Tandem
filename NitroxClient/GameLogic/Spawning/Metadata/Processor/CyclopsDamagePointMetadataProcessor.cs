using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;
using NitroxClient.GameLogic.Spawning.Metadata.Processor.Abstract;
using UnityEngine;

namespace NitroxClient.GameLogic.Spawning.Metadata.Processor;

public class CyclopsDamagePointMetadataProcessor(LiveMixinManager liveMixinManager) : EntityMetadataProcessor<CyclopsDamagePointMetadata>
{
    private readonly LiveMixinManager liveMixinManager = liveMixinManager;

    public override void ProcessMetadata(GameObject gameObject, CyclopsDamagePointMetadata metadata)
    {
        CyclopsDamagePoint damagePoint = gameObject.RequireComponent<CyclopsDamagePoint>();
        // A breach only gains health: an older update (two players welding it) must not push it back here either
        if (!CyclopsDamagePointMetadata.IsProgress(damagePoint.liveMixin.health, metadata.Health))
        {
            return;
        }
        liveMixinManager.SyncRemoteHealth(damagePoint.liveMixin, metadata.Health);
    }
}
