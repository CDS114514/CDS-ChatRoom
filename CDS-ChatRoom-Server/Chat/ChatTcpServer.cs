using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using CDS_ChatRoom.Protocol;
using CDS_ChatRoom.Protocol.Packets;
using CDS_ChatRoom.Protocol.Serialization;
using CDS_ChatRoom_Server.Accounts;
using CDS_ChatRoom_Server.Auth;

namespace CDS_ChatRoom_Server.Chat;

public sealed class ChatTcpServer
{
    private const int LoginTimeoutSeconds = 10;
    private const int SessionReadTimeoutMilliseconds = 75_000;
    private const int MaxNicknameLength = 32;

    private readonly int _port;
    private readonly AccountStore _accounts;
    private readonly PacketCodec _codec = PacketCodec.Default;
    private readonly object _onlineLock = new();
    private readonly Dictionary<uint, ChatClient> _online = new();

    public ChatTcpServer(int port, AccountStore accounts)
    {
        _port = port;
        _accounts = accounts;
    }

    public async Task RunAsync(CancellationToken cancellationToken = default)
    {
        var listener = new TcpListener(IPAddress.Any, _port);
        listener.Start();

        Console.WriteLine($"聊天 TCP 已启动：tcp://0.0.0.0:{_port}");

        try
        {
            while (!cancellationToken.IsCancellationRequested)
            {
                TcpClient client;

                try
                {
                    client = await listener.AcceptTcpClientAsync(cancellationToken);
                }
                catch (OperationCanceledException)
                {
                    break;
                }
                catch (SocketException) when (cancellationToken.IsCancellationRequested)
                {
                    break;
                }

                _ = HandleClientAsync(client, cancellationToken);
            }
        }
        finally
        {
            listener.Stop();
            CloseAllClients();
        }
    }

    private async Task HandleClientAsync(TcpClient tcpClient, CancellationToken serverToken)
    {
        using (tcpClient)
        {
            ChatClient? chatClient = null;

            try
            {
                tcpClient.NoDelay = true;

                NetworkStream stream = tcpClient.GetStream();

                // 登录握手阶段最多静默等待 10 秒。
                stream.ReadTimeout = LoginTimeoutSeconds * 1000;

                using var reader = new PacketReader(stream);

                IPacket firstPacket;

                try
                {
                    firstPacket = await ReadPacketAsync(reader, serverToken)
                        .WaitAsync(TimeSpan.FromSeconds(LoginTimeoutSeconds), serverToken);
                }
                catch (TimeoutException)
                {
                    await TrySendDisconnectAsync(stream, "登录超时", serverToken);
                    return;
                }
                catch (ProtocolException)
                {
                    await TrySendDisconnectAsync(stream, "协议错误", serverToken);
                    return;
                }
                catch (Exception ex) when (IsConnectionException(ex))
                {
                    return;
                }

                if (firstPacket is not LoginPacket loginPacket)
                {
                    await TrySendDisconnectAsync(stream, "请先发送 LOGIN 包", serverToken);
                    return;
                }

                if (!JwtService.TryValidate(loginPacket.Jwt, out JwtClaims? claims, out _) ||
                    claims == null)
                {
                    await TrySendDisconnectAsync(stream, "登录凭证无效", serverToken);
                    return;
                }

                AccountRecord? account = _accounts.FindByUid(claims.Uid);

                if (account == null ||
                    !string.Equals(account.Nickname, claims.Username, StringComparison.Ordinal))
                {
                    await TrySendDisconnectAsync(
                        stream,
                        "用户名或 UID 不存在，或二者不匹配",
                        serverToken);
                    return;
                }

                chatClient = new ChatClient(tcpClient, stream)
                {
                    Uid = claims.Uid,
                    Nickname = account.Nickname
                };

                bool added = false;

                lock (_onlineLock)
                {
                    if (!_online.ContainsKey(chatClient.Uid))
                    {
                        _online.Add(chatClient.Uid, chatClient);
                        added = true;
                    }
                }

                if (!added)
                {
                    await TrySendDisconnectAsync(stream, "该账号已在其他地方登录", serverToken);
                    return;
                }

                Console.WriteLine($"[连接] <{chatClient.Nickname}> UID={chatClient.Uid}");

                List<UserInfo> users = GetOnlineUsers();

                // 认证完成后再切到会话读超时，客户端每 30 秒发一次心跳。
                stream.ReadTimeout = SessionReadTimeoutMilliseconds;

                await chatClient.SendAsync(UserPacket.List(users), serverToken);
                await BroadcastAsync(
                    UserPacket.Add(new UserInfo(chatClient.Uid, chatClient.Nickname)),
                    exceptUid: chatClient.Uid,
                    serverToken);

                await ReadLoopAsync(chatClient, reader, serverToken);
            }
            catch (Exception ex) when (IsConnectionException(ex))
            {
                // 对端断开、网络中断、读超时等，走统一下线清理。
            }
            catch (ProtocolException)
            {
                if (chatClient != null)
                {
                    await TrySendDisconnectAsync(
                        chatClient.Stream,
                        "协议错误",
                        CancellationToken.None);
                }
            }
            finally
            {
                if (chatClient != null)
                {
                    await RemoveClientAsync(chatClient);
                }
            }
        }
    }

    private async Task ReadLoopAsync(
        ChatClient client,
        PacketReader reader,
        CancellationToken cancellationToken)
    {
        while (!cancellationToken.IsCancellationRequested)
        {
            IPacket packet;

            try
            {
                packet = await ReadPacketAsync(reader, cancellationToken);
            }
            catch (Exception ex) when (IsConnectionException(ex))
            {
                return;
            }
            catch (ProtocolException)
            {
                await TrySendDisconnectAsync(
                    client.Stream,
                    "协议错误",
                    CancellationToken.None);
                return;
            }

            switch (packet)
            {
                case HeartbeatPacket heartbeat:
                    if (heartbeat.Kind == HeartbeatKind.Ping)
                    {
                        await client.SendAsync(HeartbeatPacket.Pong, cancellationToken);
                    }

                    break;

                case ChatPacket chat:
                    if (chat.Content.Length > 0)
                    {
                        Console.WriteLine($"[聊天] <{client.Nickname}>{chat.Content}");

                        ChatPacket broadcast = ChatPacket.FromServer(
                            DateTimeOffset.UtcNow.ToUnixTimeSeconds(),
                            client.Uid,
                            chat.Content);

                        await BroadcastAsync(broadcast, exceptUid: null, cancellationToken);
                    }

                    break;

                case NameUpdatePacket nameUpdate:
                    await HandleNameUpdateAsync(client, nameUpdate.Nickname, cancellationToken);
                    break;

                case DisconnectPacket:
                    return;

                case LoginPacket:
                    await TrySendDisconnectAsync(
                        client.Stream,
                        "不能重复发送 LOGIN 包",
                        CancellationToken.None);
                    return;
            }
        }
    }

    private async Task HandleNameUpdateAsync(
        ChatClient client,
        string requestedNickname,
        CancellationToken cancellationToken)
    {
        string oldNickname = client.Nickname;
        string nickname = requestedNickname.Trim();

        if (nickname.Length == 0 || nickname.Length > MaxNicknameLength)
        {
            Console.WriteLine(
                $"[改名失败] <{oldNickname}> -> <{nickname}> UID={client.Uid} 原因=昵称长度非法");

            // 协议没有单独的失败包，客户端 5 秒收不到自己的 NAMEUPDATE 就算失败。
            return;
        }

        if (!_accounts.TryUpdateNickname(client.Uid, nickname, out string? error))
        {
            Console.WriteLine(
                $"[改名失败] <{oldNickname}> -> <{nickname}> UID={client.Uid} 原因={error}");
            return;
        }

        client.Nickname = nickname;

        Console.WriteLine(
            $"[改名] <{oldNickname}> -> <{nickname}> UID={client.Uid}");

        await BroadcastAsync(
            UserPacket.NameUpdate(client.Uid, nickname),
            exceptUid: null,
            cancellationToken);
    }

    private List<UserInfo> GetOnlineUsers()
    {
        lock (_onlineLock)
        {
            return _online.Values
                .OrderBy(client => client.Uid)
                .Select(client => new UserInfo(client.Uid, client.Nickname))
                .ToList();
        }
    }

    public async Task DisconnectUserAsync(
        uint uid,
        string reason,
        CancellationToken cancellationToken = default)
    {
        ChatClient? client;

        lock (_onlineLock)
        {
            _online.TryGetValue(uid, out client);
        }

        if (client == null)
        {
            return;
        }

        await TrySendDisconnectAsync(client.Stream, reason, cancellationToken);
        await RemoveClientAsync(client);
    }

    private async Task BroadcastAsync(
        IPacket packet,
        uint? exceptUid,
        CancellationToken cancellationToken)
    {
        List<ChatClient> targets;

        lock (_onlineLock)
        {
            targets = _online.Values
                .Where(client => exceptUid == null || client.Uid != exceptUid.Value)
                .ToList();
        }

        foreach (ChatClient target in targets)
        {
            try
            {
                await target.SendAsync(packet, cancellationToken);
            }
            catch (Exception ex) when (IsConnectionException(ex))
            {
                // 目标连接已断，由它自己的读循环清理。
            }
        }
    }

    private async Task RemoveClientAsync(ChatClient client)
    {
        bool removed = false;

        lock (_onlineLock)
        {
            if (_online.TryGetValue(client.Uid, out ChatClient? existing) &&
                ReferenceEquals(existing, client))
            {
                _online.Remove(client.Uid);
                removed = true;
            }
        }

        client.Close();

        if (removed)
        {
            Console.WriteLine($"[断开] <{client.Nickname}> UID={client.Uid}");

            try
            {
                await BroadcastAsync(
                    UserPacket.Remove(client.Uid),
                    exceptUid: null,
                    CancellationToken.None);
            }
            catch (Exception ex) when (IsConnectionException(ex))
            {
                // 服务端退出或连接已断开，忽略。
            }
        }
    }

    private void CloseAllClients()
    {
        List<ChatClient> clients;

        lock (_onlineLock)
        {
            clients = _online.Values.ToList();
            _online.Clear();
        }

        foreach (ChatClient client in clients)
        {
            Console.WriteLine(
                $"[断开] <{client.Nickname}> UID={client.Uid} (服务器关闭)");
            client.Close();
        }
    }

    private Task<IPacket> ReadPacketAsync(
        PacketReader reader,
        CancellationToken cancellationToken)
    {
        return Task.Run(() => _codec.Deserialize(reader), cancellationToken);
    }

    private async Task TrySendDisconnectAsync(
        NetworkStream stream,
        string reason,
        CancellationToken cancellationToken)
    {
        try
        {
            byte[] data = _codec.Serialize(new DisconnectPacket(reason));
            await stream.WriteAsync(data, cancellationToken);
        }
        catch
        {
            // 对端已经断开时忽略。
        }
    }

    private static bool IsConnectionException(Exception ex)
    {
        return ex is IOException
            or SocketException
            or ObjectDisposedException
            or OperationCanceledException;
    }

    private sealed class ChatClient
    {
        private readonly SemaphoreSlim _sendLock = new(1, 1);

        public ChatClient(TcpClient tcpClient, NetworkStream stream)
        {
            TcpClient = tcpClient;
            Stream = stream;
        }

        public TcpClient TcpClient { get; }

        public NetworkStream Stream { get; }

        public uint Uid { get; set; }

        public string Nickname { get; set; } = string.Empty;

        public async Task SendAsync(IPacket packet, CancellationToken cancellationToken)
        {
            byte[] data = PacketCodec.Default.Serialize(packet);

            await _sendLock.WaitAsync(cancellationToken);

            try
            {
                await Stream.WriteAsync(data, cancellationToken);
            }
            finally
            {
                _sendLock.Release();
            }
        }

        public void Close()
        {
            try
            {
                TcpClient.Close();
            }
            catch
            {
                // 忽略关闭异常。
            }
        }
    }
}
