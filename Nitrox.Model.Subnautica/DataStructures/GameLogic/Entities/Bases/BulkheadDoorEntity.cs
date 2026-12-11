using System;
using System.Collections.Generic;
using System.Runtime.Serialization;
using BinaryPack.Attributes;
using Nitrox.Model.DataStructures;
using Nitrox.Model.DataStructures.Unity;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Bases;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;

namespace Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Bases;

/// <summary>
/// Gives a bulkhead door, rebuilt with the base geometry by the game, an id matched through the face it sits on.
/// </summary>
[Serializable, DataContract]
public class BulkheadDoorEntity : GlobalRootEntity
{
    // Cell relative to the base's anchor, like InteriorPieceEntity.BaseFace
    [DataMember(Order = 1)]
    public NitroxBaseFace Face { get; set; }

    [IgnoreConstructor]
    protected BulkheadDoorEntity()
    {
        // Constructor for serialization. Has to be "protected" for json serialization.
    }

    public BulkheadDoorEntity(NitroxId id, NitroxId parentId, NitroxBaseFace face, BulkheadDoorMetadata metadata)
    {
        Id = id;
        ParentId = parentId;
        Face = face;
        Metadata = metadata;
    }

    /// <remarks>Used for deserialization; SpawnedByServer is true so that this entity receives simulation locks</remarks>
    public BulkheadDoorEntity(NitroxBaseFace face, NitroxTransform transform, int level, string classId, bool spawnedByServer, NitroxId id, NitroxTechType techType, EntityMetadata metadata, NitroxId parentId, List<Entity> childEntities) :
        base(transform, level, classId, true, id, techType, metadata, parentId, childEntities)
    {
        Face = face;
    }

    public override string ToString()
    {
        return $"[{nameof(BulkheadDoorEntity)} Id: {Id}, ParentId: {ParentId}, Face: {Face}, Metadata: {Metadata}]";
    }
}
