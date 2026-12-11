using System;
using Avalonia.Controls;
using Avalonia.Interactivity;
using CDS_ChatRoom.Services;

namespace CDS_ChatRoom.Views;

public partial class AccountPage : UserControl
{
    private bool _isRenaming;

    public event EventHandler? LogoutRequested;

    public AccountPage()
    {
        InitializeComponent();
    }

    public void SetAccount(string nickname, uint uid)
    {
        NicknameText.Text = nickname;
        UidText.Text = uid == 0 ? "—" : uid.ToString();

        RenameButton.IsEnabled = true;
        LogoutButton.IsEnabled = true;
        ChangePasswordButton.IsEnabled = true;
    }

    private async void OnChangePasswordClick(object? sender, RoutedEventArgs e)
    {
        Window? owner = TopLevel.GetTopLevel(this) as Window;

        if (owner == null)
        {
            return;
        }

        ChangePasswordButton.IsEnabled = false;

        try
        {
            var dialog = new ChangePasswordDialog(SessionService.Nickname ?? string.Empty);
            await dialog.ShowDialog<bool>(owner);
        }
        finally
        {
            ChangePasswordButton.IsEnabled = true;
        }
    }

    private async void OnRenameClick(object? sender, RoutedEventArgs e)
    {
        if (_isRenaming)
        {
            return;
        }

        Window? owner = TopLevel.GetTopLevel(this) as Window;

        if (owner == null)
        {
            return;
        }

        var dialog = new RenameDialog(SessionService.Nickname ?? NicknameText.Text ?? string.Empty);
        string? nickname = await dialog.ShowDialog<string?>(owner);

        if (string.IsNullOrWhiteSpace(nickname) ||
            string.Equals(nickname, SessionService.Nickname, StringComparison.Ordinal))
        {
            return;
        }

        _isRenaming = true;
        RenameButton.IsEnabled = false;
        RenameButton.Content = "修改中…";

        try
        {
            bool success = await ChatService.Instance.SendNameUpdateAsync(nickname);

            if (success)
            {
                SessionService.UpdateNickname(nickname);
                NicknameText.Text = nickname;
            }
            else
            {
                ToastService.ShowError(
                    "改名失败",
                    "服务器未在 5 秒内确认改名，昵称可能已被占用。");
            }
        }
        finally
        {
            RenameButton.Content = "修改";
            RenameButton.IsEnabled = true;
            _isRenaming = false;
        }
    }

    private async void OnLogoutClick(object? sender, RoutedEventArgs e)
    {
        LogoutButton.IsEnabled = false;

        try
        {
            await ChatService.Instance.DisconnectAsync(sendDisconnect: true);
        }
        finally
        {
            LogoutRequested?.Invoke(this, EventArgs.Empty);
        }
    }
}
