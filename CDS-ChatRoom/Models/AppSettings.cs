namespace CDS_ChatRoom.Models;

public sealed class AppSettings
{
    public const string DefaultServerAddress = "http://127.0.0.1";
    public const int DefaultHttpApiPort = 8080;
    public const int DefaultChatTcpPort = 9000;

    public string ServerAddress { get; set; } = DefaultServerAddress;

    public int HttpApiPort { get; set; } = DefaultHttpApiPort;

    public int ChatTcpPort { get; set; } = DefaultChatTcpPort;
}
