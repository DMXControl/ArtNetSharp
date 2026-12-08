using System;
using System.Linq;

namespace ArtNetSharp
{
    /// <summary>The acknowledgement of a node for each <see cref="ArtFirmwareMaster"/>, sent unicast to the controller.</summary>
#pragma warning disable CS0659 // Typ überschreibt Object.Equals(object o), überschreibt jedoch nicht Object.GetHashCode()
    public sealed class ArtFirmwareReply : AbstractArtPacket
#pragma warning restore CS0659 // Typ überschreibt Object.Equals(object o), überschreibt jedoch nicht Object.GetHashCode()
    {
        /// <summary>The size of the spare field in bytes.</summary>
        public const int SpareLength = 21;
        private const int SpareOffset = 15;

        public override sealed EOpCodes OpCode => EOpCodes.OpFirmwareReply;
        protected override sealed ushort PacketMinLength => SpareOffset + SpareLength;

        public readonly EArtFirmwareReplyType Type;
        /// <summary>
        /// The spare field, <see cref="SpareLength"/> bytes. The specification has the node set it to zero; some manufacturers report
        /// the state of their upload here (e.g. the id of the acknowledged block).
        /// </summary>
        public readonly byte[] Spare;

        public ArtFirmwareReply(in EArtFirmwareReplyType type,
            in byte[] spare = null,
            in ushort protocolVersion = Constants.PROTOCOL_VERSION)
            : base(protocolVersion)
        {
            if (spare != null && spare.Length > SpareLength)
                throw new ArgumentOutOfRangeException(nameof(spare), $"The spare field holds at most {SpareLength} bytes.");
            Type = type;
            Spare = new byte[SpareLength];
            if (spare != null)
                Array.Copy(spare, Spare, spare.Length);
        }
        public ArtFirmwareReply(in byte[] packet) : base(packet)
        {
            Type = (EArtFirmwareReplyType)packet[14];
            Spare = new byte[SpareLength];
            Array.Copy(packet, SpareOffset, Spare, 0, SpareLength);
        }

        protected sealed override void fillPacket(ref byte[] p)
        {
            //p[12] = 0 // Filler 1
            //p[13] = 0 // Filler 2
            p[14] = (byte)Type;
            Array.Copy(Spare, 0, p, SpareOffset, SpareLength);
        }

        public override bool Equals(object obj)
        {
            return base.Equals(obj)
                && obj is ArtFirmwareReply other
                && Type == other.Type
                && Spare.SequenceEqual(other.Spare);
        }

        public override string ToString()
        {
            return $"{nameof(ArtFirmwareReply)}: Type: {Type}";
        }
    }
}
