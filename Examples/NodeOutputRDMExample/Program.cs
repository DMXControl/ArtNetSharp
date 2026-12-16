using ArtNetSharp;
using ArtNetSharp.Communication;
using ControlerRDMExample;
using org.dmxc.wkdt.Light.RDM;
using org.dmxc.wkdt.Network;
using System.Collections.Concurrent;

Console.WriteLine("Node RDM Example!");

//Add Logging
//ArtNet.SetLoggerFectory(YOUR_LOGGER_FACTORY);

//Set Networkinterfaces
var broadcastIp = new IPv4Address(new byte[] { 2, 255, 255, 255 });
ArtNet.Instance.NetworkClients.ToList().ForEach(ncb => ncb.Enabled = IPv4Address.Equals(broadcastIp, ncb.BroadcastIpAddress));

// Create Instance
NodeInstance nodeInstance = new NodeInstance(ArtNet.Instance, true);
nodeInstance.Name = nodeInstance.ShortName = "Node RDM Example";
ConcurrentDictionary<UID, TestRDMDevice> devices = new();


// Add Instance
ArtNet.Instance.AddInstance(nodeInstance);

// Configure Ports
for (ushort i = 1; i <= 1; i++)
{
    try
    {
        var outputConfig = new PortConfig((byte)i, new PortAddress((ushort)(i - 1)), true, false) { PortNumber = (byte)i, Type = EPortType.OutputFromArtNet, GoodOutput = new GoodOutput(outputStyle: GoodOutput.EOutputStyle.Continuous, isBeingOutputAsDMX: true), };
        outputConfig.AddAdditionalRdmUIDs(generateUIDs(i));
        nodeInstance.AddPortConfig(outputConfig);
        //nodeInstance.AddPortConfig(new PortConfig((byte)(i + 4), new PortAddress((ushort)(i - 1)), false, true) { PortNumber = (byte)i, Type = EPortType.InputToArtNet | EPortType.ArtNet });
    }
    catch (Exception ex)
    {
        Console.WriteLine(ex.ToString());
    }
}

UID[] generateUIDs(ushort port)
{
    UID[] uids = new UID[] { new UID("6574:17311e13") };
    for (int i = 0; i < uids.Length; i++)
    {
        //var uid = new UID(0x9fff, (uint)(devices.Count + 1 + (1000 * port)));
        devices.TryAdd(uids[0], new TestRDMDevice(uids[0]));
        uids[i] = uids[0];
    }
    return uids;
}
Console.ReadLine();