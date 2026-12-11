using Nitrox.Model.Core;
using Nitrox.Model.DataStructures;
using NitroxClient.Communication.Abstract;
using NitroxClient.GameLogic;
using NitroxClient.Helpers;
using NSubstitute;

namespace Nitrox.Test.Client.GameLogic;

/// <summary>
///     FIX_SPEC S21: other players' douse rates add up per fire, and a player who leaves while spraying stops counting.
/// </summary>
[TestClass]
public class FiresTest
{
    private Fires fires;

    [TestInitialize]
    public void Setup()
    {
        IPacketSender packetSender = Substitute.For<IPacketSender>();
        fires = new Fires(packetSender, new LocalPlayer(Substitute.For<IMultiplayerSession>(), packetSender, new ThrottledPacketSender(packetSender)));
    }

    [TestMethod]
    public void RemoteDouseRates_AddUpPerFire()
    {
        NitroxId fireId = new();
        fires.SetRemoteDouseRate(fireId, (SessionId)2, 4f);
        fires.SetRemoteDouseRate(fireId, (SessionId)3, 1.5f);
        fires.SetRemoteDouseRate(fireId, (SessionId)3, 2f);

        fires.GetRemoteDouseRate(fireId).Should().Be(6f, "a player's new rate replaces their old one");
        fires.GetRemoteDouseRate(new NitroxId()).Should().Be(0f);
    }

    [TestMethod]
    public void ForgetPlayer_PlayerLeftWhileSpraying_OnlyTheOthersKeepDousing()
    {
        NitroxId fireId = new();
        NitroxId otherFireId = new();
        fires.SetRemoteDouseRate(fireId, (SessionId)2, 4f);
        fires.SetRemoteDouseRate(fireId, (SessionId)3, 1.5f);
        fires.SetRemoteDouseRate(otherFireId, (SessionId)2, 4f);

        fires.ForgetPlayer((SessionId)2);

        fires.GetRemoteDouseRate(fireId).Should().Be(1.5f);
        fires.GetRemoteDouseRate(otherFireId).Should().Be(0f);
    }
}
