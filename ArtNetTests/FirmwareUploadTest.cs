using ArtNetSharp;
using ArtNetSharp.Communication;
using ArtNetSharp.Misc;
using ArtNetTests.Mocks;
using System.Diagnostics;

namespace ArtNetTests;

/// <summary>ArtFirmwareMaster / ArtFirmwareReply: the packets of a firmware upload to a node and the reply event.</summary>
[NonParallelizable]
public class FirmwareUploadTest
{
    [Test]
    public void MasterRoundTrip()
    {
        var data = Enumerable.Range(0, 700).Select(i => (byte)i).ToArray();
        using var created = new ArtFirmwareMaster(EArtFirmwareMasterType.FirmCont, 0x12, 793039, data);
        byte[] bytes = created.GetPacket();
        Assert.Multiple(() =>
        {
            Assert.That(bytes, Has.Length.EqualTo(40 + 1024));
            Assert.That(bytes[14], Is.EqualTo(0x01), "Type");
            Assert.That(bytes[15], Is.EqualTo(0x12), "BlockId");
            Assert.That(bytes.Skip(16).Take(4), Is.EqualTo(new byte[] { 0x00, 0x0C, 0x19, 0xCF }), "FirmwareLength, MSB first");
            Assert.That(bytes.Skip(20).Take(20), Is.All.EqualTo(0), "Spare");
            Assert.That(bytes.Skip(40).Take(700), Is.EqualTo(data));
            Assert.That(bytes.Skip(740), Is.All.EqualTo(0), "a short block is null packed");
        });
        Assert.That(ArtNetSharp.Tools.TryDeserializePacket(bytes, out var packet), Is.True);
        Assert.That(packet, Is.EqualTo(created));
        var parsed = (ArtFirmwareMaster)packet;
        Assert.Multiple(() =>
        {
            Assert.That(parsed.Type, Is.EqualTo(EArtFirmwareMasterType.FirmCont));
            Assert.That(parsed.BlockId, Is.EqualTo(0x12));
            Assert.That(parsed.FirmwareLength, Is.EqualTo(793039));
            Assert.That(parsed.Data, Has.Length.EqualTo(1024));
        });
        Assert.Throws<ArgumentOutOfRangeException>(() => new ArtFirmwareMaster(EArtFirmwareMasterType.FirmFirst, 0, 1, new byte[1025]));
        Assert.Throws<ArgumentNullException>(() => new ArtFirmwareMaster(EArtFirmwareMasterType.FirmFirst, 0, 1, null!));
    }

    [Test]
    public void ReplyRoundTrip()
    {
        using var created = new ArtFirmwareReply(EArtFirmwareReplyType.FirmAllGood, new byte[] { 0x0D });
        byte[] bytes = created.GetPacket();
        Assert.Multiple(() =>
        {
            Assert.That(bytes, Has.Length.EqualTo(36));
            Assert.That(bytes[14], Is.EqualTo(0x01));
            Assert.That(bytes[15], Is.EqualTo(0x0D));
        });
        Assert.That(ArtNetSharp.Tools.TryDeserializePacket(bytes, out var packet), Is.True);
        Assert.That(packet, Is.EqualTo(created));
        Assert.That(packet, Is.Not.EqualTo(new ArtFirmwareReply(EArtFirmwareReplyType.FirmAllGood)));
    }

    [Test]
    public void CapturedPacketsAreRead()
    {
        // the first block of an upload and a reply with manufacturer data in the spare field, as sent by real devices
        byte[] master = new byte[1064];
        "Art-Net\0"u8.ToArray().CopyTo(master, 0);
        master[8] = 0x00; master[9] = 0xF2; master[11] = 0x0E;
        master[19] = 0x50;
        master[40] = 0xF9; master[41] = 0x3F;
        Assert.That(ArtNetSharp.Tools.TryDeserializePacket(master, out var m), Is.True);
        var firmwareMaster = (ArtFirmwareMaster)m;
        Assert.Multiple(() =>
        {
            Assert.That(firmwareMaster.Type, Is.EqualTo(EArtFirmwareMasterType.FirmFirst));
            Assert.That(firmwareMaster.FirmwareLength, Is.EqualTo(0x50));
            Assert.That(firmwareMaster.Data.Take(2), Is.EqualTo(new byte[] { 0xF9, 0x3F }));
            Assert.That(firmwareMaster.GetPacket(), Is.EqualTo(master));
        });

        byte[] reply = Convert.FromHexString("4172742d4e65740000f3000000000000f0010c280a02cf00000000000000000000000000");
        Assert.That(ArtNetSharp.Tools.TryDeserializePacket(reply, out var r), Is.True);
        var firmwareReply = (ArtFirmwareReply)r;
        Assert.Multiple(() =>
        {
            Assert.That(firmwareReply.Type, Is.EqualTo(EArtFirmwareReplyType.FirmBlockGood));
            Assert.That(firmwareReply.Spare.Skip(1).Take(7), Is.EqualTo(new byte[] { 0xF0, 0x01, 0x0C, 0x28, 0x0A, 0x02, 0xCF }));
            Assert.That(firmwareReply.GetPacket(), Is.EqualTo(reply));
        });
    }

    [Test]
    public async Task ReplyRaisesTheEvent()
    {
        var artNet = new ArtNet();
        try
        {
            artNet.LoopNetwork = new ArtNet.NetworkLoopAdapter(new IPv4Address("255.0.0.0"));
            foreach (var nic in artNet.NetworkClients)
                nic.Enabled = false;
            var controller = new ControllerInstance(artNet);
            artNet.AddInstance(controller);

            FirmwareReplyReceivedEventArgs? received = null;
            controller.FirmwareReplyReceived += (_, e) => received = e;
            using var reply = new ArtFirmwareReply(EArtFirmwareReplyType.FirmFail, new byte[] { 7 });
            ((IInstance)controller).PacketReceived(reply, new IPv4Address("3.3.3.3"), new IPv4Address("10.0.0.9"));

            var sw = Stopwatch.StartNew();
            while (received is null && sw.ElapsedMilliseconds < 3000)
                await Task.Delay(10);
            Assert.That(received, Is.Not.Null);
            Assert.Multiple(() =>
            {
                Assert.That(received!.Source, Is.EqualTo(new IPv4Address("10.0.0.9")));
                Assert.That(received.Reply.Type, Is.EqualTo(EArtFirmwareReplyType.FirmFail));
                Assert.That(received.Reply.Spare[0], Is.EqualTo(7));
            });
        }
        finally
        {
            ((IDisposable)artNet).Dispose();
        }
    }
}
