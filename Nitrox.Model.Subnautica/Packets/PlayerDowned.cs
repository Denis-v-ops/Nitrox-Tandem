using System;
using Nitrox.Model.Core;
using Nitrox.Model.Packets;

namespace Nitrox.Model.Subnautica.Packets;

/// <summary>
///     The rescue window (COOP_FEATURES_SPEC T1). A player's game sends it when its player would have died and went down
///     instead (both fields are ignored then: the server takes the sender). The server decides the window and sends it to
///     everyone; a window it doesn't grant (escalation, nobody to help) is answered with <see cref="PlayerRescueExpired" />
///     instead. A player who rejoins while down gets it again with the time that was left.
///     <para>
///         <see cref="AirSeconds" /> comes from the downed player's game and is passed on as it is, so the partners show the
///         real deadline: underwater the air can run out before the window does (drowning still kills while down).
///     </para>
/// </summary>
[Serializable]
public sealed class PlayerDowned : Packet
{
    public SessionId PlayerId { get; }

    /// <summary>
    ///     Seconds left until the player dies unless revived. From the server only.
    /// </summary>
    public float WindowSeconds { get; }

    /// <summary>
    ///     Seconds until the downed player's air runs out, or <see cref="NO_AIR_LIMIT" /> where they can breathe (or it isn't
    ///     known, e.g. for a player who rejoined after a server restart).
    /// </summary>
    public float AirSeconds { get; }

    public const float NO_AIR_LIMIT = -1;

    public PlayerDowned(SessionId playerId, float windowSeconds, float airSeconds)
    {
        PlayerId = playerId;
        WindowSeconds = windowSeconds;
        AirSeconds = airSeconds;
    }
}
