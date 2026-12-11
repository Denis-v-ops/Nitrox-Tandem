using System;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Packets;

namespace Nitrox.Model.Subnautica.Packets;

/// <summary>
///     Health of a creature, sent by its simulating player whenever it changes so that the next simulating player continues from it.
///     Never 0: deaths are replicated by RemoveCreatureCorpse or EntityDestroyed. The server also keeps it for later spawns
///     (<c>CreatureHealthMetadata</c>, FIX_SPEC S23).
/// </summary>
[Serializable]
public class CreatureHealthChanged : Packet
{
    public NitroxId CreatureId { get; }

    public float Health { get; }

    /// <summary><c>LiveMixin.tempDamage</c>, the cold and poison damage the creature heals back. Kept for later spawns only.</summary>
    public float TempDamage { get; }

    public CreatureHealthChanged(NitroxId creatureId, float health, float tempDamage = 0f)
    {
        CreatureId = creatureId;
        Health = health;
        TempDamage = tempDamage;
    }
}
