using UnityEngine;

namespace NitroxClient.GameLogic;

/// <summary>
///     FIX_SPEC S18: who a vehicle's own alerts are for. Vehicles are global roots, so every game has every vehicle loaded
///     and runs its alerts (crush-depth alarm, crush creak), wherever its own player is. Those alerts are for the people
///     in the vehicle: the pilot of a Seamoth or Prawn, everyone aboard a Cyclops.
/// </summary>
public static class VehicleAudience
{
    /// <summary>
    ///     The local player is in the vehicle <paramref name="part" /> belongs to: pilots it if it is a Seamoth or Prawn
    ///     (<c>Player.GetVehicle</c>), is aboard it if it is a Cyclops (<c>Player.currentSub</c>, anywhere in the sub).
    /// </summary>
    public static bool IsLocalPlayerAboard(Component part)
    {
        Player player = Player.main;
        if (!player || !part)
        {
            return false;
        }

        Vehicle vehicle = part.GetComponentInParent<Vehicle>();
        if (vehicle)
        {
            return player.GetVehicle() == vehicle;
        }

        SubRoot subRoot = part.GetComponentInParent<SubRoot>();
        return subRoot && player.currentSub == subRoot;
    }
}
