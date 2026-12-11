using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;

namespace Nitrox.Test.Model.DataStructures.GameLogic;

/// <summary>
///     FIX_SPEC S21: a Cyclops breach's health only counts when it rose (welding). A breach that opens again is a new
///     entity and starts over (see <c>CyclopsBreachWeldTest</c>).
/// </summary>
[TestClass]
public class CyclopsDamagePointMetadataTest
{
    [TestMethod]
    [DataRow(1f, 12.5f, true, DisplayName = "a weld raises it")]
    [DataRow(40f, 90f, true, DisplayName = "a later weld raises it")]
    [DataRow(40f, 25f, false, DisplayName = "a stale weld from the other welder")]
    [DataRow(40f, 40f, false, DisplayName = "the same health is no news")]
    public void IsProgress(float current, float incoming, bool expected)
    {
        CyclopsDamagePointMetadata.IsProgress(current, incoming).Should().Be(expected);
    }
}
