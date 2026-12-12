using System.Collections.Concurrent;

namespace ArtNetSharp.Communication;

/// <summary>
/// The format of the RDM packet in ArtRdm a node takes. Art-Net 4 sends it without the start code; some nodes (e.g. Robe fixtures)
/// take and send it only with the start code 0xCC first and ignore an ArtRdm without it.
/// The format of a node is learned from every ArtRdm it sends. Until then the Art-Net 4 format is used, and a node that left
/// <see cref="UnansweredBeforeSwitch"/> requests in a row unanswered is tried in the other format. A node that answered once
/// keeps its format.
/// </summary>
internal sealed class RdmStartCodeFormats
{
    /// <summary>Requests in a row without an answer before the other format is tried.</summary>
    internal const int UnansweredBeforeSwitch = 2;

    private sealed class State
    {
        public bool StartCode;
        public bool Confirmed;
        public int Unanswered;
    }

    private readonly ConcurrentDictionary<IPv4Address, State> states = new();

    /// <summary>
    /// Whether an ArtRdm to <paramref name="ip"/> carries the start code. A request counts as unanswered until the node sends
    /// an ArtRdm (<see cref="Received"/>).
    /// </summary>
    public bool IncludeStartCode(IPv4Address ip, bool isRequest)
    {
        var state = states.GetOrAdd(ip, _ => new State());
        lock (state)
        {
            if (isRequest && !state.Confirmed && ++state.Unanswered > UnansweredBeforeSwitch)
            {
                state.StartCode = !state.StartCode;
                state.Unanswered = 1;
            }
            return state.StartCode;
        }
    }

    /// <summary>The node at <paramref name="ip"/> sent an ArtRdm: its format is known from now on.</summary>
    public void Received(IPv4Address ip, bool startCode)
    {
        var state = states.GetOrAdd(ip, _ => new State());
        lock (state)
        {
            state.StartCode = startCode;
            state.Confirmed = true;
            state.Unanswered = 0;
        }
    }

    /// <summary>The format the node at <paramref name="ip"/> answered in; <c>null</c> while it has not sent an ArtRdm.</summary>
    public bool? Known(IPv4Address ip) => states.TryGetValue(ip, out var state) && state.Confirmed ? state.StartCode : null;
}
