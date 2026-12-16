using ArtNetSharp;
using ArtNetSharp.Communication;
using ArtNetTests.Mocks;
using org.dmxc.wkdt.Light.RDM;
using RDMSharp;
using System.Diagnostics;

namespace ArtNetTests;

/// <summary>
/// A node that sends a request back (its device does not answer, e.g. LumenRadio CRMX) shows the controller its own request.
/// That must not make the controller a "foreign" one: the responses to it are still for us.
/// </summary>
public class RdmOwnRequestSentBackTest
{
    private static readonly IPv4Address localIp = new IPv4Address("10.0.0.1");
    private static readonly IPv4Address nodeIp = new IPv4Address("10.0.0.2");
    private static readonly UID controllerUid = new UID(0x1234, 0x0001E105);
    private static readonly UID responder = new UID(0x3344, 0x55667788);
    private ArtNet artNet;
    private ControllerInstanceMock controller;

    [SetUp]
    public void SetUp()
    {
        artNet = new ArtNet();
        controller = new ControllerInstanceMock(artNet, 0x4250) { Name = "RDM Controller" };
        artNet.AddInstance(controller);
    }

    [TearDown]
    public void TearDown() => ((IDisposable)artNet)?.Dispose();

    private static ArtRDM packet(ERDM_Command command, UID source, UID destination, byte transaction)
    {
        var message = new RDMMessage()
        {
            SourceUID = source,
            DestUID = destination,
            Command = command,
            Parameter = ERDM_Parameter.DEVICE_INFO,
            TransactionCounter = transaction,
        };
        using var created = new ArtRDM(new PortAddress(0, 0, 1), message);
        return new ArtRDM(created.GetPacket()); // round trip, like a packet from the network (valid checksum)
    }

    [Test]
    public async Task ResponsesStillArriveAfterTheNodeSentTheRequestBack()
    {
        int responses = 0;
        controller.ResponseRDMMessageReceived += (_, _) => Interlocked.Increment(ref responses);

        await controller.SendArtRDM(new RDMMessage
        {
            SourceUID = controllerUid,
            DestUID = responder,
            Command = ERDM_Command.GET_COMMAND,
            Parameter = ERDM_Parameter.DEVICE_INFO,
            TransactionCounter = 1,
        });

        using (var sentBack = packet(ERDM_Command.GET_COMMAND, controllerUid, responder, 1))
            ((IInstance)controller).PacketReceived(sentBack, localIp, nodeIp);
        using (var response = packet(ERDM_Command.GET_COMMAND_RESPONSE, responder, controllerUid, 2))
            ((IInstance)controller).PacketReceived(response, localIp, nodeIp);

        var sw = Stopwatch.StartNew();
        while (Volatile.Read(ref responses) == 0 && sw.ElapsedMilliseconds < 2000)
            await Task.Delay(20);
        Assert.That(Volatile.Read(ref responses), Is.EqualTo(1), "The response to the controller is not dropped after its request came back");
    }
}
