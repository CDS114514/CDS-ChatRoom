using System.Text;

namespace CDS_ChatRoom.Protocol.Serialization;

public sealed class PacketReader : IDisposable
{
    private readonly BinaryReader _reader;
    private readonly Stream _stream;

    public PacketReader(Stream stream)
    {
        ArgumentNullException.ThrowIfNull(stream);

        _stream = stream;
        _reader = new BinaryReader(stream, Encoding.UTF8, leaveOpen: true);
    }

    public int Remaining => checked((int)(_stream.Length - _stream.Position));

    public bool CanSeek => _stream.CanSeek;

    public byte ReadByte()
    {
        return _reader.ReadByte();
    }

    public ushort ReadUInt16()
    {
        return _reader.ReadUInt16();
    }

    public uint ReadUInt32()
    {
        return _reader.ReadUInt32();
    }

    public long ReadInt64()
    {
        return _reader.ReadInt64();
    }

    public string ReadString()
    {
        ushort length = ReadUInt16();

        if (CanSeek && length > Remaining)
        {
            throw new ProtocolException(
                $"字符串长度 {length} 超过剩余可读字节数 {Remaining}。");
        }

        byte[] bytes = _reader.ReadBytes(length);

        if (bytes.Length != length)
        {
            throw new ProtocolException("读取字符串内容时数据不足。");
        }

        return Encoding.UTF8.GetString(bytes);
    }

    public void Dispose()
    {
        _reader.Dispose();
    }
}
