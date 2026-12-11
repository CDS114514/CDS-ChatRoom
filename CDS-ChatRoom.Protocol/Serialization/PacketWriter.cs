using System.Text;

namespace CDS_ChatRoom.Protocol.Serialization;

public sealed class PacketWriter : IDisposable
{
    private readonly BinaryWriter _writer;

    public PacketWriter(Stream stream)
    {
        ArgumentNullException.ThrowIfNull(stream);
        _writer = new BinaryWriter(stream, Encoding.UTF8, leaveOpen: true);
    }

    public void WriteByte(byte value)
    {
        _writer.Write(value);
    }

    public void WriteUInt16(ushort value)
    {
        _writer.Write(value);
    }

    public void WriteUInt32(uint value)
    {
        _writer.Write(value);
    }

    public void WriteInt64(long value)
    {
        _writer.Write(value);
    }

    public void WriteString(string value)
    {
        ArgumentNullException.ThrowIfNull(value);

        byte[] bytes = Encoding.UTF8.GetBytes(value);

        if (bytes.Length > ushort.MaxValue)
        {
            throw new ProtocolException(
                $"字符串 UTF-8 长度超过 {ushort.MaxValue} 字节。");
        }

        _writer.Write((ushort)bytes.Length);
        _writer.Write(bytes);
    }

    public void Flush()
    {
        _writer.Flush();
    }

    public void Dispose()
    {
        _writer.Dispose();
    }
}
