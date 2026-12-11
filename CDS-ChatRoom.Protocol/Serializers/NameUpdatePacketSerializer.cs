using CDS_ChatRoom.Protocol.Packets;

namespace CDS_ChatRoom.Protocol.Serialization;

public sealed class NameUpdatePacketSerializer : PacketSerializer<NameUpdatePacket>
{
    public override byte PacketId => PacketIds.NameUpdate;

    public override void Serialize(PacketWriter writer, NameUpdatePacket packet)
    {
        writer.WriteString(packet.Nickname);
    }

    public override NameUpdatePacket Deserialize(PacketReader reader)
    {
        return new NameUpdatePacket(reader.ReadString());
    }
}
