namespace CDS_ChatRoom.Protocol;

public static class PacketIds
{
    public const byte Login = 0x01;
    public const byte Heartbeat = 0x02;
    public const byte Chat = 0x03;
    public const byte User = 0x04;
    public const byte NameUpdate = 0x05;
    public const byte Disconnect = 0x06;
}
