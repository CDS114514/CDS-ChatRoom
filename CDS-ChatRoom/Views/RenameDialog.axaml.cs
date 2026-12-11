using Avalonia.Controls;
using Avalonia.Interactivity;

namespace CDS_ChatRoom.Views;

public partial class RenameDialog : Window
{
    public RenameDialog()
    {
        InitializeComponent();
        Opened += (_, _) =>
        {
            NicknameBox.Focus();
            NicknameBox.SelectAll();
        };
    }

    public RenameDialog(string currentNickname)
        : this()
    {
        NicknameBox.Text = currentNickname;
    }

    private void OnOkClick(object? sender, RoutedEventArgs e)
    {
        string nickname = NicknameBox.Text?.Trim() ?? string.Empty;

        if (nickname.Length == 0)
        {
            ShowError("昵称不能为空。");
            return;
        }

        if (nickname.Length > 32)
        {
            ShowError("昵称不能超过 32 个字符。");
            return;
        }

        Close(nickname);
    }

    private void OnCancelClick(object? sender, RoutedEventArgs e)
    {
        Close(null);
    }

    private void ShowError(string message)
    {
        ErrorText.Text = message;
        ErrorText.IsVisible = true;
    }
}
