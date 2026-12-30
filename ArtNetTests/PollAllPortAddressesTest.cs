using ArtNetSharp;
using ArtNetSharp.Communication;
using ArtNetTests.Mocks;
using System.Collections.Concurrent;
using System.Diagnostics;

namespace ArtNetTests;

/// <summary>
/// A controller polls the Port-Addresses of its input ports only; a node beyond them may not answer. With
/// <see cref="AbstractInstance.PollAllPortAddresses"/> it polls all, also without any port.
/// </summary>
[NonParallelizable]
public class PollAllPortAddressesTest
{
    private static readonly IPv4Address localIp = new IPv4Address("2.168.22.44");
    private static readonly IPv4Address otherController = new IPv4Address("2.168.22.45");
    private readonly ConcurrentQueue<byte[]> sent = new();
    private ArtNet artNet;
    private ControllerInstanceMock controller;

    [SetUp]
    public void SetUp()
    {
        sent.Clear();
        artNet = new ArtNet();
        var loop = new ArtNet.NetworkLoopAdapter(new IPv4Address("255.0.0.0"));
        loop.Sent += data => sent.Enqueue(data);
        artNet.LoopNetwork = loop;
        foreach (var nic in artNet.NetworkClients)
            nic.Enabled = false;
        controller = new ControllerInstanceMock(artNet, 0x4259) { Name = "Poll All Controller" };
    }

    [TearDown]
    public void TearDown() => ((IDisposable)artNet)?.Dispose();

    private List<T> packets<T>() => sent.Select(d => ArtNetSharp.Tools.TryDeserializePacket(d, out var p) ? p : null).OfType<T>().ToList();

    private static async Task within(Func<bool> condition, int timeoutMs = 5000)
    {
        var sw = Stopwatch.StartNew();
        while (!condition() && sw.ElapsedMilliseconds < timeoutMs)
            await Task.Delay(20);
    }

    [TestCase(false)]
    [TestCase(true)]
    public async Task ThePollHasNoTargetPorts(bool withPort)
    {
        controller.PollAllPortAddresses = true;
        if (withPort)
            controller.AddPortConfig(new PortConfig(1, new PortAddress(0, 0, 1), false, true) { PortNumber = 1 });
        artNet.AddInstance(controller);
        await within(() => packets<ArtPoll>().Any(p => !p.IsArtNet3));

        var polls = packets<ArtPoll>().Where(p => !p.IsArtNet3).ToList();
        Assert.That(polls, Is.Not.Empty);
        Assert.That(polls.Where(p => p.Flags.HasFlag(EArtPollFlags.EnableTargetedMode)), Is.Empty);
    }

    [Test]
    public async Task AnOutputWithRdmDisabledAnswersNoTodRequest()
    {
        artNet.AddInstance(controller);
        controller.AddPortConfig(
            new PortConfig(1, new PortAddress(0, 0, 1), true, false) { PortNumber = 1, GoodOutput = new GoodOutput(rdmIsDisabled: true) },
            new PortConfig(2, new PortAddress(0, 0, 2), true, false) { PortNumber = 1 });
        using var request = new ArtTodRequest((Net)0, new Address[] { new PortAddress(0, 0, 1).Address, new PortAddress(0, 0, 2).Address });
        ((IInstance)controller).PacketReceived(request, localIp, otherController);
        using var control = new ArtTodControl(new PortAddress(0, 0, 1), EArtTodControlCommand.AtcFlush);
        ((IInstance)controller).PacketReceived(control, localIp, otherController);
        await within(() => packets<ArtTodData>().Count > 0);
        await Task.Delay(300);

        Assert.That(packets<ArtTodData>().Select(t => t.PortAddress), Is.EqualTo(new[] { new PortAddress(0, 0, 2) }));
    }
}
