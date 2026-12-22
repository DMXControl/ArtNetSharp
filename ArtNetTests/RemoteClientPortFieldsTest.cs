using ArtNetSharp;
using ArtNetSharp.Communication;
using ArtNetTests.Binary_Tests.Robe;

namespace ArtNetTests;

/// <summary>
/// A node whose ArtPollReply names more ports than the reply has fields for (NumPortsLo above 4): the ports take what the reply
/// has, nothing reads past its fields.
/// </summary>
public class RemoteClientPortFieldsTest
{
    [Test]
    public void MorePortsThanFields()
    {
        byte[] data = (byte[])new Robe_Esprite_3_9().Data.Clone();
        data[173] = 6; // NumPortsLo: 6, the reply has fields for 4
        using var reply = new ArtPollReply(data);
        Assert.That(reply.Ports, Is.EqualTo(6));

        Assert.That(() => new RemoteClientPort(reply, 4), Throws.Nothing);
        var client = new RemoteClient(reply);
        Assert.That(client.Ports, Has.Count.LessThanOrEqualTo(4));
    }
}
