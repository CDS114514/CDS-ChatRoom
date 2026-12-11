namespace CDS_ChatRoom.Protocol.Packets;

public sealed class LoginPacket : IPacket
{
    public const byte Id = PacketIds.Login;

    public LoginPacket(string jwt)
    {
        ArgumentNullException.ThrowIfNull(jwt);
        Jwt = jwt;
    }

    public byte PacketId => Id;

    public string Jwt { get; }
}
