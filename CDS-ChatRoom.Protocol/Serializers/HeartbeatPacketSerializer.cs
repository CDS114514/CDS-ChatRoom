using CDS_ChatRoom.Protocol.Packets;

namespace CDS_ChatRoom.Protocol.Serialization;

public sealed class HeartbeatPacketSerializer : PacketSerializer<HeartbeatPacket>
{
    public override byte PacketId => PacketIds.Heartbeat;

    public override void Serialize(PacketWriter writer, HeartbeatPacket packet)
    {
        writer.WriteByte((byte)packet.Kind);
    }

    public override HeartbeatPacket Deserialize(PacketReader reader)
    {
        byte value = reader.ReadByte();

        if (value != (byte)HeartbeatKind.Ping &&
            value != (byte)HeartbeatKind.Pong)
        {
            throw new ProtocolException($"未知 HEARTBEAT 类型：0x{value:X2}。");
        }

        return new HeartbeatPacket((HeartbeatKind)value);
    }
}
