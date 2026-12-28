using ArtNetSharp;
using ArtNetSharp.Communication;
using ArtNetTests.Binary_Tests.Luminex;
using ArtNetTests.Mocks;
using System.Collections.Concurrent;
using System.Diagnostics;

namespace ArtNetTests;

/// <summary>
/// An ArtTodRequest names up to 32 Addresses of one Net. The discovery sent one request per IP and Port-Address: two nodes with
/// 13 ports each got 26 requests every round (every 5 s, seen in a capture). Now one request per IP and Net, at most 32 Addresses each.
/// The nodes are made of real ArtPollReplies of a LumiNode12 (one port per reply) with other Port-Addresses and bind indexes.
/// </summary>
[NonParallelizable]
public class RdmDiscoveryTodRequestBundleTest
{
    private static readonly IPv4Address nodeA = new IPv4Address("2.164.93.125");
    private static readonly IPv4Address nodeB = new IPv4Address("2.164.93.126");
    private static readonly IPv4Address localIp = new IPv4Address("2.168.22.44");
    private ArtNet artNet;
    private ControllerInstanceMock controller;
    private readonly ConcurrentQueue<(byte[] Data, string Destination)> sent = new();

    [SetUp]
    public void SetUp()
    {
        artNet = new ArtNet();
        var loop = new ArtNet.NetworkLoopAdapter(new IPv4Address("255.0.0.0"));
        loop.Sent += data => sent.Enqueue((data, string.Empty));
        artNet.LoopNetwork = loop;
        foreach (var nic in artNet.NetworkClients)
            nic.Enabled = false;
        controller = new ControllerInstanceMock(artNet, 0x4259) { Name = "ToD Bundle Controller" };
        artNet.AddInstance(controller);
    }

    [TearDown]
    public void TearDown() => ((IDisposable)artNet)?.Dispose();

    /// <summary>A reply of the node at <paramref name="ip"/> with one output port on <paramref name="portAddress"/>.</summary>
    private void announce(IPv4Address ip, PortAddress portAddress, byte bindIndex)
    {
        byte[] data = (byte[])new Luminex_LumiNode12_2_9_1_BindIndex1().Data.Clone();
        byte[] ipBytes = ((System.Net.IPAddress)ip).GetAddressBytes();
        Array.Copy(ipBytes, 0, data, 10, 4);  // IP address
        Array.Copy(ipBytes, 0, data, 207, 4); // bind IP
        data[206] = ipBytes[3];               // last byte of the MAC: a node of its own
        data[18] = (byte)portAddress.Net;
        data[19] = (byte)portAddress.Subnet;
        data[190] = (byte)portAddress.Universe; // SwOut of the port
        data[211] = bindIndex;
        using var reply = new ArtPollReply(data);
        ((IInstance)controller).PacketReceived(reply, localIp, ip);
    }

    private static async Task<bool> within(Func<bool> condition, int timeoutMs = 3000)
    {
        var sw = Stopwatch.StartNew();
        while (!condition() && sw.ElapsedMilliseconds < timeoutMs)
            await Task.Delay(10);
        return condition();
    }

    private int rdmPorts(IPv4Address ip)
        => controller.RemoteClients.FirstOrDefault(c => c.IpAddress == ip)?.Ports.Count(p => p.IsRDMCapable && p.OutputPortAddress.HasValue) ?? 0;

    private async Task<List<ArtTodRequest>> discover()
    {
        await Task.Delay(100);
        sent.Clear();
        await controller.PerformRDMDiscovery();
        await Task.Delay(150);
        return sent.Select(s => ArtNetSharp.Tools.TryDeserializePacket(s.Data, out var p) ? p : null).OfType<ArtTodRequest>().ToList();
    }

    [Test]
    public async Task OneRequestPerNode()
    {
        for (byte i = 0; i < 13; i++)
        {
            announce(nodeA, new PortAddress(0, 0, i), (byte)(i + 1));
            announce(nodeB, new PortAddress(0, 0, i), (byte)(i + 1));
        }
        Assert.That(await within(() => rdmPorts(nodeA) == 13 && rdmPorts(nodeB) == 13), Is.True, "13 RDM ports on each node");

        var requests = await discover();
        Assert.That(requests, Has.Count.EqualTo(2), "one per node, not 26");
        foreach (var request in requests)
            Assert.That(request.PortAddresses.Select(p => (int)p.Universe), Is.EquivalentTo(Enumerable.Range(0, 13)));
    }

    [Test]
    public async Task AtMost32AddressesPerRequest()
    {
        // 40 Port-Addresses of one Net: subnet 0..2
        byte bind = 1;
        for (byte subnet = 0; subnet < 3; subnet++)
            for (byte universe = 0; universe < 16 && bind <= 40; universe++)
                announce(nodeA, new PortAddress(0, subnet, universe), bind++);
        Assert.That(await within(() => rdmPorts(nodeA) == 40), Is.True, "40 RDM ports");

        var requests = await discover();
        Assert.That(requests, Has.Count.EqualTo(2));
        Assert.That(requests.Select(r => r.Addresses.Length).OrderBy(n => n), Is.EqualTo(new[] { 8, 32 }));
        Assert.That(requests.SelectMany(r => r.PortAddresses).Distinct().Count(), Is.EqualTo(40));
    }

    [Test]
    public async Task OneRequestPerNet()
    {
        announce(nodeA, new PortAddress(0, 0, 1), 1);
        announce(nodeA, new PortAddress(0, 0, 2), 2);
        announce(nodeA, new PortAddress(3, 0, 1), 3);
        Assert.That(await within(() => rdmPorts(nodeA) == 3), Is.True, "3 RDM ports");

        var requests = await discover();
        Assert.That(requests, Has.Count.EqualTo(2), "Net 0 and Net 3");
        Assert.That(requests.Single(r => (byte)r.Net == 0).Addresses, Has.Length.EqualTo(2));
        Assert.That(requests.Single(r => (byte)r.Net == 3).Addresses, Has.Length.EqualTo(1));
    }

    /// <summary>
    /// A node that reports RDM but never answers ArtTodRequest (a CRMX Nova FX, seen in a capture: asked every 5 s for minutes) is asked
    /// three times in a row, then once a minute; its first ArtTodData brings it back into every round.
    /// </summary>
    [Test]
    public async Task ANodeThatNeverAnswersIsAskedLessOften()
    {
        announce(nodeA, new PortAddress(0, 0, 1), 1);
        Assert.That(await within(() => rdmPorts(nodeA) == 1), Is.True, "precondition: the node is known");

        var rounds = new List<int>();
        for (int i = 0; i < 5; i++)
            rounds.Add((await discover()).Count);
        Assert.That(rounds, Is.EqualTo(new[] { 1, 1, 1, 0, 0 }), "three requests without an answer, then none until the minute is over");

        var start = DateTime.UtcNow;
        Assert.That(controller.mayRequestTod(nodeA, start + controller.TodRequestBackOff), Is.True, "after the minute it is asked again");
        Assert.That(controller.mayRequestTod(nodeA, start + controller.TodRequestBackOff + TimeSpan.FromSeconds(5)), Is.False, "and then waits a minute again");

        controller.todAnswered(nodeA);
        Assert.That((await discover()).Count, Is.EqualTo(1), "an ArtTodData of the node: it is asked in every round again");
    }
}
