using System.Buffers.Binary;

namespace AutoTreasureHunt;

// The reference sender uses the zeroed transport header for these event packets.
internal static class SoloTreeEventPackets
{
    internal static byte[] BuildAction(byte subtype, uint? parameter) => Build(0x0119, subtype, parameter);

    internal static byte[] BuildComplete() => Build(0x01A6, 0, null);

    private static byte[] Build(ushort opcode, byte subtype, uint? parameter)
    {
        var packet = new byte[52];
        BinaryPrimitives.WriteUInt16LittleEndian(packet.AsSpan(0, 2), opcode);
        BinaryPrimitives.WriteUInt32LittleEndian(packet.AsSpan(8, 4), 32);
        BinaryPrimitives.WriteUInt32LittleEndian(packet.AsSpan(32, 4), 0x00240006);
        BinaryPrimitives.WriteUInt16LittleEndian(packet.AsSpan(36, 2), 14);
        packet[38] = subtype;
        packet[39] = parameter.HasValue ? (byte)1 : (byte)0;
        if (parameter.HasValue)
            BinaryPrimitives.WriteUInt32LittleEndian(packet.AsSpan(40, 4), parameter.Value);
        return packet;
    }
}
