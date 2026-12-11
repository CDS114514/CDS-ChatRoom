namespace CDS_ChatRoom.Protocol.Packets;

public sealed class ChatPacket : IPacket
{
    public const byte Id = PacketIds.Chat;

    public ChatPacket(long timestamp, uint senderUid, string content)
    {
        ArgumentNullException.ThrowIfNull(content);

        Timestamp = timestamp;
        SenderUid = senderUid;
        Content = content;
    }

    public byte PacketId => Id;

    public long Timestamp { get; }

    public uint SenderUid { get; }

    public string Content { get; }

    public static ChatPacket FromClient(string content)
    {
        return new ChatPacket(0, 0, content);
    }

    public static ChatPacket FromServer(long timestamp, uint senderUid, string content)
    {
        return new ChatPacket(timestamp, senderUid, content);
    }
}
