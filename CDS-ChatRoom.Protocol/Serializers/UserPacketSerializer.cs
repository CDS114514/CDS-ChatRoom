using CDS_ChatRoom.Protocol.Packets;

namespace CDS_ChatRoom.Protocol.Serialization;

public sealed class UserPacketSerializer : PacketSerializer<UserPacket>
{
    public override byte PacketId => PacketIds.User;

    public override void Serialize(PacketWriter writer, UserPacket packet)
    {
        writer.WriteByte((byte)packet.Flag);

        switch (packet.Flag)
        {
            case UserPacketFlag.List:
                if (packet.Users.Count > ushort.MaxValue)
                {
                    throw new ProtocolException(
                        $"用户列表数量超过 {ushort.MaxValue}。");
                }

                writer.WriteUInt16((ushort)packet.Users.Count);

                foreach (UserInfo user in packet.Users)
                {
                    WriteUser(writer, user);
                }

                break;

            case UserPacketFlag.Add:
                if (packet.User == null)
                {
                    throw new ProtocolException("USER ADD 包缺少用户信息。");
                }

                WriteUser(writer, packet.User);
                break;

            case UserPacketFlag.Remove:
                writer.WriteUInt32(packet.Uid);
                break;

            case UserPacketFlag.NameUpdate:
                if (packet.Nickname == null)
                {
                    throw new ProtocolException("USER NAMEUPDATE 包缺少昵称。");
                }

                writer.WriteUInt32(packet.Uid);
                writer.WriteString(packet.Nickname);
                break;

            default:
                throw new ProtocolException(
                    $"未知 USER flag：0x{(byte)packet.Flag:X2}。");
        }
    }

    public override UserPacket Deserialize(PacketReader reader)
    {
        byte flagValue = reader.ReadByte();

        return flagValue switch
        {
            (byte)UserPacketFlag.List => ReadList(reader),
            (byte)UserPacketFlag.Add => UserPacket.Add(ReadUser(reader)),
            (byte)UserPacketFlag.Remove => UserPacket.Remove(reader.ReadUInt32()),
            (byte)UserPacketFlag.NameUpdate => UserPacket.NameUpdate(
                reader.ReadUInt32(),
                reader.ReadString()),
            _ => throw new ProtocolException($"未知 USER flag：0x{flagValue:X2}。")
        };
    }

    private static UserPacket ReadList(PacketReader reader)
    {
        ushort count = reader.ReadUInt16();
        var users = new UserInfo[count];

        for (int i = 0; i < count; i++)
        {
            users[i] = ReadUser(reader);
        }

        return UserPacket.List(users);
    }

    private static void WriteUser(PacketWriter writer, UserInfo user)
    {
        writer.WriteUInt32(user.Uid);
        writer.WriteString(user.Nickname);
    }

    private static UserInfo ReadUser(PacketReader reader)
    {
        uint uid = reader.ReadUInt32();
        string nickname = reader.ReadString();
        return new UserInfo(uid, nickname);
    }
}
