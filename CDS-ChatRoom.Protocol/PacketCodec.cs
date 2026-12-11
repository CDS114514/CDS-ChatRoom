using CDS_ChatRoom.Protocol.Serialization;

namespace CDS_ChatRoom.Protocol;

public sealed class PacketCodec
{
    private readonly Dictionary<byte, IPacketSerializer> _serializersById = new();
    private readonly Dictionary<Type, IPacketSerializer> _serializersByType = new();

    public static PacketCodec Default { get; } = CreateDefault();

    public static PacketCodec CreateDefault()
    {
        return new PacketCodec()
            .Register(new LoginPacketSerializer())
            .Register(new HeartbeatPacketSerializer())
            .Register(new ChatPacketSerializer())
            .Register(new UserPacketSerializer())
            .Register(new NameUpdatePacketSerializer())
            .Register(new DisconnectPacketSerializer());
    }

    public PacketCodec Register<T>(PacketSerializer<T> serializer)
        where T : IPacket
    {
        ArgumentNullException.ThrowIfNull(serializer);

        if (!_serializersById.TryAdd(serializer.PacketId, serializer))
        {
            throw new InvalidOperationException(
                $"包 ID 0x{serializer.PacketId:X2} 已注册。");
        }

        if (!_serializersByType.TryAdd(typeof(T), serializer))
        {
            throw new InvalidOperationException(
                $"包类型 {typeof(T).Name} 已注册。");
        }

        return this;
    }

    public byte[] Serialize(IPacket packet)
    {
        ArgumentNullException.ThrowIfNull(packet);

        if (!_serializersByType.TryGetValue(packet.GetType(), out IPacketSerializer? serializer))
        {
            throw new ProtocolException(
                $"没有为 {packet.GetType().Name} 注册序列化器。");
        }

        using var stream = new MemoryStream();

        using (var writer = new PacketWriter(stream))
        {
            writer.WriteByte(serializer.PacketId);
            serializer.Serialize(writer, packet);
            writer.Flush();
        }

        return stream.ToArray();
    }

    public IPacket Deserialize(ReadOnlySpan<byte> data)
    {
        if (data.Length == 0)
        {
            throw new ProtocolException("数据包为空。");
        }

        byte packetId = data[0];

        if (!_serializersById.TryGetValue(packetId, out IPacketSerializer? serializer))
        {
            throw new ProtocolException($"未知包 ID：0x{packetId:X2}。");
        }

        byte[] payload = data[1..].ToArray();

        using var stream = new MemoryStream(payload, writable: false);
        using var reader = new PacketReader(stream);

        IPacket packet;

        try
        {
            packet = serializer.Deserialize(reader);
        }
        catch (EndOfStreamException ex)
        {
            throw new ProtocolException("数据包内容长度不足。", ex);
        }

        if (stream.Position != stream.Length)
        {
            throw new ProtocolException(
                $"数据包末尾存在 {stream.Length - stream.Position} 字节多余数据。");
        }

        return packet;
    }

    public IPacket Deserialize(PacketReader reader)
    {
        ArgumentNullException.ThrowIfNull(reader);

        byte packetId = reader.ReadByte();

        if (!_serializersById.TryGetValue(packetId, out IPacketSerializer? serializer))
        {
            throw new ProtocolException($"未知包 ID：0x{packetId:X2}。");
        }

        return serializer.Deserialize(reader);
    }

    public bool TryDeserialize(
        ReadOnlySpan<byte> data,
        out IPacket? packet,
        out string? error)
    {
        try
        {
            packet = Deserialize(data);
            error = null;
            return true;
        }
        catch (ProtocolException ex)
        {
            packet = null;
            error = ex.Message;
            return false;
        }
        catch (Exception ex) when (ex is EndOfStreamException or IOException or ArgumentException)
        {
            packet = null;
            error = ex.Message;
            return false;
        }
    }
}
