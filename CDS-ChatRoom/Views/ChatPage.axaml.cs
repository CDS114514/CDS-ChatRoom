using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using Avalonia;
using Avalonia.Animation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Threading;
using CDS_ChatRoom.Models;
using CDS_ChatRoom.Protocol.Packets;
using CDS_ChatRoom.Services;

namespace CDS_ChatRoom.Views;

public partial class ChatPage : UserControl
{
    private static readonly string[] AvatarColors =
    {
        "#4F6BED", "#8B5CF6", "#0EA5E9", "#10B981",
        "#F59E0B", "#EF4444", "#EC4899", "#14B8A6"
    };

    public event EventHandler? LoginSucceeded;

    private readonly ObservableCollection<ChatMessage> _messages = new();
    private readonly ObservableCollection<OnlineUserItem> _users = new();
    private readonly IBrush _myAvatarBrush = new SolidColorBrush(Color.Parse("#0F6CBD"));

    private readonly Transitions _scrollButtonFadeInTransitions = new()
    {
        new DoubleTransition
        {
            Property = Visual.OpacityProperty,
            Duration = TimeSpan.FromMilliseconds(180)
        }
    };

    private bool _hasUnseenMessages;

    public ChatPage()
    {
        InitializeComponent();

        MessageItems.ItemsSource = _messages;
        UserList.ItemsSource = _users;
        UpdateOnlineUserHeader();
        ScrollToBottomButton.Transitions = _scrollButtonFadeInTransitions;
        ChatContent.IsEnabled = false;

        LoginOverlay.LoginSucceeded += OnLoginOverlayLoginSucceeded;

        ChatService.Instance.UserListChanged += OnUserListChanged;
        ChatService.Instance.ChatReceived += OnChatReceived;

        // 用隧道事件先于 TextBox 默认的 Enter 换行处理发送逻辑
        MessageInputBox.AddHandler(
            InputElement.KeyDownEvent,
            OnMessageInputKeyDown,
            RoutingStrategies.Tunnel);
    }

    private void OnLoginOverlayLoginSucceeded(object? sender, EventArgs e)
    {
        LoginOverlay.IsVisible = false;
        ChatContent.IsEnabled = true;
        LoginSucceeded?.Invoke(this, EventArgs.Empty);
    }

    public void ShowLogin()
    {
        LoginOverlay.IsVisible = true;
        ChatContent.IsEnabled = false;

        // 先恢复可见再重置内容，避免登录层在隐藏状态下切换内容后不刷新。
        LoginOverlay.Reset();
        LoginOverlay.InvalidateMeasure();
        LoginOverlay.InvalidateVisual();
        LoginOverlay.UpdateLayout();

        Dispatcher.UIThread.Post(
            () =>
            {
                LoginOverlay.InvalidateVisual();
                LoginOverlay.UpdateLayout();
            },
            DispatcherPriority.Render);
    }

    public void ResetForLogout()
    {
        _messages.Clear();
        _users.Clear();
        UpdateOnlineUserHeader();
        MessageInputBox.Text = string.Empty;
        _hasUnseenMessages = false;
        HideScrollToBottomButton();
        RecreateLoginOverlay();
        ShowLogin();
    }

    private void RecreateLoginOverlay()
    {
        if (LoginOverlay.Parent is not Grid parent)
        {
            return;
        }

        int index = parent.Children.IndexOf(LoginOverlay);
        parent.Children.Remove(LoginOverlay);

        var overlay = new LoginPage();
        overlay.LoginSucceeded += OnLoginOverlayLoginSucceeded;
        parent.Children.Insert(index, overlay);

        LoginOverlay = overlay;
    }

    private void OnUserListChanged(IReadOnlyList<UserInfo> users)
    {
        Dispatcher.UIThread.Post(
            () =>
            {
                if (LoginOverlay.IsVisible)
                {
                    return;
                }

                _users.Clear();

                foreach (UserInfo user in users.OrderBy(user => user.Uid))
                {
                    _users.Add(CreateUserItem(user));
                }

                UpdateOnlineUserHeader();
            });
    }

    private void UpdateOnlineUserHeader()
    {
        OnlineUserHeader.Text = $"在线用户 ({_users.Count})";
    }

    private void OnChatReceived(ChatPacket chat)
    {
        Dispatcher.UIThread.Post(
            () =>
            {
                if (LoginOverlay.IsVisible)
                {
                    return;
                }

                UserInfo? sender = ChatService.Instance.Users
                    .FirstOrDefault(user => user.Uid == chat.SenderUid);

                string senderName = sender?.Nickname ?? $"UID {chat.SenderUid}";
                bool isMine = chat.SenderUid == SessionService.Uid;

                AddMessage(new ChatMessage
                {
                    SenderName = senderName,
                    AvatarText = GetAvatarText(senderName),
                    AvatarBrush = isMine ? _myAvatarBrush : GetAvatarBrush(chat.SenderUid),
                    Message = chat.Content,
                    IsMine = isMine
                }, forceScroll: false);
            });
    }

    private void OnSendClick(object? sender, RoutedEventArgs e)
    {
        SendCurrentMessage();
    }

    private void OnMessageInputKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter && !e.KeyModifiers.HasFlag(KeyModifiers.Control))
        {
            e.Handled = true;
            SendCurrentMessage();
        }
    }

    private async void SendCurrentMessage()
    {
        string? text = MessageInputBox.Text?.Trim();

        if (string.IsNullOrEmpty(text))
        {
            return;
        }

        bool sent = await ChatService.Instance.SendChatAsync(text);

        if (sent)
        {
            MessageInputBox.Text = string.Empty;
            MessageInputBox.Focus();
        }
    }

    private void AddMessage(ChatMessage message, bool forceScroll)
    {
        bool wasAtBottom = IsAtBottom();

        _messages.Add(message);

        if (forceScroll || wasAtBottom)
        {
            ScrollToBottom();
            return;
        }

        _hasUnseenMessages = true;
        ShowScrollToBottomButton();
    }

    private void OnScrollToBottomClick(object? sender, RoutedEventArgs e)
    {
        ScrollToBottom();
    }

    private void OnMessageScrollChanged(object? sender, ScrollChangedEventArgs e)
    {
        if (IsAtBottom())
        {
            _hasUnseenMessages = false;
            HideScrollToBottomButton();
        }
        else if (_hasUnseenMessages)
        {
            ShowScrollToBottomButton();
        }
    }

    private bool IsAtBottom()
    {
        double maxOffset = Math.Max(0, MessageScrollViewer.Extent.Height - MessageScrollViewer.Viewport.Height);
        return MessageScrollViewer.Offset.Y >= maxOffset - 8;
    }

    private void ScrollToBottom()
    {
        _hasUnseenMessages = false;
        HideScrollToBottomButton();

        MessageScrollViewer.ScrollToEnd();

        // 等待新消息完成布局后再滚动一次，确保真正到达底部
        Dispatcher.UIThread.Post(
            () => MessageScrollViewer.ScrollToEnd(),
            DispatcherPriority.Background);
    }

    private void ShowScrollToBottomButton()
    {
        if (ScrollToBottomButton.IsVisible)
        {
            return;
        }

        ScrollToBottomButton.IsVisible = true;
        ScrollToBottomButton.Opacity = 0;

        // 等控件完成一次布局后再把透明度改回 1，触发淡入过渡
        Dispatcher.UIThread.Post(
            () =>
            {
                if (ScrollToBottomButton.IsVisible)
                {
                    ScrollToBottomButton.Opacity = 1;
                }
            },
            DispatcherPriority.Background);
    }

    private void HideScrollToBottomButton()
    {
        // 临时移除过渡，确保消失是立即完成的
        ScrollToBottomButton.Transitions = null;
        ScrollToBottomButton.IsVisible = false;
        ScrollToBottomButton.Opacity = 0;
        ScrollToBottomButton.Transitions = _scrollButtonFadeInTransitions;
    }

    private static OnlineUserItem CreateUserItem(UserInfo user)
    {
        return new OnlineUserItem
        {
            Uid = user.Uid,
            Nickname = user.Nickname,
            AvatarText = GetAvatarText(user.Nickname),
            AvatarBrush = GetAvatarBrush(user.Uid)
        };
    }

    private static string GetAvatarText(string nickname)
    {
        return string.IsNullOrEmpty(nickname) ? "?" : nickname[..1];
    }

    private static IBrush GetAvatarBrush(uint uid)
    {
        string color = AvatarColors[(int)(uid % (uint)AvatarColors.Length)];
        return new SolidColorBrush(Color.Parse(color));
    }
}
