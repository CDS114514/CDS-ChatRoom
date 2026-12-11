using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;
using CDS_ChatRoom.Protocol;
using CDS_ChatRoom.Protocol.Packets;
using CDS_ChatRoom.Protocol.Serialization;

namespace CDS_ChatRoom.Services;

public sealed class ChatService
{
    private const int HeartbeatIntervalSeconds = 30;
    private const int HeartbeatTimeoutSeconds = 5;
    private const int RenameTimeoutSeconds = 5;
    private const int InitialUserListTimeoutSeconds = 10;

    private readonly PacketCodec _codec = PacketCodec.Default;
    private readonly object _usersLock = new();
    private readonly Dictionary<uint, UserInfo> _users = new();
    private readonly SemaphoreSlim _sendLock = new(1, 1);

    private TcpClient? _tcpClient;
    private NetworkStream? _stream;
    private PacketReader? _reader;
    private CancellationTokenSource? _cts;
    private TaskCompletionSource<bool>? _pongCompletion;
    private TaskCompletionSource<bool>? _renameCompletion;
    private volatile bool _intentionalClose;
    private volatile bool _userListReceived;
    private int _disconnectedRaised;
    private bool _heartbeatStarted;

    public static ChatService Instance { get; } = new();

    public event Action<IReadOnlyList<UserInfo>>? UserListChanged;

    public event Action<ChatPacket>? ChatReceived;

    public event Action<string>? Disconnected;

    public bool IsConnected => _stream != null && !_intentionalClose;

    public IReadOnlyList<UserInfo> Users
    {
        get
        {
            lock (_usersLock)
            {
                return _users.Values
                    .OrderBy(user => user.Uid)
                    .ToArray();
            }
        }
    }

    public async Task<bool> ConnectAsync(CancellationToken cancellationToken = default)
    {
        _intentionalClose = true;
        CloseConnection(clearUsers: true);

        if (string.IsNullOrWhiteSpace(SessionService.Token))
        {
            return false;
        }

        var settings = SettingsService.Current;

        if (!Uri.TryCreate(settings.ServerAddress, UriKind.Absolute, out Uri? serverUri))
        {
            return false;
        }

        var tcpClient = new TcpClient();

        try
        {
            using var connectCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            connectCts.CancelAfter(TimeSpan.FromSeconds(10));

            await tcpClient.ConnectAsync(serverUri.Host, settings.ChatTcpPort, connectCts.Token);
            tcpClient.NoDelay = true;

            _tcpClient = tcpClient;
            _stream = tcpClient.GetStream();
            _reader = new PacketReader(_stream);
            _cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            _intentionalClose = false;
            _disconnectedRaised = 0;
            _heartbeatStarted = false;
            _userListReceived = false;

            _ = Task.Run(() => ReadLoopAsync(_cts.Token), _cts.Token);

            await SendAsync(new LoginPacket(SessionService.Token), _cts.Token);

            _ = WaitForInitialUserListAsync(_cts.Token);
            return true;
        }
        catch
        {
            _intentionalClose = true;
            CloseConnection(clearUsers: true);
            return false;
        }
    }

    public async Task<bool> SendChatAsync(string content)
    {
        if (string.IsNullOrWhiteSpace(content) || !IsConnected)
        {
            return false;
        }

        try
        {
            await SendAsync(ChatPacket.FromClient(content), CancellationToken.None)
                .WaitAsync(TimeSpan.FromSeconds(HeartbeatTimeoutSeconds));
            return true;
        }
        catch
        {
            RaiseDisconnected("发送消息失败，连接已断开");
            return false;
        }
    }

    public async Task<bool> SendNameUpdateAsync(string nickname)
    {
        if (string.IsNullOrWhiteSpace(nickname) || !IsConnected)
        {
            return false;
        }

        var completion = new TaskCompletionSource<bool>(
            TaskCreationOptions.RunContinuationsAsynchronously);

        _renameCompletion = completion;

        try
        {
            await SendAsync(new NameUpdatePacket(nickname), CancellationToken.None)
                .WaitAsync(TimeSpan.FromSeconds(RenameTimeoutSeconds));

            return await completion.Task.WaitAsync(
                TimeSpan.FromSeconds(RenameTimeoutSeconds));
        }
        catch (TimeoutException)
        {
            return false;
        }
        catch
        {
            return false;
        }
        finally
        {
            if (ReferenceEquals(_renameCompletion, completion))
            {
                _renameCompletion = null;
            }
        }
    }

    public async Task DisconnectAsync(bool sendDisconnect)
    {
        bool shouldSend = sendDisconnect && IsConnected;
        _intentionalClose = true;

        if (shouldSend)
        {
            try
            {
                await SendAsync(DisconnectPacket.ClientLeave, CancellationToken.None)
                    .WaitAsync(TimeSpan.FromSeconds(3));
            }
            catch
            {
                // 已经断开时忽略。
            }
        }

        _renameCompletion?.TrySetResult(false);
        _pongCompletion?.TrySetResult(false);

        CloseConnection(clearUsers: true);
    }

    private async Task ReadLoopAsync(CancellationToken cancellationToken)
    {
        try
        {
            while (!cancellationToken.IsCancellationRequested)
            {
                IPacket packet;

                try
                {
                    packet = await Task.Run(
                        () => _codec.Deserialize(_reader!),
                        cancellationToken);
                }
                catch (OperationCanceledException)
                {
                    break;
                }
                catch
                {
                    if (!_intentionalClose)
                    {
                        RaiseDisconnected("连接已断开");
                    }

                    break;
                }

                HandlePacket(packet);
            }
        }
        finally
        {
            if (!_intentionalClose)
            {
                RaiseDisconnected("连接已断开");
            }
        }
    }

    private void HandlePacket(IPacket packet)
    {
        switch (packet)
        {
            case UserPacket userPacket:
                HandleUserPacket(userPacket);
                break;

            case ChatPacket chat:
                ChatReceived?.Invoke(chat);
                break;

            case HeartbeatPacket heartbeat:
                if (heartbeat.Kind == HeartbeatKind.Pong)
                {
                    _pongCompletion?.TrySetResult(true);
                }
                else
                {
                    _ = SendAsync(HeartbeatPacket.Pong, CancellationToken.None);
                }

                break;

            case DisconnectPacket disconnect:
                RaiseDisconnected(
                    string.IsNullOrWhiteSpace(disconnect.Reason)
                        ? "服务器断开了连接"
                        : disconnect.Reason);
                break;
        }
    }

    private void HandleUserPacket(UserPacket packet)
    {
        switch (packet.Flag)
        {
            case UserPacketFlag.List:
                _userListReceived = true;

                lock (_usersLock)
                {
                    _users.Clear();

                    foreach (UserInfo user in packet.Users)
                    {
                        _users[user.Uid] = user;
                    }
                }

                StartHeartbeat();
                RaiseUserListChanged();
                break;

            case UserPacketFlag.Add:
                if (packet.User != null)
                {
                    lock (_usersLock)
                    {
                        _users[packet.User.Uid] = packet.User;
                    }

                    RaiseUserListChanged();
                }

                break;

            case UserPacketFlag.Remove:
                lock (_usersLock)
                {
                    _users.Remove(packet.Uid);
                }

                RaiseUserListChanged();
                break;

            case UserPacketFlag.NameUpdate:
                if (packet.Nickname != null)
                {
                    lock (_usersLock)
                    {
                        if (_users.TryGetValue(packet.Uid, out UserInfo? user))
                        {
                            _users[packet.Uid] = user with { Nickname = packet.Nickname };
                        }
                    }

                    if (packet.Uid == SessionService.Uid)
                    {
                        SessionService.UpdateNickname(packet.Nickname);
                        _renameCompletion?.TrySetResult(true);
                    }

                    RaiseUserListChanged();
                }

                break;
        }
    }

    private async Task WaitForInitialUserListAsync(CancellationToken cancellationToken)
    {
        try
        {
            await Task.Delay(
                TimeSpan.FromSeconds(InitialUserListTimeoutSeconds),
                cancellationToken);

            if (!_userListReceived)
            {
                RaiseDisconnected("等待用户列表超时");
            }
        }
        catch (OperationCanceledException)
        {
            // 正常退出或已经断线。
        }
    }

    private void StartHeartbeat()
    {
        if (_heartbeatStarted || _cts == null)
        {
            return;
        }

        _heartbeatStarted = true;
        _ = Task.Run(() => HeartbeatLoopAsync(_cts.Token), _cts.Token);
    }

    private async Task HeartbeatLoopAsync(CancellationToken cancellationToken)
    {
        try
        {
            using var timer = new PeriodicTimer(
                TimeSpan.FromSeconds(HeartbeatIntervalSeconds));

            while (await timer.WaitForNextTickAsync(cancellationToken))
            {
                var completion = new TaskCompletionSource<bool>(
                    TaskCreationOptions.RunContinuationsAsynchronously);

                _pongCompletion = completion;

                try
                {
                    await SendAsync(HeartbeatPacket.Ping, cancellationToken)
                        .WaitAsync(
                            TimeSpan.FromSeconds(HeartbeatTimeoutSeconds),
                            cancellationToken);

                    bool pong = await completion.Task.WaitAsync(
                        TimeSpan.FromSeconds(HeartbeatTimeoutSeconds),
                        cancellationToken);

                    if (!pong)
                    {
                        return;
                    }
                }
                catch (TimeoutException)
                {
                    RaiseDisconnected("心跳超时，连接已断开");
                    return;
                }
                catch (OperationCanceledException)
                {
                    return;
                }
                catch
                {
                    RaiseDisconnected("连接已断开");
                    return;
                }
            }
        }
        catch (OperationCanceledException)
        {
            // 正常退出。
        }
    }

    private async Task SendAsync(IPacket packet, CancellationToken cancellationToken)
    {
        NetworkStream? stream = _stream;

        if (stream == null)
        {
            throw new IOException("连接未建立。");
        }

        byte[] data = _codec.Serialize(packet);

        await _sendLock.WaitAsync(cancellationToken);

        try
        {
            await stream.WriteAsync(data, cancellationToken);
        }
        finally
        {
            _sendLock.Release();
        }
    }

    private void RaiseUserListChanged()
    {
        UserListChanged?.Invoke(Users);
    }

    private void RaiseDisconnected(string reason)
    {
        if (_intentionalClose ||
            Interlocked.Exchange(ref _disconnectedRaised, 1) != 0)
        {
            return;
        }

        _renameCompletion?.TrySetResult(false);
        _pongCompletion?.TrySetResult(false);

        _cts?.Cancel();
        CloseConnection(clearUsers: true);

        Disconnected?.Invoke(reason);
    }

    private void CloseConnection(bool clearUsers)
    {
        try
        {
            _cts?.Cancel();
        }
        catch
        {
            // 忽略。
        }

        try
        {
            _stream?.Close();
        }
        catch
        {
            // 忽略。
        }

        try
        {
            _tcpClient?.Close();
        }
        catch
        {
            // 忽略。
        }

        _reader?.Dispose();
        _reader = null;
        _stream = null;
        _tcpClient = null;

        _cts?.Dispose();
        _cts = null;
        _heartbeatStarted = false;

        _renameCompletion?.TrySetResult(false);
        _pongCompletion?.TrySetResult(false);
        _renameCompletion = null;
        _pongCompletion = null;

        if (clearUsers)
        {
            lock (_usersLock)
            {
                _users.Clear();
            }

            RaiseUserListChanged();
        }
    }
}
