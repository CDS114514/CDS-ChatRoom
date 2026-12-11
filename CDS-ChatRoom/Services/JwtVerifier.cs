using System;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace CDS_ChatRoom.Services;

public sealed record VerifiedJwtClaims(string Username, uint Uid, long ExpiresAtUnixSeconds);

public static class JwtVerifier
{
    private const string PublicKeyPem =
        "-----BEGIN PUBLIC KEY-----\n" +
        "MFkwEwYHKoZIzj0CAQYIKoZIzj0DAQcDQgAEBzKWTfzhq9vRs6mUIHvm5w1+nPMC\n" +
        "4A4aFTlQQUPV+LbZbI1BOmc0u3nYCXKiYJMgvhHOYtYPfjofwOuDeCgfjw==\n" +
        "-----END PUBLIC KEY-----\n";

    private static readonly ECDsa? VerificationKey = LoadPublicKey();
    private static readonly object VerifyLock = new();

    public static bool TryVerify(string? token, out VerifiedJwtClaims? claims)
    {
        claims = null;

        if (VerificationKey == null || string.IsNullOrWhiteSpace(token))
        {
            return false;
        }

        string[] parts = token.Split('.');
        if (parts.Length != 3)
        {
            return false;
        }

        byte[] headerBytes;
        byte[] payloadBytes;
        byte[] signatureBytes;

        try
        {
            headerBytes = Base64UrlDecode(parts[0]);
            payloadBytes = Base64UrlDecode(parts[1]);
            signatureBytes = Base64UrlDecode(parts[2]);
        }
        catch (FormatException)
        {
            return false;
        }

        byte[] signingBytes = Encoding.ASCII.GetBytes(parts[0] + "." + parts[1]);
        bool signatureValid;

        lock (VerifyLock)
        {
            signatureValid = VerificationKey.VerifyData(
                signingBytes,
                signatureBytes,
                HashAlgorithmName.SHA256,
                DSASignatureFormat.IeeeP1363FixedFieldConcatenation);
        }

        if (!signatureValid)
        {
            return false;
        }

        try
        {
            using JsonDocument headerDocument = JsonDocument.Parse(headerBytes);

            if (!headerDocument.RootElement.TryGetProperty("alg", out JsonElement alg) ||
                alg.ValueKind != JsonValueKind.String ||
                alg.GetString() != "ES256")
            {
                return false;
            }

            using JsonDocument payloadDocument = JsonDocument.Parse(payloadBytes);
            JsonElement root = payloadDocument.RootElement;

            if (!root.TryGetProperty("username", out JsonElement usernameElement) ||
                usernameElement.ValueKind != JsonValueKind.String)
            {
                return false;
            }

            string? username = usernameElement.GetString();
            if (string.IsNullOrEmpty(username))
            {
                return false;
            }

            if (!root.TryGetProperty("uid", out JsonElement uidElement) ||
                !uidElement.TryGetUInt32(out uint uid))
            {
                return false;
            }

            if (!root.TryGetProperty("exp", out JsonElement expElement) ||
                !expElement.TryGetInt64(out long expiresAt))
            {
                return false;
            }

            if (expiresAt <= DateTimeOffset.UtcNow.ToUnixTimeSeconds())
            {
                return false;
            }

            claims = new VerifiedJwtClaims(username, uid, expiresAt);
            return true;
        }
        catch (JsonException)
        {
            return false;
        }
    }

    private static ECDsa? LoadPublicKey()
    {
        try
        {
            var key = ECDsa.Create();
            key.ImportFromPem(PublicKeyPem);
            return key;
        }
        catch
        {
            return null;
        }
    }

    private static byte[] Base64UrlDecode(string value)
    {
        string padded = value.Replace('-', '+').Replace('_', '/');

        padded = (padded.Length % 4) switch
        {
            2 => padded + "==",
            3 => padded + "=",
            _ => padded
        };

        return Convert.FromBase64String(padded);
    }
}
