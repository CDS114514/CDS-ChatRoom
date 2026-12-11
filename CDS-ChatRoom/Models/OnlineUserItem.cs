using Avalonia.Media;

namespace CDS_ChatRoom.Models;

public sealed class OnlineUserItem
{
    public uint Uid { get; init; }

    public string Nickname { get; init; } = string.Empty;

    public string AvatarText { get; init; } = string.Empty;

    public IBrush AvatarBrush { get; init; } = Brushes.SteelBlue;

    public string UidText => $"UID {Uid}";
}
