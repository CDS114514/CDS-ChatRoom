namespace CDS_ChatRoom.Protocol.Packets;

public sealed class DisconnectPacket : IPacket
{
    public const byte Id = PacketIds.Disconnect;

    public DisconnectPacket(string reason)
    {
        ArgumentNullException.ThrowIfNull(reason);
        Reason = reason;
    }

    public byte PacketId => Id;

    public string Reason { get; }

    public static DisconnectPacket ClientLeave => new(string.Empty);
}
