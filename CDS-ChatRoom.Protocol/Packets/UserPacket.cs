namespace CDS_ChatRoom.Protocol.Packets;

public sealed record UserInfo(uint Uid, string Nickname);

public enum UserPacketFlag : byte
{
    List = 0x01,
    Add = 0x02,
    Remove = 0x03,
    NameUpdate = 0x04
}

public sealed class UserPacket : IPacket
{
    public const byte Id = PacketIds.User;

    private UserPacket(
        UserPacketFlag flag,
        IReadOnlyList<UserInfo>? users = null,
        UserInfo? user = null,
        uint uid = 0,
        string? nickname = null)
    {
        Flag = flag;
        Users = users ?? Array.Empty<UserInfo>();
        User = user;
        Uid = uid;
        Nickname = nickname;
    }

    public byte PacketId => Id;

    public UserPacketFlag Flag { get; }

    public IReadOnlyList<UserInfo> Users { get; }

    public UserInfo? User { get; }

    public uint Uid { get; }

    public string? Nickname { get; }

    public static UserPacket List(IReadOnlyList<UserInfo> users)
    {
        ArgumentNullException.ThrowIfNull(users);

        if (users.Count > ushort.MaxValue)
        {
            throw new ProtocolException(
                $"用户列表数量超过 {ushort.MaxValue}。");
        }

        return new UserPacket(UserPacketFlag.List, users: users.ToArray());
    }

    public static UserPacket Add(UserInfo user)
    {
        ArgumentNullException.ThrowIfNull(user);
        return new UserPacket(UserPacketFlag.Add, user: user);
    }

    public static UserPacket Remove(uint uid)
    {
        return new UserPacket(UserPacketFlag.Remove, uid: uid);
    }

    public static UserPacket NameUpdate(uint uid, string nickname)
    {
        ArgumentNullException.ThrowIfNull(nickname);
        return new UserPacket(UserPacketFlag.NameUpdate, uid: uid, nickname: nickname);
    }
}
