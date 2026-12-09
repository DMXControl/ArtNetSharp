using System;

namespace ArtNetSharp.Misc
{
    /// <summary>
    /// An ArtDmx was received, whatever its Port-Address (also when this instance has no output port for it), e.g. to monitor the
    /// universes of the network. <see cref="Data"/> is a copy of the received slots.
    /// </summary>
    public class ArtDMXReceivedEventArgs : EventArgs
    {
        public readonly PortAddress PortAddress;
        public readonly IPv4Address Source;
        public readonly byte Physical;
        public readonly byte Sequence;
        public readonly byte[] Data;

        public ArtDMXReceivedEventArgs(PortAddress portAddress, IPv4Address source, byte physical, byte sequence, byte[] data)
        {
            PortAddress = portAddress;
            Source = source;
            Physical = physical;
            Sequence = sequence;
            Data = data;
        }
    }
}
