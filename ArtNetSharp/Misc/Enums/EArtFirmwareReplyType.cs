namespace ArtNetSharp
{
    /// <summary>The Type of an <see cref="ArtFirmwareReply"/>; used for firmware and UBEA uploads.</summary>
    public enum EArtFirmwareReplyType : byte
    {
        /// <summary>The last packet was received successfully.</summary>
        FirmBlockGood = 0x00,
        /// <summary>All firmware was received successfully.</summary>
        FirmAllGood = 0x01,
        /// <summary>The firmware upload failed (all error conditions).</summary>
        FirmFail = 0xff,
    }
}
