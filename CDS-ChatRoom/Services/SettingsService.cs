using System;
using System.IO;
using System.Text.Json;
using CDS_ChatRoom.Models;

namespace CDS_ChatRoom.Services;

public static class SettingsService
{
    public static string SettingsPath { get; } =
        Path.Combine(AppContext.BaseDirectory, "settings.json");

    public static AppSettings Current { get; private set; } = new();

    public static void Load()
    {
        Current = ReadSettings();
    }

    public static void Save(AppSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);

        var normalized = Normalize(settings);
        var json = JsonSerializer.Serialize(normalized, AppSettingsJsonContext.Default.AppSettings);

        File.WriteAllText(SettingsPath, json);
        Current = normalized;
    }

    private static AppSettings ReadSettings()
    {
        try
        {
            if (!File.Exists(SettingsPath))
            {
                var defaults = new AppSettings();
                TryWriteDefaults(defaults);
                return defaults;
            }

            var json = File.ReadAllText(SettingsPath);
            var settings = JsonSerializer.Deserialize(json, AppSettingsJsonContext.Default.AppSettings);

            return Normalize(settings ?? new AppSettings());
        }
        catch (Exception)
        {
            // 配置文件损坏或无权读取时回退到默认值，避免影响程序启动。
            return new AppSettings();
        }
    }

    private static void TryWriteDefaults(AppSettings settings)
    {
        try
        {
            var json = JsonSerializer.Serialize(settings, AppSettingsJsonContext.Default.AppSettings);
            File.WriteAllText(SettingsPath, json);
        }
        catch (Exception)
        {
            // 程序目录不可写时仍然允许程序启动，用户保存时会看到具体错误。
        }
    }

    private static AppSettings Normalize(AppSettings settings)
    {
        settings.ServerAddress = NormalizeServerAddress(settings.ServerAddress);

        if (settings.HttpApiPort is < 1 or > 65535)
        {
            settings.HttpApiPort = AppSettings.DefaultHttpApiPort;
        }

        if (settings.ChatTcpPort is < 1 or > 65535)
        {
            settings.ChatTcpPort = AppSettings.DefaultChatTcpPort;
        }

        return settings;
    }

    private static string NormalizeServerAddress(string? address)
    {
        if (string.IsNullOrWhiteSpace(address))
        {
            return AppSettings.DefaultServerAddress;
        }

        address = address.Trim();

        // 兼容旧版本中只保存主机名/ IP 的配置。
        if (!address.Contains("://", StringComparison.Ordinal))
        {
            address = "http://" + address;
        }

        if (Uri.TryCreate(address, UriKind.Absolute, out var uri) &&
            (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps) &&
            !string.IsNullOrWhiteSpace(uri.Host))
        {
            return address.TrimEnd('/');
        }

        return AppSettings.DefaultServerAddress;
    }
}
