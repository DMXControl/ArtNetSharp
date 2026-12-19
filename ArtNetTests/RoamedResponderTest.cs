using ArtNetSharp;
using ArtNetSharp.Communication;
using org.dmxc.wkdt.Light.RDM;

namespace ArtNetTests;

/// <summary>
/// A device that moves to another node (a wireless receiver that went over to the transmitter of another node) is no longer known on
/// the old node once that one reports its whole ToD without it.
/// </summary>
public class RoamedResponderTest
{
    private static readonly IPv4Address nodeIp = new IPv4Address("10.0.0.30");
    private static readonly PortAddress portAddress = new PortAddress(0, 0, 5);
    private static readonly PortAddress otherPortAddress = new PortAddress(0, 0, 6);

    private static ArtPollReply portReply() => new ArtPollReply(nodeIp, nodeIp, new MACAddress(2, 0, 0, 0, 0, 30), "RoamNode", "Roaming Node",
                                                               1, new NodeStatus(), 1, 0, portAddress.Net, portAddress.Subnet, portAddress.Universe,
                                                               (Universe)0, 0x1111, 0x2222, null, EPortType.OutputFromArtNet, default, default,
                                                               style: EStCodes.StNode);

    [Test]
    public void AWholeTodWithoutTheDeviceRemovesItFromThePort()
    {
        using var reply = portReply();
        var client = new RemoteClient(reply);
        RemoteClientPort port = client.Ports.First();
        UID stays = new UID(0x4C55, 1), roamed = new UID(0x4C55, 2), elsewhere = new UID(0x4C55, 3);
        port.AddResponderRdmUIDs(portAddress, 1, stays, roamed);
        port.AddResponderRdmUIDs(otherPortAddress, 1, elsewhere);

        port.RemoveResponderRdmUIDsNotIn(portAddress, [stays]);

        Assert.That(port.KnownResponderRDMUIDs.Select(b => b.Uid), Is.EquivalentTo(new[] { stays, elsewhere }),
            "only the device missing in the ToD of this Port-Address is gone");
    }
}
