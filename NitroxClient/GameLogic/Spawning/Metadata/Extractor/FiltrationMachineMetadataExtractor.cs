using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;
using NitroxClient.GameLogic.Spawning.Metadata.Extractor.Abstract;

namespace NitroxClient.GameLogic.Spawning.Metadata.Extractor;

/// <remarks>
///     The timers are sent by <see cref="NitroxClient.GameLogic.Bases.FiltrationTimerSync" /> (only the base's lock holder,
///     throttled). This extractor is for everything else that extracts a machine's metadata.
/// </remarks>
public class FiltrationMachineMetadataExtractor : EntityMetadataExtractor<FiltrationMachine, FiltrationMachineMetadata>
{
    public override FiltrationMachineMetadata Extract(FiltrationMachine entity)
    {
        return new FiltrationMachineMetadata(entity.timeRemainingWater, entity.timeRemainingSalt);
    }
}
