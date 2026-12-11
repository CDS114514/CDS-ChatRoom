namespace CDS_ChatRoom.Protocol.Packets;

public sealed class NameUpdatePacket : IPacket
{
    public const byte Id = PacketIds.NameUpdate;

    public NameUpdatePacket(string nickname)
    {
        ArgumentNullException.ThrowIfNull(nickname);
        Nickname = nickname;
    }

    public byte PacketId => Id;

    public string Nickname { get; }
}
