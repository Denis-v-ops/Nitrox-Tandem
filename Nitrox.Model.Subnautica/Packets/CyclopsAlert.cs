using System;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Packets;
using Nitrox.Model.Subnautica.DataStructures.GameLogic;

namespace Nitrox.Model.Subnautica.Packets;

/// <summary>
///     Cyclops alerts outside (COOP_FEATURES_SPEC T6). The game that holds the Cyclops' lock sends it when one of the
///     sub's critical warnings goes off there: only that game applies damage to the sub and starts its fires. The server
///     passes it on to the sub's crew who are outside it and close enough (the sender too, if it is one of them); their
///     games play the sub's voice line with its name. Players aboard hear the game's own line.
/// </summary>
[Serializable]
public sealed class CyclopsAlert : Packet
{
    public NitroxId CyclopsId { get; }

    public CyclopsAlertKind Kind { get; }

    public CyclopsAlert(NitroxId cyclopsId, CyclopsAlertKind kind)
    {
        CyclopsId = cyclopsId;
        Kind = kind;
    }
}
