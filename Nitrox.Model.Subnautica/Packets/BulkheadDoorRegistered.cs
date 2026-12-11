using System;
using Nitrox.Model.Packets;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Bases;

namespace Nitrox.Model.Subnautica.Packets;

// Sent on toggling a door without an entity yet; sent back to the sender when the face already has one
[Serializable]
public sealed class BulkheadDoorRegistered : Packet
{
    public BulkheadDoorEntity Entity { get; }

    public BulkheadDoorRegistered(BulkheadDoorEntity entity)
    {
        Entity = entity;
    }
}
