using CDS_ChatRoom.Protocol.Packets;

namespace CDS_ChatRoom.Protocol.Serialization;

public sealed class ChatPacketSerializer : PacketSerializer<ChatPacket>
{
    public override byte PacketId => PacketIds.Chat;

    public override void Serialize(PacketWriter writer, ChatPacket packet)
    {
        writer.WriteInt64(packet.Timestamp);
        writer.WriteUInt32(packet.SenderUid);
        writer.WriteString(packet.Content);
    }

    public override ChatPacket Deserialize(PacketReader reader)
    {
        long timestamp = reader.ReadInt64();
        uint senderUid = reader.ReadUInt32();
        string content = reader.ReadString();

        return new ChatPacket(timestamp, senderUid, content);
    }
}
