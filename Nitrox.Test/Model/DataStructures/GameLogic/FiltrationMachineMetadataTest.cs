using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;

namespace Nitrox.Test.Model.DataStructures.GameLogic;

/// <summary>
///     FIX_SPEC S22: the server keeps a filtration machine's timers within what the game can have (840 s water, 420 s salt,
///     -1 stopped).
/// </summary>
[TestClass]
public class FiltrationMachineMetadataTest
{
    [TestMethod]
    [DataRow(500f, 200f, 500f, 200f, DisplayName = "running timers stay")]
    [DataRow(-1f, -1f, -1f, -1f, DisplayName = "stopped timers stay")]
    [DataRow(840f, 420f, 840f, 420f, DisplayName = "just started")]
    [DataRow(9999f, 421f, 840f, 420f, DisplayName = "above the start values")]
    [DataRow(-50f, 0f, -1f, 0f, DisplayName = "below stopped")]
    [DataRow(float.NaN, float.PositiveInfinity, -1f, -1f, DisplayName = "not a number")]
    public void Capped(float water, float salt, float expectedWater, float expectedSalt)
    {
        FiltrationMachineMetadata capped = new FiltrationMachineMetadata(water, salt).Capped();
        capped.TimeRemainingWater.Should().Be(expectedWater);
        capped.TimeRemainingSalt.Should().Be(expectedSalt);
    }
}
