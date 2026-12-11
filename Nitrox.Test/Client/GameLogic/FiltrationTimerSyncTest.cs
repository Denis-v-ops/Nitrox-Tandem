using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;
using NitroxClient.GameLogic.Bases;

namespace Nitrox.Test.Client.GameLogic;

/// <summary>
///     FIX_SPEC S22: when the producer's game sends a filtration machine's timers. A start, stop or restart goes out at
///     once; counting down only every 5 s (<see cref="BasePowerSync.MIN_INTERVAL_SECONDS" />).
/// </summary>
[TestClass]
public class FiltrationTimerSyncTest
{
    private const float IDLE = FiltrationMachineMetadata.IDLE;

    [TestMethod]
    [DataRow(500f, 200f, 499f, 199f, 1f, false, DisplayName = "counting down, 1 s later")]
    [DataRow(500f, 200f, 496f, 196f, 4.9f, false, DisplayName = "counting down, just under 5 s")]
    [DataRow(500f, 200f, 495f, 195f, 5f, true, DisplayName = "counting down, 5 s later")]
    [DataRow(500f, 200f, 500f, 200f, 30f, false, DisplayName = "out of power: unchanged, nothing to send")]
    [DataRow(IDLE, IDLE, 840f, IDLE, 0.5f, true, DisplayName = "the water timer starts")]
    [DataRow(1f, 200f, IDLE, 199f, 1f, true, DisplayName = "the water timer stops (an item was made, no room for another)")]
    [DataRow(1f, 200f, 840f, 199f, 1f, true, DisplayName = "the water timer starts over (an item was made)")]
    [DataRow(500f, 1f, 499f, 420f, 1f, true, DisplayName = "the salt timer starts over")]
    [DataRow(500f, IDLE, 499f, 420f, 1f, true, DisplayName = "the salt timer starts (an item was taken out)")]
    public void ShouldSend(float lastWater, float lastSalt, float water, float salt, float secondsSinceLast, bool expected)
    {
        FiltrationTimerSync.ShouldSend(new FiltrationMachineMetadata(lastWater, lastSalt), new FiltrationMachineMetadata(water, salt), secondsSinceLast).Should().Be(expected);
    }
}
