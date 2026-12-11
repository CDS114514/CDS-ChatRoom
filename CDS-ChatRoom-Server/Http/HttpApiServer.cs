using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using CDS_ChatRoom_Server.Accounts;
using CDS_ChatRoom_Server.Auth;
using CDS_ChatRoom_Server.Chat;
using CDS_ChatRoom_Server.Protocol;
using CDS_ChatRoom_Server.Serialization;

namespace CDS_ChatRoom_Server.Http;

public sealed class HttpApiServer
{
    private const int MaxHeaderBytes = 16 * 1024;
    private const int MaxBodyBytes = 64 * 1024;

    private readonly int _port;
    private readonly AccountStore _accounts;
    private readonly ChatTcpServer? _chatServer;

    public HttpApiServer(
        int port,
        AccountStore accounts,
        ChatTcpServer? chatServer = null)
    {
        _port = port;
        _accounts = accounts;
        _chatServer = chatServer;
    }

    public async Task RunAsync(CancellationToken cancellationToken = default)
    {
        var listener = new TcpListener(IPAddress.Any, _port);
        listener.Start();

        Console.WriteLine($"HTTP API 已启动：http://0.0.0.0:{_port}");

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

                _ = HandleClientAsync(client, cancellationToken);
            }
        }
        finally
        {
            listener.Stop();
        }
    }

    private async Task HandleClientAsync(TcpClient client, CancellationToken serverToken)
    {
        using (client)
        {
            client.NoDelay = true;

            using NetworkStream stream = client.GetStream();
            using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(serverToken);
            timeoutCts.CancelAfter(TimeSpan.FromSeconds(15));

            try
            {
                RawHttpRequest? request = await ReadRequestAsync(stream, timeoutCts.Token);
                if (request == null)
                {
                    return;
                }

                await DispatchAsync(stream, request, timeoutCts.Token);
            }
            catch (InvalidDataException ex)
            {
                await TryWriteErrorAsync(stream, 400, ex.Message, CancellationToken.None);
            }
            catch (OperationCanceledException)
            {
            }
            catch (IOException)
            {
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine($"[HTTP] 处理请求失败：{ex.Message}");
                await TryWriteErrorAsync(stream, 500, "服务器内部错误", CancellationToken.None);
            }
        }
    }

    private async Task DispatchAsync(NetworkStream stream, RawHttpRequest request, CancellationToken ct)
    {
        if (!string.Equals(request.Method, "POST", StringComparison.OrdinalIgnoreCase))
        {
            await WriteErrorAsync(stream, 405, "只支持 POST 请求", ct);
            return;
        }

        switch (request.Path)
        {
            case "/register":
                await HandleRegisterAsync(stream, request.Body, ct);
                break;

            case "/login":
                await HandleLoginAsync(stream, request.Body, ct);
                break;

            case "/change-password":
                await HandleChangePasswordAsync(stream, request.Body, ct);
                break;

            default:
                await WriteErrorAsync(stream, 404, "接口不存在", ct);
                break;
        }
    }

    private async Task HandleRegisterAsync(NetworkStream stream, string body, CancellationToken ct)
    {
        RegisterRequest? request;

        try
        {
            request = JsonSerializer.Deserialize(body, ServerJsonContext.Default.RegisterRequest);
        }
        catch (JsonException)
        {
            await WriteErrorAsync(stream, 200, "请求格式错误", ct);
            return;
        }

        if (request == null)
        {
            await WriteErrorAsync(stream, 200, "请求格式错误", ct);
            return;
        }

        string nickname = request.Nickname?.Trim() ?? string.Empty;

        if (nickname.Length == 0)
        {
            await WriteErrorAsync(stream, 200, "昵称不能为空", ct);
            return;
        }

        if (Encoding.UTF8.GetByteCount(nickname) > ushort.MaxValue)
        {
            await WriteErrorAsync(stream, 200, "昵称过长", ct);
            return;
        }

        if (!PasswordHasher.TryNormalizeSha256Hex(request.Password, out string passwordHash))
        {
            await WriteErrorAsync(stream, 200, "密码必须是 64 位 SHA-256 十六进制字符串", ct);
            return;
        }

        if (_accounts.FindByNickname(nickname) != null)
        {
            await WriteErrorAsync(stream, 200, "昵称已存在", ct);
            return;
        }

        uint uid;

        try
        {
            uid = _accounts.GetNextUid();
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"[HTTP] UID 分配失败：{ex.Message}");
            await WriteErrorAsync(stream, 200, "UID 分配失败", ct);
            return;
        }

        AccountRecord account = AccountRecord.Create(
            uid,
            nickname,
            passwordHash,
            DateTimeOffset.UtcNow);

        if (!_accounts.TryAddAndSave(account, out string? saveError))
        {
            Console.Error.WriteLine($"[HTTP] 注册保存失败：{saveError}");

            string reason = string.Equals(saveError, "昵称已存在", StringComparison.Ordinal)
                ? "昵称已存在"
                : "账号保存失败";

            await WriteErrorAsync(stream, 200, reason, ct);
            return;
        }

        Console.WriteLine($"[注册] <{nickname}> UID={uid}");

        var response = new RegisterSuccessResponse
        {
            Success = 1,
            Nickname = nickname,
            Uid = uid
        };

        string json = JsonSerializer.Serialize(response, ServerJsonContext.Default.RegisterSuccessResponse);
        await WriteJsonAsync(stream, 200, json, ct);
    }

    private async Task HandleLoginAsync(NetworkStream stream, string body, CancellationToken ct)
    {
        LoginRequest? request;

        try
        {
            request = JsonSerializer.Deserialize(body, ServerJsonContext.Default.LoginRequest);
        }
        catch (JsonException)
        {
            await WriteErrorAsync(stream, 200, "请求格式错误", ct);
            return;
        }

        if (request == null)
        {
            await WriteErrorAsync(stream, 200, "请求格式错误", ct);
            return;
        }

        string nickname = request.Nickname?.Trim() ?? string.Empty;

        if (nickname.Length == 0 ||
            !PasswordHasher.TryNormalizeSha256Hex(request.Password, out _))
        {
            await WriteErrorAsync(stream, 200, "用户名或密码错误", ct);
            return;
        }

        AccountRecord? account = _accounts.FindByNickname(nickname);

        if (account == null ||
            !PasswordHasher.VerifySha256Hex(request.Password, account.PasswordHash))
        {
            await WriteErrorAsync(stream, 200, "用户名或密码错误", ct);
            return;
        }

        long now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        _accounts.RecordLogin(account.Uid, now);

        try
        {
            _accounts.Save();
        }
        catch (Exception ex)
        {
            // 登录统计写入失败不影响本次登录 token 的签发。
            Console.Error.WriteLine($"[HTTP] 更新登录统计失败：{ex.Message}");
        }

        string token = JwtService.CreateToken(account.Nickname, account.Uid);

        var response = new LoginSuccessResponse
        {
            Success = 1,
            Token = token
        };

        string json = JsonSerializer.Serialize(response, ServerJsonContext.Default.LoginSuccessResponse);
        await WriteJsonAsync(stream, 200, json, ct);
    }

    private async Task HandleChangePasswordAsync(
        NetworkStream stream,
        string body,
        CancellationToken ct)
    {
        ChangePasswordRequest? request;

        try
        {
            request = JsonSerializer.Deserialize(
                body,
                ServerJsonContext.Default.ChangePasswordRequest);
        }
        catch (JsonException)
        {
            await WriteErrorAsync(stream, 200, "请求格式错误", ct);
            return;
        }

        if (request == null)
        {
            await WriteErrorAsync(stream, 200, "请求格式错误", ct);
            return;
        }

        string nickname = request.Nickname?.Trim() ?? string.Empty;

        if (nickname.Length == 0 ||
            !PasswordHasher.TryNormalizeSha256Hex(request.OldPassword, out _) ||
            !PasswordHasher.TryNormalizeSha256Hex(request.NewPassword, out _))
        {
            await WriteErrorAsync(stream, 200, "密码格式错误", ct);
            return;
        }

        AccountRecord? account = _accounts.FindByNickname(nickname);

        if (account == null)
        {
            await WriteErrorAsync(stream, 200, "账号不存在", ct);
            return;
        }

        if (!_accounts.TryChangePassword(
                account.Uid,
                request.OldPassword!,
                request.NewPassword!,
                out string? error))
        {
            await WriteErrorAsync(stream, 200, error ?? "修改密码失败", ct);
            return;
        }

        if (_chatServer != null)
        {
            try
            {
                await _chatServer.DisconnectUserAsync(
                    account.Uid,
                    "密码已修改，请重新登录",
                    ct);
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine($"[HTTP] 修改密码后踢出在线客户端失败：{ex.Message}");
            }
        }

        var response = new ChangePasswordSuccessResponse
        {
            Success = 1
        };

        string json = JsonSerializer.Serialize(
            response,
            ServerJsonContext.Default.ChangePasswordSuccessResponse);

        await WriteJsonAsync(stream, 200, json, ct);
    }

    private static async Task<RawHttpRequest?> ReadRequestAsync(NetworkStream stream, CancellationToken ct)
    {
        var data = new List<byte>(1024);
        byte[] buffer = new byte[4096];
        int headerEnd = -1;

        while (headerEnd < 0)
        {
            int read = await stream.ReadAsync(buffer.AsMemory(0, buffer.Length), ct);
            if (read == 0)
            {
                return null;
            }

            for (int i = 0; i < read; i++)
            {
                data.Add(buffer[i]);
            }

            headerEnd = FindHeaderEnd(data);

            if (headerEnd >= 0)
            {
                if (headerEnd > MaxHeaderBytes)
                {
                    throw new InvalidDataException("请求头过大。");
                }
            }
            else if (data.Count > MaxHeaderBytes)
            {
                throw new InvalidDataException("请求头过大。");
            }
        }

        string headerText = Encoding.ASCII.GetString(data.ToArray(), 0, headerEnd);
        var bodyBytes = new List<byte>(Math.Max(0, data.Count - headerEnd));

        for (int i = headerEnd; i < data.Count; i++)
        {
            bodyBytes.Add(data[i]);
        }

        string[] lines = headerText.Split("\r\n", StringSplitOptions.None);
        if (lines.Length == 0 || string.IsNullOrWhiteSpace(lines[0]))
        {
            throw new InvalidDataException("请求行无效。");
        }

        string[] requestLine = lines[0].Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (requestLine.Length < 3)
        {
            throw new InvalidDataException("请求行无效。");
        }

        string method = requestLine[0];
        string target = requestLine[1];
        string path = target;

        int queryIndex = path.IndexOf('?');
        if (queryIndex >= 0)
        {
            path = path[..queryIndex];
        }

        var headers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        for (int i = 1; i < lines.Length; i++)
        {
            string line = lines[i];
            if (line.Length == 0)
            {
                continue;
            }

            int colon = line.IndexOf(':');
            if (colon <= 0)
            {
                continue;
            }

            headers[line[..colon].Trim()] = line[(colon + 1)..].Trim();
        }

        int contentLength = 0;
        if (headers.TryGetValue("Content-Length", out string? lengthText) &&
            (!int.TryParse(lengthText, out contentLength) || contentLength < 0))
        {
            throw new InvalidDataException("Content-Length 无效。");
        }

        if (contentLength > MaxBodyBytes)
        {
            throw new InvalidDataException("请求体过大。");
        }

        while (bodyBytes.Count < contentLength)
        {
            int read = await stream.ReadAsync(buffer.AsMemory(0, buffer.Length), ct);
            if (read == 0)
            {
                break;
            }

            for (int i = 0; i < read; i++)
            {
                bodyBytes.Add(buffer[i]);
            }

            if (bodyBytes.Count > MaxBodyBytes)
            {
                throw new InvalidDataException("请求体过大。");
            }
        }

        if (bodyBytes.Count < contentLength)
        {
            throw new InvalidDataException("请求体不完整。");
        }

        string body = contentLength == 0
            ? string.Empty
            : Encoding.UTF8.GetString(bodyBytes.ToArray(), 0, contentLength);

        return new RawHttpRequest(method, path, body);
    }

    private static int FindHeaderEnd(List<byte> data)
    {
        for (int i = 3; i < data.Count; i++)
        {
            if (data[i - 3] == (byte)'\r' &&
                data[i - 2] == (byte)'\n' &&
                data[i - 1] == (byte)'\r' &&
                data[i] == (byte)'\n')
            {
                return i + 1;
            }
        }

        return -1;
    }

    private static async Task WriteErrorAsync(
        NetworkStream stream,
        int statusCode,
        string reason,
        CancellationToken ct)
    {
        var response = new ErrorResponse
        {
            Success = 0,
            Reason = reason
        };

        string json = JsonSerializer.Serialize(response, ServerJsonContext.Default.ErrorResponse);
        await WriteJsonAsync(stream, statusCode, json, ct);
    }

    private static async Task TryWriteErrorAsync(
        NetworkStream stream,
        int statusCode,
        string reason,
        CancellationToken ct)
    {
        try
        {
            await WriteErrorAsync(stream, statusCode, reason, ct);
        }
        catch
        {
            // 客户端已经断开时忽略发送失败。
        }
    }

    private static async Task WriteJsonAsync(
        NetworkStream stream,
        int statusCode,
        string json,
        CancellationToken ct)
    {
        byte[] body = Encoding.UTF8.GetBytes(json);
        string statusText = statusCode switch
        {
            200 => "OK",
            400 => "Bad Request",
            404 => "Not Found",
            405 => "Method Not Allowed",
            500 => "Internal Server Error",
            _ => "OK"
        };

        string head =
            $"HTTP/1.1 {statusCode} {statusText}\r\n" +
            "Content-Type: application/json; charset=utf-8\r\n" +
            $"Content-Length: {body.Length}\r\n" +
            "Connection: close\r\n" +
            "\r\n";

        byte[] headBytes = Encoding.ASCII.GetBytes(head);
        await stream.WriteAsync(headBytes.AsMemory(0, headBytes.Length), ct);
        await stream.WriteAsync(body.AsMemory(0, body.Length), ct);
        await stream.FlushAsync(ct);
    }

    private sealed record RawHttpRequest(string Method, string Path, string Body);
}
