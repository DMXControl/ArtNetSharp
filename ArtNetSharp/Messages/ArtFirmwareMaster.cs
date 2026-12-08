using System;
using System.Linq;

namespace ArtNetSharp
{
    /// <summary>
    /// One block of a firmware (or UBEA) upload to a node, sent unicast to the node's IP; the node acknowledges every block with an
    /// <see cref="ArtFirmwareReply"/>. The data block holds 512 words (hi byte first); its meaning is manufacturer specific.
    /// </summary>
#pragma warning disable CS0659 // Typ überschreibt Object.Equals(object o), überschreibt jedoch nicht Object.GetHashCode()
    public sealed class ArtFirmwareMaster : AbstractArtPacket
#pragma warning restore CS0659 // Typ überschreibt Object.Equals(object o), überschreibt jedoch nicht Object.GetHashCode()
    {
        /// <summary>The size of the data block in bytes (512 words).</summary>
        public const int DataLength = 1024;
        private const int DataOffset = 40;

        public override sealed EOpCodes OpCode => EOpCodes.OpFirmwareMaster;
        protected override sealed ushort PacketMinLength => DataOffset + DataLength;

        public readonly EArtFirmwareMasterType Type;
        /// <summary>Counts the consecutive blocks of the upload, starting at 0 with the first packet.</summary>
        public readonly byte BlockId;
        /// <summary>The total number of words (Int16) of the upload (firmware plus header), the file size in words.</summary>
        public readonly uint FirmwareLength;
        /// <summary>The data block, always <see cref="DataLength"/> bytes; a shorter block is null packed.</summary>
        public readonly byte[] Data;

        public ArtFirmwareMaster(in EArtFirmwareMasterType type,
            in byte blockId,
            in uint firmwareLength,
            in byte[] data,
            in ushort protocolVersion = Constants.PROTOCOL_VERSION)
            : base(protocolVersion)
        {
            if (data == null)
                throw new ArgumentNullException(nameof(data));
            if (data.Length > DataLength)
                throw new ArgumentOutOfRangeException(nameof(data), $"A firmware block holds at most {DataLength} bytes.");
            Type = type;
            BlockId = blockId;
            FirmwareLength = firmwareLength;
            Data = new byte[DataLength];
            Array.Copy(data, Data, data.Length);
        }
        public ArtFirmwareMaster(in byte[] packet) : base(packet)
        {
            Type = (EArtFirmwareMasterType)packet[14];
            BlockId = packet[15];
            FirmwareLength = (uint)(packet[16] << 24 | packet[17] << 16 | packet[18] << 8 | packet[19]);
            Data = new byte[DataLength];
            Array.Copy(packet, DataOffset, Data, 0, DataLength);
        }

        protected sealed override void fillPacket(ref byte[] p)
        {
            //p[12] = 0 // Filler 1
            //p[13] = 0 // Filler 2
            p[14] = (byte)Type;
            p[15] = BlockId;
            p[16] = (byte)(FirmwareLength >> 24);
            p[17] = (byte)(FirmwareLength >> 16);
            p[18] = (byte)(FirmwareLength >> 8);
            p[19] = (byte)FirmwareLength;
            //p[20..39] = 0 // Spare
            Array.Copy(Data, 0, p, DataOffset, DataLength);
        }

        public override bool Equals(object obj)
        {
            return base.Equals(obj)
                && obj is ArtFirmwareMaster other
                && Type == other.Type
                && BlockId == other.BlockId
                && FirmwareLength == other.FirmwareLength
                && Data.SequenceEqual(other.Data);
        }

        public override string ToString()
        {
            return $"{nameof(ArtFirmwareMaster)}: Type: {Type}, BlockId: {BlockId}, FirmwareLength: {FirmwareLength} words";
        }
    }
}
