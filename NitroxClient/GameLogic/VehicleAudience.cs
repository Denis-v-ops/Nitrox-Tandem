using UnityEngine;

namespace NitroxClient.GameLogic;

/// <summary>
///     FIX_SPEC S18/S19: who a vehicle's own alerts and cockpit sounds are for. Vehicles are global roots, so every game has
///     every vehicle loaded and runs its alerts (crush-depth alarm, crush creak) and animations (docking), wherever its own
///     player is. Those are for the people in the vehicle: the pilot of a Seamoth or Prawn, everyone aboard a Cyclops.
/// </summary>
public static class VehicleAudience
{
    /// <summary>
    ///     The local player is in the vehicle <paramref name="part" /> belongs to: pilots it if it is a Seamoth or Prawn
    ///     (<c>Player.GetVehicle</c>), is aboard it if it is a Cyclops or a base (<c>Player.currentSub</c>, anywhere in it,
    ///     or in a vehicle docked there: undocking puts the pilot in the vehicle while it is still in the bay).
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
        if (!subRoot)
        {
            return false;
        }
        Vehicle piloted = player.GetVehicle();
        // VehicleDockingBay.DockVehicle parents a docked vehicle to the sub
        return player.currentSub == subRoot || (piloted && piloted.transform.IsChildOf(subRoot.transform));
    }
}
