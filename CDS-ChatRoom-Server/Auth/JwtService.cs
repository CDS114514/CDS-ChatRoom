using System.Buffers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace CDS_ChatRoom_Server.Auth;

public sealed record JwtClaims(string Username, uint Uid, long ExpiresAtUnixSeconds);

public static class JwtService
{
    public const int TokenLifetimeSeconds = 20;

    private const string PrivateKeyPem =
        "-----BEGIN PRIVATE KEY-----\n" +
        "MIGHAgEAMBMGByqGSM49AgEGCCqGSM49AwEHBG0wawIBAQQgfeuVgoA43X7KRCT7\n" +
        "okJQS9iP0GOhd5jX//vEMs6ShM2hRANCAAQHMpZN/OGr29GzqZQge+bnDX6c8wLg\n" +
        "DhoVOVBBQ9X4ttlsjUE6ZzS7edgJcqJgkyC+Ec5i1g9+Oh/A64N4KB+P\n" +
        "-----END PRIVATE KEY-----\n";

    private const string PublicKeyPem =
        "-----BEGIN PUBLIC KEY-----\n" +
        "MFkwEwYHKoZIzj0CAQYIKoZIzj0DAQcDQgAEBzKWTfzhq9vRs6mUIHvm5w1+nPMC\n" +
        "4A4aFTlQQUPV+LbZbI1BOmc0u3nYCXKiYJMgvhHOYtYPfjofwOuDeCgfjw==\n" +
        "-----END PUBLIC KEY-----\n";

    private static readonly ECDsa SigningKey = LoadKey(PrivateKeyPem);
    private static readonly ECDsa VerificationKey = LoadKey(PublicKeyPem);

    private static readonly object SignLock = new();
    private static readonly object VerifyLock = new();

    private static readonly byte[] HeaderJson = Encoding.UTF8.GetBytes(
        "{\"alg\":\"ES256\",\"typ\":\"JWT\"}");

    public static void Initialize()
    {
        _ = SigningKey;
        _ = VerificationKey;
    }

    public static string CreateToken(string username, uint uid, DateTimeOffset? now = null)
    {
        ArgumentNullException.ThrowIfNull(username);

        long issuedAt = (now ?? DateTimeOffset.UtcNow).ToUnixTimeSeconds();
        long expiresAt = issuedAt + TokenLifetimeSeconds;

        string header = Base64UrlEncode(HeaderJson);
        string payload = Base64UrlEncode(CreatePayload(username, uid, issuedAt, expiresAt));
        string signingInput = header + "." + payload;
        byte[] signingBytes = Encoding.ASCII.GetBytes(signingInput);

        byte[] signature;

        lock (SignLock)
        {
            signature = SigningKey.SignData(
                signingBytes,
                HashAlgorithmName.SHA256,
                DSASignatureFormat.IeeeP1363FixedFieldConcatenation);
        }

        return signingInput + "." + Base64UrlEncode(signature);
    }

    public static bool TryValidate(string? token, out JwtClaims? claims, out string? error)
    {
        claims = null;
        error = null;

        if (string.IsNullOrWhiteSpace(token))
        {
            error = "token 为空。";
            return false;
        }

        string[] parts = token.Split('.');
        if (parts.Length != 3)
        {
            error = "token 格式错误。";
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
            error = "token 编码错误。";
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
            error = "token 签名无效。";
            return false;
        }

        try
        {
            using JsonDocument headerDocument = JsonDocument.Parse(headerBytes);

            if (!headerDocument.RootElement.TryGetProperty("alg", out JsonElement alg) ||
                alg.ValueKind != JsonValueKind.String ||
                alg.GetString() != "ES256")
            {
                error = "token 算法不支持。";
                return false;
            }

            using JsonDocument payloadDocument = JsonDocument.Parse(payloadBytes);
            JsonElement root = payloadDocument.RootElement;

            if (!root.TryGetProperty("username", out JsonElement usernameElement) ||
                usernameElement.ValueKind != JsonValueKind.String)
            {
                error = "token 缺少 username。";
                return false;
            }

            string? username = usernameElement.GetString();
            if (string.IsNullOrEmpty(username))
            {
                error = "token 中的 username 无效。";
                return false;
            }

            if (!root.TryGetProperty("uid", out JsonElement uidElement) ||
                !uidElement.TryGetUInt32(out uint uid))
            {
                error = "token 缺少 uid。";
                return false;
            }

            if (!root.TryGetProperty("exp", out JsonElement expElement) ||
                !expElement.TryGetInt64(out long expiresAt))
            {
                error = "token 缺少 exp。";
                return false;
            }

            long now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            if (expiresAt <= now)
            {
                error = "token 已过期。";
                return false;
            }

            claims = new JwtClaims(username, uid, expiresAt);
            return true;
        }
        catch (JsonException)
        {
            error = "token 载荷格式错误。";
            return false;
        }
    }

    private static ECDsa LoadKey(string pem)
    {
        var key = ECDsa.Create();
        key.ImportFromPem(pem);
        return key;
    }

    private static byte[] CreatePayload(
        string username,
        uint uid,
        long issuedAt,
        long expiresAt)
    {
        var buffer = new ArrayBufferWriter<byte>();

        using (var writer = new Utf8JsonWriter(buffer))
        {
            writer.WriteStartObject();
            writer.WriteString("username", username);
            writer.WriteNumber("uid", uid);
            writer.WriteNumber("iat", issuedAt);
            writer.WriteNumber("exp", expiresAt);
            writer.WriteEndObject();
        }

        return buffer.WrittenSpan.ToArray();
    }

    private static string Base64UrlEncode(ReadOnlySpan<byte> data)
    {
        return Convert.ToBase64String(data)
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');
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
