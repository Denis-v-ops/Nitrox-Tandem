using System.Diagnostics.CodeAnalysis;
using Nitrox.Model.Subnautica.DataStructures.GameLogic;
using NitroxClient.GameLogic.PlayerLogic;
using UnityEngine;

namespace NitroxClient.GameLogic;

/// <summary>
///     Reads what the crosshair hit for a context ping (COOP_FEATURES_SPEC F2). The decision itself is
///     <see cref="PingRules" />.
/// </summary>
internal static class PingTarget
{
    /// <summary>The target of a "look" ping at a partner (MULTINAUGHTICA_SPEC M9); each game names the player itself.</summary>
    public const TechType PLAYER_TECH_TYPE = TechType.Player;

    /// <param name="hitObject">The collider's GameObject; colliders sit on child objects, so the components are looked up in its parents.</param>
    /// <param name="techType">The creature (Danger), the item or <see cref="PLAYER_TECH_TYPE" /> (Look) that was pinged, None for "come here".</param>
    public static PingKind Classify(GameObject hitObject, out TechType techType)
    {
        return Classify(hitObject, out techType, out _);
    }

    /// <param name="target">
    ///     The object the kind was decided on, which the ping follows: the creature, the item, or the partner's body. Null
    ///     for "come here", which marks a place.
    /// </param>
    public static PingKind Classify(GameObject hitObject, out TechType techType, out GameObject? target)
    {
        techType = TechType.None;
        target = null;
        if (!hitObject)
        {
            return PingKind.ComeHere;
        }

        // A partner's body, or what they hold: checked first, a held item is a Pickupable too.
        RemotePlayerIdentifier partner = hitObject.GetComponentInParent<RemotePlayerIdentifier>();
        if (partner)
        {
            techType = PLAYER_TECH_TYPE;
            target = partner.gameObject;
            return PingRules.SelectKind(isAggressiveCreature: false, isLoot: false, isPartner: true);
        }

        Creature creature = hitObject.GetComponentInParent<Creature>();
        bool aggressive = creature && IsAggressive(creature);
        TechType lootTechType = TechType.None;
        GameObject? loot = null;
        bool isLoot = !aggressive && TryGetLoot(hitObject, out lootTechType, out loot);
        PingKind kind = PingRules.SelectKind(aggressive, isLoot);
        switch (kind)
        {
            case PingKind.Danger:
                techType = CraftData.GetTechType(creature.gameObject);
                target = creature.gameObject;
                break;
            case PingKind.Look:
                techType = lootTechType;
                target = loot;
                break;
        }
        return kind;
    }

#if DEBUG
    /// <summary>Dev bridge (<c>call PingTarget.Describe &lt;id&gt;</c>): what a ping at this object would be, e.g. "Danger Stalker".</summary>
    public static string Describe(GameObject target)
    {
        PingKind kind = Classify(target, out TechType techType);
        return $"{kind} {techType}";
    }
#endif

    public static bool IsAggressive(Creature creature)
    {
        bool isAlive = !creature.liveMixin || creature.liveMixin.IsAlive();
        // What the player is to creatures. Read from the player rather than assumed (the game's CreatureData calls the player a "Shark").
        EcoTargetType playerTargetType = Player.main && Player.main.TryGetComponent(out EcoTarget playerEcoTarget) ? playerEcoTarget.GetTargetType() : EcoTargetType.Shark;
        bool huntsPlayer = false;
        foreach (AggressiveWhenSeeTarget aggression in creature.GetComponentsInChildren<AggressiveWhenSeeTarget>(true))
        {
            if (aggression is AggressiveWhenSeePlayer || aggression.targetType == playerTargetType)
            {
                huntsPlayer = true;
                break;
            }
        }
        bool attacksPilotedVehicles = creature.GetComponentInChildren<AggressiveToPilotingVehicle>(true);
        return PingRules.IsAggressive(isAlive, huntsPlayer, attacksPilotedVehicles, creature is Crash);
    }

    /// <summary>
    ///     Something to pick up (its own tech type), a breakable outcrop (the outcrop's) or a drillable deposit (its main
    ///     resource).
    /// </summary>
    public static bool TryGetLoot(GameObject hitObject, out TechType techType)
    {
        return TryGetLoot(hitObject, out techType, out _);
    }

    /// <param name="loot">The pickupable, outcrop or deposit itself.</param>
    public static bool TryGetLoot(GameObject hitObject, out TechType techType, [NotNullWhen(true)] out GameObject? loot)
    {
        Pickupable pickupable = hitObject.GetComponentInParent<Pickupable>();
        if (pickupable)
        {
            techType = pickupable.GetTechType();
            loot = pickupable.gameObject;
            return true;
        }
        BreakableResource breakable = hitObject.GetComponentInParent<BreakableResource>();
        if (breakable)
        {
            techType = CraftData.GetTechType(breakable.gameObject);
            loot = breakable.gameObject;
            return true;
        }
        Drillable drillable = hitObject.GetComponentInParent<Drillable>();
        if (drillable)
        {
            techType = drillable.GetDominantResourceType();
            loot = drillable.gameObject;
            return true;
        }
        techType = TechType.None;
        loot = null;
        return false;
    }
}
