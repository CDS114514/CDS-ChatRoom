using System;
using Avalonia.Controls;
using Avalonia.Interactivity;
using CDS_ChatRoom.Services;

namespace CDS_ChatRoom.Views;

public partial class ChangePasswordDialog : Window
{
    private readonly string _nickname;
    private bool _isBusy;

    public ChangePasswordDialog()
    {
        InitializeComponent();
        _nickname = string.Empty;

        Opened += (_, _) => OldPasswordBox.Focus();
    }

    public ChangePasswordDialog(string nickname)
        : this()
    {
        _nickname = nickname;
    }

    private async void OnConfirmClick(object? sender, RoutedEventArgs e)
    {
        if (_isBusy)
        {
            return;
        }

        ClearError();

        string oldPassword = OldPasswordBox.Text ?? string.Empty;
        string newPassword = NewPasswordBox.Text ?? string.Empty;
        string confirmPassword = ConfirmPasswordBox.Text ?? string.Empty;

        if (oldPassword.Length == 0)
        {
            ShowError("请输入旧密码。");
            OldPasswordBox.Focus();
            return;
        }

        if (newPassword.Length == 0)
        {
            ShowError("请输入新密码。");
            NewPasswordBox.Focus();
            return;
        }

        if (!string.Equals(newPassword, confirmPassword, StringComparison.Ordinal))
        {
            ShowError("两次输入的新密码不一致。");
            ConfirmPasswordBox.Focus();
            return;
        }

        SetBusy(true);

        try
        {
            ChangePasswordResult result = await AccountApiClient.ChangePasswordAsync(
                _nickname,
                oldPassword,
                newPassword);

            if (!result.Success)
            {
                ShowError(result.Reason ?? "修改密码失败。");
                return;
            }

            Close(true);
        }
        finally
        {
            SetBusy(false);
        }
    }

    private void OnCancelClick(object? sender, RoutedEventArgs e)
    {
        Close(false);
    }

    private void SetBusy(bool busy)
    {
        _isBusy = busy;

        OldPasswordBox.IsEnabled = !busy;
        NewPasswordBox.IsEnabled = !busy;
        ConfirmPasswordBox.IsEnabled = !busy;
        CancelButton.IsEnabled = !busy;
        ConfirmButton.IsEnabled = !busy;
        ConfirmButton.Content = busy ? "修改中…" : "确定";
    }

    private void ClearError()
    {
        ErrorText.IsVisible = false;
        ErrorText.Text = string.Empty;
    }

    private void ShowError(string message)
    {
        ErrorText.Text = message;
        ErrorText.IsVisible = true;
    }
}
