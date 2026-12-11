using CDS_ChatRoom_Server.Accounts;
using CDS_ChatRoom_Server.Auth;
using CDS_ChatRoom_Server.Chat;
using CDS_ChatRoom_Server.Configuration;
using CDS_ChatRoom_Server.Http;

try
{
    ServerConfig config = ConfigService.LoadOrCreate();
    AccountStore accounts = AccountStore.LoadOrCreate();
    JwtService.Initialize();

    Console.WriteLine($"配置文件：{ConfigService.ConfigPath}");
    Console.WriteLine($"账号文件：{accounts.FilePath}");
    Console.WriteLine($"账号数量：{accounts.Count}");
    Console.WriteLine($"HTTP API 端口：{config.HttpApiPort}");
    Console.WriteLine($"聊天 TCP 端口：{config.ChatTcpPort}");

    using var cts = new CancellationTokenSource();
    Console.CancelKeyPress += (_, e) =>
    {
        e.Cancel = true;
        cts.Cancel();
    };

    var chatServer = new ChatTcpServer(config.ChatTcpPort, accounts);
    var httpServer = new HttpApiServer(config.HttpApiPort, accounts, chatServer);

    Task httpTask = httpServer.RunAsync(cts.Token);
    Task chatTask = chatServer.RunAsync(cts.Token);

    Task firstCompleted = await Task.WhenAny(httpTask, chatTask);
    cts.Cancel();

    try
    {
        await Task.WhenAll(httpTask, chatTask);
    }
    catch (OperationCanceledException) when (cts.IsCancellationRequested)
    {
        // Ctrl+C 正常退出。
    }

    await firstCompleted;
}
catch (OperationCanceledException)
{
    // Ctrl+C 正常退出。
}
catch (Exception ex)
{
    Console.Error.WriteLine($"服务器启动失败：{ex.Message}");
    Environment.ExitCode = 1;
}
