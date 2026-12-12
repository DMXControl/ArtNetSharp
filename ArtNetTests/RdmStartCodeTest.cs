using ArtNetSharp;
using ArtNetSharp.Communication;
using org.dmxc.wkdt.Light.RDM;
using RDMSharp;

namespace ArtNetTests;

/// <summary>
/// ArtRdm with the start code 0xCC before the RDM packet, as Robe fixtures send and take it (Art-Net 4 leaves it out),
/// and how the format of a node is learned.
/// </summary>
public class RdmStartCodeTest
{
    private static readonly UID controller = new UID(0x1234, 0x0001E105);
    private static readonly UID fixture = new UID(0x5253, 0x01110C34);

    /// <summary>The answer of a Robe fixture to GET DEVICE_INFO: RdmVer 0, the RDM packet with its start code.</summary>
    private static readonly byte[] robeDeviceInfoResponse = Convert.FromHexString(
        "4172742d4e6574000083000e000000000000000000000000cc012b12340001e105525301110c3442000000002100601301000111010200000027003601020001000005046e");

    private static RDMMessage getDeviceInfo() => new RDMMessage
    {
        SourceUID = controller,
        DestUID = fixture,
        TransactionCounter = 0x42,
        PortID_or_Responsetype = 1,
        Command = ERDM_Command.GET_COMMAND,
        Parameter = ERDM_Parameter.DEVICE_INFO,
    };

    [Test]
    public void AnArtRdmWithTheStartCodeIsRead()
    {
        var artRdm = new ArtRDM(robeDeviceInfoResponse);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(artRdm.IncludesStartCode, Is.True);
            Assert.That(artRdm.RDMMessage.Parameter, Is.EqualTo(ERDM_Parameter.DEVICE_INFO));
            Assert.That(artRdm.RDMMessage.Command, Is.EqualTo(ERDM_Command.GET_COMMAND_RESPONSE));
            Assert.That(artRdm.RDMMessage.ResponseType, Is.EqualTo(ERDM_ResponseType.ACK));
            Assert.That(artRdm.Source, Is.EqualTo(fixture));
            Assert.That(artRdm.Destination, Is.EqualTo(controller));
            Assert.That(artRdm.Transaction, Is.EqualTo(0x42));
            Assert.That(artRdm.RDMMessage.ParameterData, Has.Length.EqualTo(19));
            Assert.That(artRdm.RDMMessage.ChecksumValid, Is.True);
        }
    }

    [Test]
    public void AnArtRdmOfArtNet4HasNoStartCode()
    {
        var sent = new ArtRDM(new PortAddress(0, 0, 0), getDeviceInfo());
        byte[] packet = sent.GetPacket();
        Assert.That(packet[24], Is.EqualTo(0x01), "the sub start code first");

        var read = new ArtRDM(packet);
        Assert.That(read.IncludesStartCode, Is.False);
        Assert.That(read.RDMMessage.Parameter, Is.EqualTo(ERDM_Parameter.DEVICE_INFO));
        Assert.That(read, Is.EqualTo(sent));
    }

    [Test]
    public void AnArtRdmIsSentWithTheStartCodeOnRequest()
    {
        var standard = new ArtRDM(new PortAddress(0, 0, 0), getDeviceInfo()).GetPacket();
        var sent = new ArtRDM(new PortAddress(0, 0, 0), getDeviceInfo(), includeStartCode: true);
        byte[] packet = sent.GetPacket();

        Assert.That(packet, Has.Length.EqualTo(standard.Length + 1));
        Assert.That(packet[24], Is.EqualTo(0xcc));
        Assert.That(packet[25], Is.EqualTo(0x01));
        Assert.That(packet.Skip(25), Is.EqualTo(standard.Skip(24)), "the same RDM packet after the start code");

        var read = new ArtRDM(packet);
        Assert.That(read.IncludesStartCode, Is.True);
        Assert.That(read, Is.EqualTo(sent));
    }

    [Test]
    public void ANodeThatDoesNotAnswerIsTriedInTheOtherFormat()
    {
        var formats = new RdmStartCodeFormats();
        var robe = new IPv4Address("2.0.0.101");

        var tried = Enumerable.Range(0, RdmStartCodeFormats.UnansweredBeforeSwitch * 2 + 1)
            .Select(_ => formats.IncludeStartCode(robe, isRequest: true)).ToArray();
        Assert.That(tried, Is.EqualTo(new[] { false, false, true, true, false }), "Art-Net 4 first, then in turns");
        Assert.That(formats.Known(robe), Is.Null);

        formats.Received(robe, startCode: true);
        Assert.That(formats.Known(robe), Is.True);
        for (int i = 0; i < 10; i++)
            Assert.That(formats.IncludeStartCode(robe, isRequest: true), Is.True, "answered with the start code: it stays");
    }

    [Test]
    public void ANodeThatAnsweredInArtNet4KeepsIt()
    {
        var formats = new RdmStartCodeFormats();
        var node = new IPv4Address("10.0.0.2");
        formats.Received(node, startCode: false);

        for (int i = 0; i < 10; i++)
            Assert.That(formats.IncludeStartCode(node, isRequest: true), Is.False, "a device behind it that does not answer changes nothing");
        Assert.That(formats.Known(node), Is.False);
    }

    [Test]
    public void AnAnswerDoesNotCountAsUnanswered()
    {
        var formats = new RdmStartCodeFormats();
        var controllerIp = new IPv4Address("10.0.0.3");

        for (int i = 0; i < 10; i++)
            Assert.That(formats.IncludeStartCode(controllerIp, isRequest: false), Is.False);
    }
}
