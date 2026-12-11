using System;
using Avalonia.Controls;
using Avalonia.Interactivity;

namespace CDS_ChatRoom.Views;

public partial class RegisterFormView : UserControl
{
    public event EventHandler? RegisterRequested;
    public event EventHandler? BackToLoginRequested;

    public RegisterFormView()
    {
        InitializeComponent();
    }

    public string Username => UsernameBox.Text?.Trim() ?? string.Empty;

    public string Password => PasswordBox.Text ?? string.Empty;

    public void ClearError()
    {
        ErrorText.IsVisible = false;
        ErrorText.Text = string.Empty;
    }

    public void ClearPasswords()
    {
        PasswordBox.Text = string.Empty;
        ConfirmPasswordBox.Text = string.Empty;
    }

    public void SetBusy(bool busy)
    {
        RegisterButton.IsEnabled = !busy;
        RegisterButton.Content = busy ? "注册中…" : "注册";
        BackToLoginLink.IsEnabled = !busy;
    }

    private void OnRegisterClick(object? sender, RoutedEventArgs e)
    {
        ClearError();

        if (string.IsNullOrWhiteSpace(Username))
        {
            ShowError("请输入用户名。");
            UsernameBox.Focus();
            return;
        }

        if (string.IsNullOrEmpty(Password))
        {
            ShowError("请输入密码。");
            PasswordBox.Focus();
            return;
        }

        if (Password != ConfirmPasswordBox.Text)
        {
            ShowError("两次输入的密码不一致。");
            ConfirmPasswordBox.Focus();
            return;
        }

        RegisterRequested?.Invoke(this, EventArgs.Empty);
    }

    private void OnBackToLoginClick(object? sender, RoutedEventArgs e)
    {
        BackToLoginRequested?.Invoke(this, EventArgs.Empty);
    }

    public void ShowError(string message)
    {
        ErrorText.Text = message;
        ErrorText.IsVisible = true;
    }
}
