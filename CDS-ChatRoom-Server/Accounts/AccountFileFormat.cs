using System.Text;

namespace CDS_ChatRoom_Server.Accounts;

public static class AccountFileFormat
{
    public const string MagicText = "CDSACCO";
    public const byte CurrentVersion = 1;
    public const int PasswordFieldSize = 64;

    public const int UidSize = sizeof(uint);
    public const int NicknameLengthSize = sizeof(ushort);
    public const int LoginCountSize = sizeof(uint);
    public const int TimestampSize = sizeof(long);
    public const int LastUidSize = sizeof(uint);
    public const int HeaderSize = 7 + 1 + LastUidSize + 4;

    public const int MinimumAccountSize =
        UidSize + NicknameLengthSize + PasswordFieldSize +
        LoginCountSize + TimestampSize + TimestampSize;

    public static byte[] MagicBytes { get; } = Encoding.ASCII.GetBytes(MagicText);
}
