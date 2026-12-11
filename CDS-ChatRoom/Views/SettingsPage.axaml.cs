using System;
using Avalonia.Controls;
using Avalonia.Threading;
using CDS_ChatRoom.Models;
using CDS_ChatRoom.Services;

namespace CDS_ChatRoom.Views;

public partial class SettingsPage : UserControl
{
    private readonly DispatcherTimer _autoSaveTimer;

    public SettingsPage()
    {
        InitializeComponent();

        _autoSaveTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromMilliseconds(500)
        };
        _autoSaveTimer.Tick += (_, _) =>
        {
            _autoSaveTimer.Stop();
            SaveSettings();
        };

        LoadSettings();

        ServerAddressBox.TextChanged += (_, _) => OnSettingChanged();
        HttpApiPortBox.ValueChanged += (_, _) => OnSettingChanged();
        ChatTcpPortBox.ValueChanged += (_, _) => OnSettingChanged();
    }

    private void LoadSettings()
    {
        var settings = SettingsService.Current;

        ServerAddressBox.Text = settings.ServerAddress;
        HttpApiPortBox.Value = settings.HttpApiPort;
        ChatTcpPortBox.Value = settings.ChatTcpPort;
    }

    private void OnSettingChanged()
    {
        ShowError(null);

        _autoSaveTimer.Stop();
        _autoSaveTimer.Start();
    }

    private void SaveSettings()
    {
        var address = ServerAddressBox.Text?.Trim();

        if (!TryGetServerAddress(address, out var normalizedAddress))
        {
            ShowError("服务器地址必须以 http:// 或 https:// 开头。");
            return;
        }

        if (!TryGetPort(HttpApiPortBox.Value, out var httpApiPort))
        {
            ShowError("HTTP API 端口必须是 1 - 65535 之间的整数。");
            return;
        }

        if (!TryGetPort(ChatTcpPortBox.Value, out var chatTcpPort))
        {
            ShowError("聊天 TCP 端口必须是 1 - 65535 之间的整数。");
            return;
        }

        if (httpApiPort == chatTcpPort)
        {
            ShowError("HTTP API 端口和聊天 TCP 端口不能相同。");
            return;
        }

        try
        {
            SettingsService.Save(new AppSettings
            {
                ServerAddress = normalizedAddress,
                HttpApiPort = httpApiPort,
                ChatTcpPort = chatTcpPort
            });

            ShowError(null);
        }
        catch (Exception ex)
        {
            ShowError($"保存失败：{ex.Message}");
        }
    }

    private static bool TryGetServerAddress(string? input, out string address)
    {
        address = string.Empty;

        if (string.IsNullOrWhiteSpace(input))
        {
            return false;
        }

        var candidate = input.Trim();

        if (!Uri.TryCreate(candidate, UriKind.Absolute, out var uri) ||
            (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps) ||
            string.IsNullOrWhiteSpace(uri.Host))
        {
            return false;
        }

        address = candidate.TrimEnd('/');
        return true;
    }

    private static bool TryGetPort(double value, out int port)
    {
        if (double.IsNaN(value) || value < 1 || value > 65535 || value % 1 != 0)
        {
            port = 0;
            return false;
        }

        port = (int)value;
        return true;
    }

    private void ShowError(string? message)
    {
        SaveErrorText.Text = message;
        SaveErrorText.IsVisible = !string.IsNullOrEmpty(message);
    }
}
