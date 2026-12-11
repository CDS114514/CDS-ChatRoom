using System;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;

namespace CDS_ChatRoom.Views;

public partial class LoginFormView : UserControl
{
    public event EventHandler? LoginRequested;
    public event EventHandler? RegisterRequested;

    public LoginFormView()
    {
        InitializeComponent();

        // 整个登录表单内按回车都等价于点击“登录”按钮
        AddHandler(
            InputElement.KeyDownEvent,
            OnInputKeyDown,
            RoutingStrategies.Tunnel);
    }

    public string Username => UsernameBox.Text?.Trim() ?? string.Empty;

    public string Password => PasswordBox.Text ?? string.Empty;

    public void ClearError()
    {
        ErrorText.IsVisible = false;
        ErrorText.Text = string.Empty;
    }

    public void ClearPassword()
    {
        PasswordBox.Text = string.Empty;
    }

    public void SetUsername(string username)
    {
        UsernameBox.Text = username;
    }

    public void SetBusy(bool busy)
    {
        LoginButton.IsEnabled = !busy;
        LoginButton.Content = busy ? "登录中…" : "登录";
        RegisterLink.IsEnabled = !busy;
    }

    private void OnLoginClick(object? sender, RoutedEventArgs e)
    {
        TryLogin();
    }

    private void OnInputKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter)
        {
            return;
        }

        e.Handled = true;
        TryLogin();
    }

    private void TryLogin()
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

        LoginRequested?.Invoke(this, EventArgs.Empty);
    }

    private void OnRegisterClick(object? sender, RoutedEventArgs e)
    {
        RegisterRequested?.Invoke(this, EventArgs.Empty);
    }

    public void ShowError(string message)
    {
        ErrorText.Text = message;
        ErrorText.IsVisible = true;
    }
}
