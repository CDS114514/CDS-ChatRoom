using Avalonia.Media;

namespace CDS_ChatRoom.Models;

public sealed class ChatMessage
{
    public string SenderName { get; init; } = string.Empty;

    public string AvatarText { get; init; } = string.Empty;

    public IBrush AvatarBrush { get; init; } = Brushes.SteelBlue;

    public string Message { get; init; } = string.Empty;

    public bool IsMine { get; init; }
}
