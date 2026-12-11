using CDS_ChatRoom.Protocol.Packets;

namespace CDS_ChatRoom.Protocol.Serialization;

public sealed class DisconnectPacketSerializer : PacketSerializer<DisconnectPacket>
{
    public override byte PacketId => PacketIds.Disconnect;

    public override void Serialize(PacketWriter writer, DisconnectPacket packet)
    {
        writer.WriteString(packet.Reason);
    }

    public override DisconnectPacket Deserialize(PacketReader reader)
    {
        return new DisconnectPacket(reader.ReadString());
    }
}
