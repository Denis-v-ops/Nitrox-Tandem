using System;
using System.Runtime.Serialization;
using BinaryPack.Attributes;

namespace Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;

[Serializable, DataContract]
public class CyclopsDamagePointMetadata : EntityMetadata
{
    [DataMember(Order = 1)]
    public float Health { get; set; }

    [IgnoreConstructor]
    protected CyclopsDamagePointMetadata()
    {
        // Constructor for serialization. Has to be "protected" for json serialization.
    }

    public CyclopsDamagePointMetadata(float health)
    {
        Health = health;
    }

    /// <summary>
    ///     Welding only raises a breach's health, until <c>CyclopsDamagePoint.OnRepair</c> closes it. A lower health from a
    ///     game is stale (two players welding one breach, an update still on its way) and would push the breach back in
    ///     every game. A breach that opens again is a new entity (<c>Cyclops.OnCreateDamagePoint</c> gives it a new id), so
    ///     it starts over.
    /// </summary>
    public static bool IsProgress(float currentHealth, float newHealth) => newHealth > currentHealth;

    public override string ToString()
    {
        return $"[{nameof(CyclopsDamagePointMetadata)} Health: {Health}]";
    }
}
