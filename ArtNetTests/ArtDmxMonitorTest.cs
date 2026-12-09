using ArtNetSharp;
using ArtNetSharp.Communication;
using ArtNetSharp.Misc;
using ArtNetTests.Mocks.Instances;

namespace ArtNetTests;

/// <summary>ArtDMXReceived reports every ArtDmx, also of Port-Addresses the instance has no output port for (monitoring).</summary>
[NonParallelizable]
public class ArtDmxMonitorTest
{
    private static readonly IPv4Address localIp = new IPv4Address("10.0.0.1");
    private static readonly IPv4Address source = new IPv4Address("10.0.0.2");
    private ArtNet artNet;
    private NodeMock node;

    [SetUp]
    public void SetUp()
    {
        artNet = new ArtNet();
        node = new NodeMock(artNet) { Name = "Monitor Test Node" };
        artNet.AddInstance(node);
    }

    [TearDown]
    public void TearDown() => ((IDisposable)artNet)?.Dispose();

    [Test]
    public async Task EveryArtDmxIsReportedWithACopyOfItsData()
    {
        var received = new TaskCompletionSource<ArtDMXReceivedEventArgs>(TaskCreationOptions.RunContinuationsAsynchronously);
        node.ArtDMXReceived += (_, e) => received.TrySetResult(e);
        var portAddress = new PortAddress(1, 2, 3);
        byte[] data = new byte[512];
        data[0] = 42;
        data[511] = 7;

        using (var artDmx = new ArtDMX(9, 2, portAddress.Net, portAddress.Address, data))
            ((IInstance)node).PacketReceived(artDmx, localIp, source);

        var e = await received.Task.WaitAsync(TimeSpan.FromSeconds(2));
        Assert.That(e.PortAddress, Is.EqualTo(portAddress));
        Assert.That(e.Source, Is.EqualTo(source));
        Assert.That(e.Physical, Is.EqualTo(2));
        Assert.That(e.Sequence, Is.EqualTo(9));
        Assert.That(e.Data[0], Is.EqualTo(42));
        Assert.That(e.Data[511], Is.EqualTo(7));
        Assert.That(node.GetReceivedDMX(portAddress), Is.Null, "the node has no output port for it");
    }
}
