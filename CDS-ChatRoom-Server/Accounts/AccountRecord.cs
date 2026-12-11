namespace CDS_ChatRoom_Server.Accounts;

public sealed class AccountRecord
{
    public AccountRecord(
        uint uid,
        string nickname,
        byte[] passwordHash,
        uint loginCount,
        long lastLoginUnixSeconds,
        long registeredUnixSeconds)
    {
        ArgumentNullException.ThrowIfNull(nickname);
        ArgumentNullException.ThrowIfNull(passwordHash);

        if (passwordHash.Length != AccountFileFormat.PasswordFieldSize)
        {
            throw new ArgumentException(
                $"密码字段必须是 {AccountFileFormat.PasswordFieldSize} 字节。",
                nameof(passwordHash));
        }

        Uid = uid;
        Nickname = nickname;
        PasswordHash = (byte[])passwordHash.Clone();
        LoginCount = loginCount;
        LastLoginUnixSeconds = lastLoginUnixSeconds;
        RegisteredUnixSeconds = registeredUnixSeconds;
    }

    public uint Uid { get; }

    public string Nickname { get; }

    public byte[] PasswordHash { get; }

    public uint LoginCount { get; }

    public long LastLoginUnixSeconds { get; }

    public long RegisteredUnixSeconds { get; }

    public DateTimeOffset? LastLoginAtUtc =>
        LastLoginUnixSeconds == 0
            ? null
            : DateTimeOffset.FromUnixTimeSeconds(LastLoginUnixSeconds);

    public DateTimeOffset RegisteredAtUtc =>
        DateTimeOffset.FromUnixTimeSeconds(RegisteredUnixSeconds);

    public static AccountRecord Create(
        uint uid,
        string nickname,
        string passwordSha256Hex,
        DateTimeOffset? registeredAt = null)
    {
        long registered = (registeredAt ?? DateTimeOffset.UtcNow).ToUnixTimeSeconds();

        return new AccountRecord(
            uid,
            nickname,
            PasswordHasher.Sha256HexToField(passwordSha256Hex),
            loginCount: 0,
            lastLoginUnixSeconds: 0,
            registeredUnixSeconds: registered);
    }

    public AccountRecord WithNickname(string nickname)
    {
        ArgumentNullException.ThrowIfNull(nickname);

        return new AccountRecord(
            Uid,
            nickname,
            PasswordHash,
            LoginCount,
            LastLoginUnixSeconds,
            RegisteredUnixSeconds);
    }

    public AccountRecord WithPassword(byte[] passwordHash)
    {
        ArgumentNullException.ThrowIfNull(passwordHash);

        return new AccountRecord(
            Uid,
            Nickname,
            passwordHash,
            LoginCount,
            LastLoginUnixSeconds,
            RegisteredUnixSeconds);
    }

    public AccountRecord WithLogin(long loginUnixSeconds)
    {
        return new AccountRecord(
            Uid,
            Nickname,
            PasswordHash,
            checked(LoginCount + 1),
            loginUnixSeconds,
            RegisteredUnixSeconds);
    }
}
