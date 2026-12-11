using CDS_ChatRoom.Protocol.Packets;

namespace CDS_ChatRoom.Protocol.Serialization;

public sealed class LoginPacketSerializer : PacketSerializer<LoginPacket>
{
    public override byte PacketId => PacketIds.Login;

    public override void Serialize(PacketWriter writer, LoginPacket packet)
    {
        writer.WriteString(packet.Jwt);
    }

    public override LoginPacket Deserialize(PacketReader reader)
    {
        return new LoginPacket(reader.ReadString());
    }
}
