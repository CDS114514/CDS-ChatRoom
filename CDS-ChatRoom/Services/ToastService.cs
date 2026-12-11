using System;
using Avalonia.Controls;
using Avalonia.Controls.Notifications;

namespace CDS_ChatRoom.Services;

public static class ToastService
{
    private static WindowNotificationManager? _manager;

    public static void Initialize(TopLevel topLevel)
    {
        _manager = new WindowNotificationManager(topLevel)
        {
            Position = NotificationPosition.BottomRight,
            MaxItems = 3
        };
    }

    public static void ShowError(string title, string message)
    {
        _manager?.Show(new Notification(
            title,
            message,
            NotificationType.Error,
            TimeSpan.FromSeconds(4)));
    }
}
