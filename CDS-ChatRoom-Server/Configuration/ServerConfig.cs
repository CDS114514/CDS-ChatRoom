namespace CDS_ChatRoom_Server.Configuration;

public sealed class ServerConfig
{
    public int HttpApiPort { get; set; } = 8080;

    public int ChatTcpPort { get; set; } = 9000;

    public void Validate()
    {
        if (HttpApiPort is < 1 or > 65535)
        {
            throw new InvalidDataException($"HTTP API 端口无效：{HttpApiPort}");
        }

        if (ChatTcpPort is < 1 or > 65535)
        {
            throw new InvalidDataException($"聊天 TCP 端口无效：{ChatTcpPort}");
        }

        if (HttpApiPort == ChatTcpPort)
        {
            throw new InvalidDataException("HTTP API 端口和聊天 TCP 端口不能相同。");
        }
    }
}
