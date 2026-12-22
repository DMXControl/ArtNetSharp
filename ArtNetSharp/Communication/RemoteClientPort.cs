using Microsoft.Extensions.Logging;
using org.dmxc.wkdt.Light.RDM;
using RDMSharp;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Runtime.CompilerServices;

namespace ArtNetSharp.Communication;

public sealed class RemoteClientPort : INotifyPropertyChanged
{
    private static readonly ILogger Logger = Logging.CreateLogger<RemoteClientPort>();
    public readonly IPv4Address IpAddress;
    public readonly string ID;
    public readonly byte BindIndex;
    public readonly byte PortIndex;
    public readonly int PhysicalPort;
    private DateTime lastSeen;
    public DateTime LastSeen
    {
        get
        {
            return lastSeen;
        }
        private set
        {
            if (lastSeen == value)
                return;
            lastSeen = value;
            onPropertyChanged();
        }
    }
    private void seen()
    {
        LastSeen = DateTime.UtcNow;
    }
    /// <summary>Spec 1.4dd page 12, doubled to allow one lost reply. Settable for tests only.</summary>
    internal static TimeSpan Timeout { get; set; } = TimeSpan.FromSeconds(6);
    internal bool Timouted()
    {
        return LastSeen <= DateTime.UtcNow - Timeout;
    }
    public ArtPollReply ArtPollReply { get; private set; }
    private PortAddress? outputPortAddress;
    public PortAddress? OutputPortAddress
    {
        get
        {
            return outputPortAddress;
        }
        private set
        {
            if (outputPortAddress == value)
                return;
            outputPortAddress = value;
            onPropertyChanged();
        }
    }
    private PortAddress? inputPortAddress;
    public PortAddress? InputPortAddress
    {
        get
        {
            return inputPortAddress;
        }
        private set
        {
            if (inputPortAddress == value)
                return;
            inputPortAddress = value;
            onPropertyChanged();
        }
    }
    private EPortType portType;
    public EPortType PortType
    {
        get
        {
            return portType;
        }
        private set
        {
            if (portType == value)
                return;
            portType = value;
            onPropertyChanged();
        }
    }
    private GoodOutput goodOutput;
    public GoodOutput GoodOutput
    {
        get
        {
            return goodOutput;
        }
        private set
        {
            if (goodOutput == value)
                return;
            goodOutput = value;
            onPropertyChanged();
        }
    }
    private GoodInput goodInput;
    public GoodInput GoodInput
    {
        get
        {
            return goodInput;
        }
        private set
        {
            if (goodInput == value)
                return;
            goodInput = value;
            onPropertyChanged();
        }
    }

    private bool isRDMCapable;
    public bool IsRDMCapable
    {
        get
        {
            return isRDMCapable;
        }
        private set
        {
            if (isRDMCapable == value)
                return;
            isRDMCapable = value;
            onPropertyChanged();
        }
    }

    private readonly ConcurrentDictionary<UID, RDMUID_ReceivedBag> knownControllerRDMUIDs = new ConcurrentDictionary<UID, RDMUID_ReceivedBag>();
    public IReadOnlyCollection<RDMUID_ReceivedBag> KnownControllerRDMUIDs;
    private readonly ConcurrentDictionary<UID, RDMUID_ReceivedBag> knownResponderRDMUIDs = new ConcurrentDictionary<UID, RDMUID_ReceivedBag>();
    public IReadOnlyCollection<RDMUID_ReceivedBag> KnownResponderRDMUIDs;
    public event EventHandler<RDMUID_ReceivedBag> RDMUIDReceived;

    public event PropertyChangedEventHandler PropertyChanged;

    private void onPropertyChanged([CallerMemberName] string membername = "")
    {
        onPropertyChanged(new PropertyChangedEventArgs(membername));
    }
    private void onPropertyChanged(PropertyChangedEventArgs eventArgs)
    {
        EventDispatcher.Raise(events, () => PropertyChanged?.InvokeFailSafe(this, eventArgs));
    }

    /// <summary>Event queue of the owning instance (null if this port was created standalone).</summary>
    private readonly EventDispatcher events;
    /// <summary>Internal, synchronous notification for the owning RemoteClient (keeps library state independent of the event queue).</summary>
    internal Action<RDMUID_ReceivedBag> RdmUidAdded;
    /// <summary>Internal, synchronous notification for the owning RemoteClient when an empty ToD removed responders.</summary>
    internal Action<RDMUID_ReceivedBag> RdmUidRemoved;

    public RemoteClientPort(in ArtPollReply artPollReply, byte portIndex = 0) : this(artPollReply, portIndex, null)
    {
    }
    internal RemoteClientPort(in ArtPollReply artPollReply, byte portIndex, EventDispatcher events)
    {
        this.events = events; // first: processArtPollReply below already raises PropertyChanged
        seen();
        ID = getIDOf(artPollReply, portIndex);
        IpAddress = artPollReply.OwnIp;
        BindIndex = artPollReply.BindIndex;
        PortIndex = portIndex;
        PhysicalPort = ((BindIndex - 1) * artPollReply.Ports) + portIndex;
        processArtPollReply(artPollReply);
        KnownControllerRDMUIDs = new List<RDMUID_ReceivedBag>();
        KnownResponderRDMUIDs = new List<RDMUID_ReceivedBag>();
    }
    public static string getIDOf(ArtPollReply artPollReply, byte portIndex)
    {
        int physicalPort = ((artPollReply.BindIndex - 1) * artPollReply.Ports) + portIndex;
        return $"{RemoteClient.getIDOf(artPollReply)}==>{physicalPort}";
    }

    public void processArtPollReply(ArtPollReply artPollReply)
    {
        if (!IpAddress.Equals(artPollReply.OwnIp))
            return;
        if (!BindIndex.Equals(artPollReply.BindIndex))
            return;
        if (PortIndex >= artPollReply.Ports)
            return;
        // a node may name more ports than the reply has fields for (NumPortsLo > 4) or send a reply cut short: a port without its
        // fields has no state to take
        if (PortIndex >= (artPollReply.PortTypes?.Length ?? 0))
            return;

        ArtPollReply = artPollReply;
        seen();

        PortType = artPollReply.PortTypes[PortIndex];
        GoodOutput = artPollReply.GoodOutput?.ElementAtOrDefault(PortIndex) ?? default;
        GoodInput = artPollReply.GoodInput?.ElementAtOrDefault(PortIndex) ?? default;
        var output = artPollReply.OutputUniverses?.ElementAtOrDefault(PortIndex);
        var input = artPollReply.InputUniverses?.ElementAtOrDefault(PortIndex);
        IsRDMCapable = artPollReply.Status.RDM_Supported && !GoodOutput.RDMisDisabled;

        if (PortType.HasFlag(EPortType.OutputFromArtNet))
        {
            if (output is Universe outputUniverse)
                OutputPortAddress = new PortAddress(artPollReply.Net, artPollReply.Subnet, outputUniverse);
            else if (output is Address outputAddress)
                OutputPortAddress = new PortAddress(artPollReply.Net, outputAddress);
        }
        else
            OutputPortAddress = null;

        if (PortType.HasFlag(EPortType.InputToArtNet))
        {
            if (input is Universe inputUniverse)
                InputPortAddress = new PortAddress(artPollReply.Net, artPollReply.Subnet, inputUniverse);
            else if (input is Address inputAddress)
                InputPortAddress = new PortAddress(artPollReply.Net, inputAddress);
        }
        else
            InputPortAddress = null;
        seen();
    }
    private void addControllerRdmUID(PortAddress portAddress, byte bindIndex, UID rdmuid)
    {
        if (knownControllerRDMUIDs.TryGetValue(rdmuid, out RDMUID_ReceivedBag bag))
            bag.Seen(portAddress, bindIndex);
        else
        {
            bag = new RDMUID_ReceivedBag(portAddress, bindIndex, rdmuid) { Events = events };
            if (knownControllerRDMUIDs.TryAdd(rdmuid, bag))
                Logger.LogTrace($"{IpAddress}#{BindIndex} Cached Controller UID: {bag.Uid}");
        }
        KnownControllerRDMUIDs = knownControllerRDMUIDs.Values.ToList().AsReadOnly();
    }
    internal void AddResponderRdmUIDs(PortAddress portAddress, byte bindIndex, params UID[] rdmuids)
    {
        if (rdmuids.Length == 0)
            return;

        foreach (UID rdmuid in rdmuids)
        {
            // no device: an empty UID (e.g. a ToD padded with zeros) or a broadcast UID
            if (!rdmuid.IsValidDeviceUID)
                continue;
            if (knownResponderRDMUIDs.TryGetValue(rdmuid, out RDMUID_ReceivedBag bag))
                bag.Seen(portAddress, bindIndex);
            else
            {
                bag = new RDMUID_ReceivedBag(portAddress, bindIndex, rdmuid) { Events = events };
                if (knownResponderRDMUIDs.TryAdd(rdmuid, bag))
                {
                    RdmUidAdded?.Invoke(bag);
                    EventDispatcher.Raise(events, () => RDMUIDReceived?.InvokeFailSafe(this, bag));
                    Logger.LogTrace($"{IpAddress}#{BindIndex} Cached Responder UID: {bag.Uid}");
                }
            }
        }
        KnownResponderRDMUIDs = knownResponderRDMUIDs.Values.ToList().AsReadOnly();
    }
    /// <summary>
    /// A ToD that is complete in one packet was received: the responders on this Port-Address that are not in it are gone (e.g. a
    /// wireless receiver that went over to the transmitter of another node), so no request goes here for them any more.
    /// </summary>
    internal void RemoveResponderRdmUIDsNotIn(PortAddress portAddress, IReadOnlyCollection<UID> rdmuids)
    {
        bool removed = false;
        foreach (var entry in knownResponderRDMUIDs.Where(kv => kv.Value.PortAddress == portAddress && !rdmuids.Contains(kv.Key)).ToList())
            if (knownResponderRDMUIDs.TryRemove(entry.Key, out var bag))
            {
                removed = true;
                RdmUidRemoved?.Invoke(bag); // keep the RemoteClient's aggregated list in sync
            }
        if (removed)
            KnownResponderRDMUIDs = knownResponderRDMUIDs.Values.ToList().AsReadOnly();
    }
    /// <summary>An empty ToD (TodFull with UidTotal 0) was received: no responders left on this Port-Address.</summary>
    internal void ClearResponderRdmUIDs(PortAddress portAddress)
    {
        bool removed = false;
        foreach (var entry in knownResponderRDMUIDs.Where(kv => kv.Value.PortAddress == portAddress).ToList())
            if (knownResponderRDMUIDs.TryRemove(entry.Key, out var bag))
            {
                removed = true;
                RdmUidRemoved?.Invoke(bag); // keep the RemoteClient's aggregated list in sync
            }
        if (removed)
            KnownResponderRDMUIDs = knownResponderRDMUIDs.Values.ToList().AsReadOnly();
    }
    public void RemoveOutdatedRdmUIDs()
    {
        var outdated = knownResponderRDMUIDs.Where(uid => uid.Value.Timouted()).ToList();
        bool removed = false;
        foreach (var remove in outdated)
            removed |= knownResponderRDMUIDs.TryRemove(remove.Key, out _);
        if (removed)
            KnownResponderRDMUIDs = knownResponderRDMUIDs.Values.ToList().AsReadOnly();
    }
    public UID[] GetReceivedRDMUIDs()
    {
        return KnownResponderRDMUIDs.Where(k => !k.Timouted()).Select(k => k.Uid).ToArray();
    }

    internal void ProcessArtRDM(ArtRDM artRDM)
    {
        if (!artRDM.RDMMessage.Command.HasFlag(ERDM_Command.RESPONSE))
        {
            if (artRDM.Source.IsValidDeviceUID)
                addControllerRdmUID(artRDM.PortAddress, 0, artRDM.Source);

            return;
        }
        if (!KnownResponderRDMUIDs.Any(k => k.Uid.Equals(artRDM.Source)))
            return;

        seen();
    }

    public override string ToString()
    {
        return $"{nameof(RemoteClientPort)}: {IpAddress}#{BindIndex},{PortIndex}";
    }
}