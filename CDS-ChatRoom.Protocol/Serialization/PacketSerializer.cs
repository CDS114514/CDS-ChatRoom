namespace CDS_ChatRoom.Protocol.Serialization;

public abstract class PacketSerializer<T> : IPacketSerializer
    where T : IPacket
{
    public abstract byte PacketId { get; }

    public abstract void Serialize(PacketWriter writer, T packet);

    public abstract T Deserialize(PacketReader reader);

    void IPacketSerializer.Serialize(PacketWriter writer, IPacket packet)
    {
        if (packet is not T typedPacket)
        {
            throw new ArgumentException(
                $"序列化器 {GetType().Name} 不支持 {packet.GetType().Name}。",
                nameof(packet));
        }

        Serialize(writer, typedPacket);
    }

    IPacket IPacketSerializer.Deserialize(PacketReader reader)
    {
        return Deserialize(reader);
    }
}
