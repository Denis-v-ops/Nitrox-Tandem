using System;
using System.Runtime.Serialization;
using BinaryPack.Attributes;

namespace Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;

/// <summary>
///     A creature's health as its simulating player last reported it (<c>CreatureHealthChanged</c>), kept by the server so
///     that a wounded creature stays wounded after a rejoin or a restart (FIX_SPEC S23). Only the server writes it.
/// </summary>
/// <remarks>
///     An entity has one metadata, and some creatures have another one already (a cuddlefish, a water park creature, a Sea
///     Treader, a creature kept at its leash position). That one is kept in <see cref="Metadata" />: the server wraps the
///     creature's metadata updates into what it stores (<see cref="KeepHealth" />), and the games unwrap it
///     (<see cref="Unwrap" />) before applying it as before.
/// </remarks>
[Serializable]
[DataContract]
public class CreatureHealthMetadata : EntityMetadata
{
    /// <summary><c>LiveMixin.health</c>, never 0: a dead creature's entity is gone.</summary>
    [DataMember(Order = 1)]
    public float Health { get; }

    /// <summary><c>LiveMixin.tempDamage</c>: cold and poison damage the creature heals back over time.</summary>
    [DataMember(Order = 2)]
    public float TempDamage { get; }

    /// <summary>The creature's other metadata, if it has one.</summary>
    [DataMember(Order = 3)]
    public EntityMetadata? Metadata { get; }

    [IgnoreConstructor]
    protected CreatureHealthMetadata()
    {
        // Constructor for serialization. Has to be "protected" for json serialization.
    }

    public CreatureHealthMetadata(float health, float tempDamage, EntityMetadata? metadata)
    {
        Health = health;
        TempDamage = tempDamage;
        Metadata = metadata is CreatureHealthMetadata nested ? nested.Metadata : metadata;
    }

    /// <summary>The creature's other metadata as the games know it: what's stored without the health.</summary>
    public static EntityMetadata? Unwrap(EntityMetadata? metadata) => metadata is CreatureHealthMetadata creatureHealth ? creatureHealth.Metadata : metadata;

    /// <summary>What the server stores after a health report: the new health, and whatever else the creature had.</summary>
    public static CreatureHealthMetadata WithHealth(EntityMetadata? stored, float health, float tempDamage) => new(health, tempDamage, Unwrap(stored));

    /// <summary>
    ///     What the server stores after a metadata update from a game: the update, with the health kept if there is one.
    /// </summary>
    public static EntityMetadata? KeepHealth(EntityMetadata? stored, EntityMetadata? update)
    {
        return stored is CreatureHealthMetadata creatureHealth && update is not CreatureHealthMetadata ? new CreatureHealthMetadata(creatureHealth.Health, creatureHealth.TempDamage, update) : update;
    }

    public override string ToString()
    {
        return $"[{nameof(CreatureHealthMetadata)} {nameof(Health)}: {Health}, {nameof(TempDamage)}: {TempDamage}, {nameof(Metadata)}: {Metadata?.ToString() ?? "none"}]";
    }
}
