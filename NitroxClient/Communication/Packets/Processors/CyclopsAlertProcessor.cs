using Nitrox.Model.Subnautica.Packets;
using NitroxClient.Communication.Packets.Processors.Core;
using NitroxClient.GameLogic;

namespace NitroxClient.Communication.Packets.Processors;

/// <summary>
///     Cyclops alerts outside (COOP_FEATURES_SPEC T6): a critical warning of the Cyclops this player last stood in, sent
///     by the server because the player is outside it and close enough.
/// </summary>
internal sealed class CyclopsAlertProcessor(CyclopsAlerts cyclopsAlerts) : IClientPacketProcessor<CyclopsAlert>
{
    private readonly CyclopsAlerts cyclopsAlerts = cyclopsAlerts;

    public Task Process(ClientProcessorContext context, CyclopsAlert packet)
    {
        cyclopsAlerts.Play(packet.CyclopsId, packet.Kind);
        return Task.CompletedTask;
    }
}
