using Nitrox.Model.Subnautica.Packets;
using NitroxClient.Communication.Packets.Processors.Core;
using NitroxClient.MonoBehaviours;
using UnityEngine;

namespace NitroxClient.Communication.Packets.Processors;

/// <summary>
///     FIX_SPEC S14: a creature simulated by another player bit (or blew up next to) our body in their game. The damage is
///     applied here, to the real player, so this game's reductions (dive suit, difficulty, cheats) and hurt effects apply.
///     A Crabsnake's bite also grabs us here (S15e).
/// </summary>
internal sealed class CreatureAttackedPlayerProcessor : IClientPacketProcessor<CreatureAttackedPlayer>
{
    public Task Process(ClientProcessorContext context, CreatureAttackedPlayer packet)
    {
        Player player = Player.main;
        // The same checks the creature's game made with what it knows of us (RemotePlayer.CanBeAttacked, not in a vehicle), now with our own state
        if (!player || !player.liveMixin || !player.CanBeAttacked() || player.GetVehicle())
        {
            return Task.CompletedTask;
        }

        GameObject creature = null;
        if (NitroxEntity.TryGetObjectFrom(packet.CreatureId, out GameObject creatureObject))
        {
            // We killed it while its bite was on the way
            if (creatureObject.TryGetComponent(out LiveMixin creatureLiveMixin) && !creatureLiveMixin.IsAlive())
            {
                return Task.CompletedTask;
            }
            creature = creatureObject;
        }

        // FIX_SPEC S15e: the creature's game bit a body, which has no Player component, so the grab is decided here
        if (creature && creature.TryGetComponent(out CrabSnake crabSnake))
        {
            GrabByCrabsnake(player, crabSnake, packet.Damage);
        }
        player.liveMixin.TakeDamage(packet.Damage, default, (DamageType)packet.DamageType, creature);
        return Task.CompletedTask;
    }

    /// <summary>
    ///     What <c>CrabsnakeMeleeAttack.OnTouch</c> (game 83031) does for a <see cref="Player" /> before the bite: unless it is
    ///     coiled up or in an aquarium, the Crabsnake grabs the player in a cinematic (the kill cinematic when the bite and the
    ///     grab's extra damage are fatal) and deals the extra damage. Ported from Nitrox-AI (<c>CreatureAttackEffects</c>).
    /// </summary>
    private static void GrabByCrabsnake(Player player, CrabSnake crabSnake, float biteDamage)
    {
        CrabsnakeMeleeAttack attack = crabSnake.GetComponentInChildren<CrabsnakeMeleeAttack>();
        if (!attack || crabSnake.state == CrabSnake.State.Coil || crabSnake.IsWaterParkCreature() || player.cinematicModeActive)
        {
            return;
        }
        float damage = DamageSystem.CalculateDamage(biteDamage + attack.cinematicAttackAdditionalDamage, DamageType.Normal, player.gameObject);
        PlayerCinematicController cinematic = player.liveMixin.health - damage > 0f ? attack.playerAttackCinematicController : attack.playerKillCinematicController;
        if (cinematic)
        {
            cinematic.StartCinematicMode(player);
            crabSnake.cinematicMode = true;
        }
        Log.Info($"[{nameof(CreatureAttackedPlayerProcessor)}] A Crabsnake another player simulates grabbed the local player ({(cinematic == attack.playerKillCinematicController ? "kill" : "attack")} cinematic, +{attack.cinematicAttackAdditionalDamage} damage)");
        player.liveMixin.TakeDamage(attack.cinematicAttackAdditionalDamage, default, DamageType.Normal, crabSnake.gameObject);
    }
}
