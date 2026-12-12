using ArtNetSharp;
using ArtNetSharp.Communication;
using ArtNetTests.Binary_Tests.Luminex;
using ArtNetTests.Binary_Tests.Robe;
using ArtNetTests.Mocks;
using System.Collections.Concurrent;
using System.Diagnostics;

namespace ArtNetTests;

/// <summary>
/// Some nodes of Art-Net 3 (Robe fixtures) answer only an ArtPoll of Art-Net 3 length (14 bytes) and ignore the longer one of
/// Art-Net 4. Beside its ArtPoll the controller sends the short one: broadcast in the first and every 4th round, unicast to the
/// known nodes with 8 bit Port-Addresses in the others.
/// </summary>
[NonParallelizable]
public class ArtNet3PollTest
{
    [Test]
    public void TheArtPollOfArtNet3EndsAfterTheDiagPriority()
    {
        using var poll = new ArtPoll(0x1234, 0x5678, targetPortTop: new PortAddress(0, 1, 15), targetPortBottom: new PortAddress(0, 0, 0),
            flags: EArtPollFlags.DiagnosticEnabled, priority: EPriorityCode.DpLow, artNet3: true);
        byte[] packet = poll.GetPacket();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(packet, Has.Length.EqualTo(ArtPoll.ArtNet3Length));
            Assert.That(packet[12], Is.EqualTo((byte)EArtPollFlags.DiagnosticEnabled), "no targeted mode: Art-Net 3 has no target Port-Addresses");
            Assert.That(packet[13], Is.EqualTo((byte)EPriorityCode.DpLow));
        }

        using var read = new ArtPoll(packet);
        using (Assert.EnterMultipleScope())
        {
            Assert.That(read.IsArtNet3, Is.True);
            Assert.That(read.Flags, Is.EqualTo(EArtPollFlags.DiagnosticEnabled));
            Assert.That(read.Priority, Is.EqualTo(EPriorityCode.DpLow));
            Assert.That(read.OemCode, Is.Zero, "not in the packet of Art-Net 3");
        }
    }

    [Test]
    public void TheArtPollOfArtNet4StaysAsItWas()
    {
        using var poll = new ArtPoll(0x1234, 0x5678, targetPortTop: new PortAddress(0, 1, 15), targetPortBottom: new PortAddress(0, 0, 0));
        byte[] packet = poll.GetPacket();

        Assert.That(packet, Has.Length.EqualTo(22));
        Assert.That(((EArtPollFlags)packet[12]).HasFlag(EArtPollFlags.EnableTargetedMode), Is.True);
        using var read = new ArtPoll(packet);
        Assert.That(read.IsArtNet3, Is.False);
        Assert.That(read, Is.EqualTo(poll));
    }

    [Test]
    public async Task NoShortArtPollWithoutTheLongOne()
    {
        var sent = new ConcurrentQueue<byte[]>();
        var artNet = new ArtNet();
        try
        {
            var loop = new ArtNet.NetworkLoopAdapter(new IPv4Address("255.0.0.0"));
            loop.Sent += data => sent.Enqueue(data);
            artNet.LoopNetwork = loop;
            foreach (var nic in artNet.NetworkClients)
                nic.Enabled = false;
            artNet.AddInstance(new ControllerInstanceMock(artNet, 0x4259) { Name = "Controller without inputs" });
            await Task.Delay(1000);

            Assert.That(sent.Select(d => ArtNetSharp.Tools.TryDeserializePacket(d, out var p) ? p : null).OfType<ArtPoll>(), Is.Empty,
                "a controller without input ports does not poll, neither with the long nor with the short ArtPoll");
        }
        finally
        {
            ((IDisposable)artNet).Dispose();
        }
    }

    [Test]
    public void TheShortArtPollIsBroadcastInTheFirstAndEveryFourthRound()
    {
        var broadcastRounds = Enumerable.Range(1, 12).Where(AbstractInstance.IsArtNet3PollBroadcastRound).ToArray();
        Assert.That(broadcastRounds, Is.EqualTo(new[] { 1, 5, 9 }));
    }

    [Test]
    public void OnlyNodesWith8BitPortAddressesGetItByUnicast()
    {
        using var robe = new ArtPollReply(new Robe_Esprite_3_9().Data);
        using var luminode = new ArtPollReply(new Luminex_LumiNode12_2_9_1_BindIndex1().Data);
        Assert.That(robe.Status.PortAddressBitResolution, Is.EqualTo(NodeStatus.EPortAddressBitResolution._8Bit));
        Assert.That(luminode.Status.PortAddressBitResolution, Is.EqualTo(NodeStatus.EPortAddressBitResolution._15Bit));

        var nodes = AbstractInstance.ArtNet3Nodes([new RemoteClient(robe), new RemoteClient(luminode), new RemoteClient(robe)]);

        Assert.That(nodes, Is.EqualTo(new[] { robe.OwnIp }), "the Robe fixture once, not the node of Art-Net 4");
    }

    [Test]
    public async Task TheControllerSendsTheShortArtPollToo()
    {
        var sent = new ConcurrentQueue<byte[]>();
        var artNet = new ArtNet();
        try
        {
            var loop = new ArtNet.NetworkLoopAdapter(new IPv4Address("255.0.0.0"));
            loop.Sent += data => sent.Enqueue(data);
            artNet.LoopNetwork = loop;
            foreach (var nic in artNet.NetworkClients)
                nic.Enabled = false;
            var controller = new ControllerInstanceMock(artNet, 0x4259) { Name = "Art-Net 3 Poll Controller" };
            controller.AddPortConfig(new PortConfig(1, new PortAddress(0, 0, 1), false, true) { PortNumber = 1, Type = EPortType.InputToArtNet });
            artNet.AddInstance(controller);

            List<ArtPoll> polls() => sent.Select(d => ArtNetSharp.Tools.TryDeserializePacket(d, out var p) ? p : null).OfType<ArtPoll>().ToList();
            var sw = Stopwatch.StartNew();
            while (!polls().Any(p => p.IsArtNet3) && sw.ElapsedMilliseconds < 5000)
                await Task.Delay(20);

            Assert.That(polls().Where(p => p.IsArtNet3), Is.Not.Empty, "the short ArtPoll in the first round");
            Assert.That(polls().Where(p => p.IsArtNet3).All(p => !p.Flags.HasFlag(EArtPollFlags.EnableTargetedMode)), Is.True);
        }
        finally
        {
            ((IDisposable)artNet).Dispose();
        }
    }
}
