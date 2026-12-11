using System.Security.Cryptography;
using System.Text;

namespace CDS_ChatRoom_Server.Accounts;

public static class PasswordHasher
{
    public static byte[] Hash(string password)
    {
        ArgumentNullException.ThrowIfNull(password);

        byte[] digest = SHA256.HashData(Encoding.UTF8.GetBytes(password));
        string hex = Convert.ToHexString(digest).ToLowerInvariant();
        return Encoding.ASCII.GetBytes(hex);
    }

    public static bool VerifySha256Hex(string? sha256Hex, ReadOnlySpan<byte> storedPasswordField)
    {
        if (!TryNormalizeSha256Hex(sha256Hex, out string normalized) ||
            storedPasswordField.Length != AccountFileFormat.PasswordFieldSize)
        {
            return false;
        }

        byte[] submitted = Encoding.ASCII.GetBytes(normalized);
        return CryptographicOperations.FixedTimeEquals(storedPasswordField, submitted);
    }

    public static byte[] Sha256HexToField(string sha256Hex)
    {
        if (!TryNormalizeSha256Hex(sha256Hex, out string normalized))
        {
            throw new ArgumentException("密码必须是 64 位 SHA-256 十六进制字符串。", nameof(sha256Hex));
        }

        return Encoding.ASCII.GetBytes(normalized);
    }

    public static bool TryNormalizeSha256Hex(string? value, out string normalized)
    {
        normalized = string.Empty;

        if (value is null || value.Length != AccountFileFormat.PasswordFieldSize)
        {
            return false;
        }

        foreach (char c in value)
        {
            if (!char.IsAsciiHexDigit(c))
            {
                return false;
            }
        }

        normalized = value.ToLowerInvariant();
        return true;
    }
}
