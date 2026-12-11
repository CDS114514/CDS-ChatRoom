namespace CDS_ChatRoom.Protocol.Packets;

public enum HeartbeatKind : byte
{
    Ping = 0x01,
    Pong = 0x02
}

public sealed class HeartbeatPacket : IPacket
{
    public const byte Id = PacketIds.Heartbeat;

    public HeartbeatPacket(HeartbeatKind kind)
    {
        if (kind is not (HeartbeatKind.Ping or HeartbeatKind.Pong))
        {
            throw new ArgumentOutOfRangeException(nameof(kind));
        }

        Kind = kind;
    }

    public byte PacketId => Id;

    public HeartbeatKind Kind { get; }

    public static HeartbeatPacket Ping { get; } = new(HeartbeatKind.Ping);

    public static HeartbeatPacket Pong { get; } = new(HeartbeatKind.Pong);
}
