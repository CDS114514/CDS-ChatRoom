using System;
using Avalonia.Controls;
using CDS_ChatRoom.Services;

namespace CDS_ChatRoom.Views;

public partial class LoginPage : UserControl
{
    private readonly LoginFormView _loginView = new();
    private readonly RegisterFormView _registerView = new();

    private bool _isRegistering;
    private bool _isLoggingIn;

    public event EventHandler? LoginSucceeded;

    public LoginPage()
    {
        InitializeComponent();

        _loginView.LoginRequested += OnLoginRequested;
        _loginView.RegisterRequested += (_, _) => ShowRegister();

        _registerView.BackToLoginRequested += (_, _) => ShowLogin();
        _registerView.RegisterRequested += OnRegisterRequested;

        FormHost.Content = _loginView;
    }

    private async void OnLoginRequested(object? sender, EventArgs e)
    {
        if (_isLoggingIn)
        {
            return;
        }

        _isLoggingIn = true;
        _loginView.ClearError();
        _loginView.SetBusy(true);

        try
        {
            LoginResult result = await AccountApiClient.LoginAsync(
                _loginView.Username,
                _loginView.Password);

            if (!result.Success || string.IsNullOrWhiteSpace(result.Token))
            {
                _loginView.ShowError(result.Reason ?? "登录失败。");
                return;
            }

            if (!JwtVerifier.TryVerify(result.Token, out VerifiedJwtClaims? claims) ||
                claims == null)
            {
                _loginView.ShowError("校验不通过");
                return;
            }

            SessionService.SetLogin(result.Token, claims.Username, claims.Uid);
            _loginView.ClearPassword();
            LoginSucceeded?.Invoke(this, EventArgs.Empty);
        }
        finally
        {
            _loginView.SetBusy(false);
            _isLoggingIn = false;
        }
    }

    private async void OnRegisterRequested(object? sender, EventArgs e)
    {
        if (_isRegistering)
        {
            return;
        }

        _isRegistering = true;
        _registerView.ClearError();
        _registerView.SetBusy(true);

        try
        {
            RegisterResult result = await AccountApiClient.RegisterAsync(
                _registerView.Username,
                _registerView.Password);

            if (!result.Success)
            {
                _registerView.ShowError(result.Reason ?? "注册失败。");
                return;
            }

            string nickname = string.IsNullOrWhiteSpace(result.Nickname)
                ? _registerView.Username
                : result.Nickname;

            _loginView.SetUsername(nickname);
            _registerView.ClearPasswords();
            ShowLogin();
        }
        finally
        {
            _registerView.SetBusy(false);
            _isRegistering = false;
        }
    }

    private void ShowLogin()
    {
        _loginView.ClearError();
        FormHost.Content = _loginView;
    }

    public void Reset()
    {
        _isLoggingIn = false;
        _isRegistering = false;

        _loginView.ClearError();
        _loginView.ClearPassword();
        _loginView.SetBusy(false);

        _registerView.ClearError();
        _registerView.ClearPasswords();
        _registerView.SetBusy(false);

        // 强制换一次内容，避免隐藏后重新显示时遗留旧的渲染状态。
        FormHost.Content = null;
        FormHost.Content = _loginView;
    }

    private void ShowRegister()
    {
        _registerView.ClearError();
        FormHost.Content = _registerView;
    }
}
