namespace CDS_ChatRoom.Protocol.Serialization;

public interface IPacketSerializer
{
    byte PacketId { get; }

    void Serialize(PacketWriter writer, IPacket packet);

    IPacket Deserialize(PacketReader reader);
}
