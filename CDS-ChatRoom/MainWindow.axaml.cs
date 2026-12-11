using System;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Threading;
using CDS_ChatRoom.Services;
using CDS_ChatRoom.Views;
using FluentAvalonia.Styling;
using FluentAvalonia.UI.Controls;
using FluentAvalonia.UI.Windowing;

namespace CDS_ChatRoom;

public partial class MainWindow : FAAppWindow
{
    private readonly ChatPage _chatPage;
    private readonly AccountPage _accountPage;
    private readonly SettingsPage _settingsPage;

    private bool _isLoggingOut;

    public MainWindow()
    {
        InitializeComponent();

        // 内容延伸到标题栏，使用我们自己的标题栏布局
        TitleBar.ExtendsContentIntoTitleBar = true;

        // 页面只创建一次，来回切换时保留各自状态
        _chatPage = new ChatPage();
        _accountPage = new AccountPage();
        _settingsPage = new SettingsPage();

        _chatPage.LoginSucceeded += OnChatLoginSucceeded;
        _accountPage.LogoutRequested += OnAccountLogoutRequested;
        ChatService.Instance.Disconnected += OnChatDisconnected;

        // 默认进入“聊天”页；未登录时只有账号分页不可点
        PageHost.Content = _chatPage;
        NavView.SelectedItem = ChatItem;
        SetLoggedIn(false);

        Application.Current!.ActualThemeVariantChanged += OnActualThemeVariantChanged;
    }

    protected override void OnOpened(EventArgs e)
    {
        base.OnOpened(e);

        ToastService.Initialize(this);
        UpdateWindowMaterial();
    }

    protected override void OnClosed(EventArgs e)
    {
        ChatService.Instance.Disconnected -= OnChatDisconnected;
        _ = ChatService.Instance.DisconnectAsync(sendDisconnect: false);

        Application.Current!.ActualThemeVariantChanged -= OnActualThemeVariantChanged;

        base.OnClosed(e);
    }

    private void OnNavigationItemInvoked(object? sender, FANavigationViewItemInvokedEventArgs e)
    {
        if (e.IsSettingsInvoked)
        {
            NavigateTo(_settingsPage);
            return;
        }

        if (e.InvokedItemContainer?.Tag is not string key)
        {
            return;
        }

        switch (key)
        {
            case "chat":
                NavigateTo(_chatPage);
                break;
            case "account":
                NavigateTo(_accountPage);
                break;
        }
    }

    private void NavigateTo(Control page)
    {
        if (ReferenceEquals(PageHost.Content, page))
        {
            return;
        }

        // PageHost 使用 CrossFade：旧页面淡出的同时新页面淡入
        PageHost.Content = page;
    }

    private void SetLoggedIn(bool isLoggedIn)
    {
        // 聊天始终可点：未登录时点聊天只是回到登录层
        ChatItem.IsEnabled = true;
        AccountItem.IsEnabled = isLoggedIn;
    }

    private void OnChatLoginSucceeded(object? sender, EventArgs e)
    {
        SetLoggedIn(true);

        _accountPage.SetAccount(
            SessionService.Nickname ?? "未登录",
            SessionService.Uid);

        _ = ConnectChatAsync();
    }

    private async Task ConnectChatAsync()
    {
        bool connected = await ChatService.Instance.ConnectAsync();

        if (!connected)
        {
            ToastService.ShowError("连接失败", "无法连接聊天服务器，请检查地址和端口。");
            await LogoutAsync();
        }
    }

    private void OnChatDisconnected(string reason)
    {
        Dispatcher.UIThread.Post(
            async () =>
            {
                ToastService.ShowError("连接断开", reason);
                await LogoutAsync();
            });
    }

    private async void OnAccountLogoutRequested(object? sender, EventArgs e)
    {
        await LogoutAsync();
    }

    private async Task LogoutAsync()
    {
        if (_isLoggingOut)
        {
            return;
        }

        _isLoggingOut = true;

        try
        {
            // 主动退出时 AccountPage 已经发送过 DISCONNECT；
            // 掉线时 ChatService 也已经自行关闭连接。
            await ChatService.Instance.DisconnectAsync(sendDisconnect: false);

            SessionService.Clear();
            SetLoggedIn(false);

            _accountPage.SetAccount("未登录", 0);
            _chatPage.ResetForLogout();

            // 退出登录时直接切换，避免页面过渡动画造成登录层首帧不刷新。
            PageHost.Content = _chatPage;
            NavView.SelectedItem = ChatItem;
        }
        finally
        {
            _isLoggingOut = false;
        }
    }

    private void OnActualThemeVariantChanged(object? sender, EventArgs e)
    {
        UpdateWindowMaterial();
    }

    private void UpdateWindowMaterial()
    {
        if (IsWindows11 && ActualThemeVariant != FluentAvaloniaTheme.HighContrastTheme)
        {
            Background = Brushes.Transparent;
            TransparencyLevelHint = new[] { WindowTransparencyLevel.Mica };
        }
        else
        {
            ClearValue(BackgroundProperty);
            ClearValue(TransparencyBackgroundFallbackProperty);
            TransparencyLevelHint = new[] { WindowTransparencyLevel.None };
        }
    }
}
