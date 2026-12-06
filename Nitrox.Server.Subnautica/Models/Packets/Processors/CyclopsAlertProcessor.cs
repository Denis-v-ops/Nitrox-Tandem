using Nitrox.Server.Subnautica.Models.GameLogic;
using Nitrox.Server.Subnautica.Models.Packets.Core;

namespace Nitrox.Server.Subnautica.Models.Packets.Processors;

/// <summary>
///     Cyclops alerts outside (COOP_FEATURES_SPEC T6): the lock holder's game reports one of a Cyclops' critical warnings;
///     <see cref="CyclopsAlertService" /> sends it to the sub's crew outside it. Without this processor the default relay
///     would play it for everyone else, aboard or far away.
/// </summary>
internal sealed class CyclopsAlertProcessor(CyclopsAlertService cyclopsAlerts) : IAuthPacketProcessor<CyclopsAlert>
{
    private readonly CyclopsAlertService cyclopsAlerts = cyclopsAlerts;

    public Task Process(AuthProcessorContext context, CyclopsAlert packet) => cyclopsAlerts.RelayAsync(context.Sender, packet);
}
