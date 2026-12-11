using System;
using System.Security.Cryptography;
using System.Text;

namespace CDS_ChatRoom.Services;

public static class PasswordHash
{
    public static string ComputeSha256Hex(string password)
    {
        ArgumentNullException.ThrowIfNull(password);

        byte[] digest = SHA256.HashData(Encoding.UTF8.GetBytes(password));
        return Convert.ToHexString(digest).ToLowerInvariant();
    }
}
