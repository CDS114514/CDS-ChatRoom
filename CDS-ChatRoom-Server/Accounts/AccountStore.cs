using System.Text;

namespace CDS_ChatRoom_Server.Accounts;

public sealed class AccountStore
{
    public const string FileName = "account.dat";

    private readonly List<AccountRecord> _accounts = new();
    private readonly object _gate = new();

    private AccountStore(string filePath)
    {
        FilePath = filePath;
    }

    public static string DefaultPath => Path.Combine(AppContext.BaseDirectory, FileName);

    public string FilePath { get; }

    public uint LastRegisteredUid { get; private set; }

    public IReadOnlyList<AccountRecord> Accounts => _accounts;

    public int Count
    {
        get
        {
            lock (_gate)
            {
                return _accounts.Count;
            }
        }
    }

    public static AccountStore LoadOrCreate(string? filePath = null)
    {
        filePath ??= DefaultPath;

        // 兼容早期没有 lastUid 字段的空文件：直接改写成新文件头。
        if (File.Exists(filePath) && IsLegacyEmptyFile(filePath))
        {
            var legacyEmpty = new AccountStore(filePath);
            legacyEmpty.Save();
            return legacyEmpty;
        }

        if (File.Exists(filePath))
        {
            return Load(filePath);
        }

        var store = new AccountStore(filePath);
        store.Save();
        return store;
    }

    private static bool IsLegacyEmptyFile(string filePath)
    {
        try
        {
            if (new FileInfo(filePath).Length != 12)
            {
                return false;
            }

            using var stream = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.Read);
            using var reader = new BinaryReader(stream, Encoding.UTF8, leaveOpen: true);

            byte[] magic = reader.ReadBytes(AccountFileFormat.MagicBytes.Length);
            if (magic.Length != AccountFileFormat.MagicBytes.Length ||
                !magic.AsSpan().SequenceEqual(AccountFileFormat.MagicBytes))
            {
                return false;
            }

            return reader.ReadByte() == AccountFileFormat.CurrentVersion &&
                   reader.ReadUInt32() == 0;
        }
        catch
        {
            return false;
        }
    }

    public static AccountStore Load(string filePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);

        using var stream = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.Read);
        using var reader = new BinaryReader(stream, Encoding.UTF8, leaveOpen: true);

        byte[] magic = reader.ReadBytes(AccountFileFormat.MagicBytes.Length);
        if (magic.Length != AccountFileFormat.MagicBytes.Length ||
            !magic.AsSpan().SequenceEqual(AccountFileFormat.MagicBytes))
        {
            throw new InvalidDataException("account.dat 魔数不正确。");
        }

        byte version = reader.ReadByte();
        if (version != AccountFileFormat.CurrentVersion)
        {
            throw new InvalidDataException(
                $"account.dat 版本不支持：{version}，当前支持版本 {AccountFileFormat.CurrentVersion}。");
        }

        uint lastRegisteredUid = reader.ReadUInt32();
        uint count = reader.ReadUInt32();

        long remaining = stream.Length - stream.Position;
        if (count > remaining / AccountFileFormat.MinimumAccountSize)
        {
            throw new InvalidDataException("account.dat 中的账号数量超过文件实际长度。");
        }

        var store = new AccountStore(filePath)
        {
            LastRegisteredUid = lastRegisteredUid
        };

        try
        {
            for (uint i = 0; i < count; i++)
            {
                uint uid = reader.ReadUInt32();

                ushort nicknameLength = reader.ReadUInt16();
                byte[] nicknameBytes = reader.ReadBytes(nicknameLength);
                if (nicknameBytes.Length != nicknameLength)
                {
                    throw new InvalidDataException("account.dat 中的昵称数据不完整。");
                }

                string nickname = Encoding.UTF8.GetString(nicknameBytes);

                byte[] passwordHash = reader.ReadBytes(AccountFileFormat.PasswordFieldSize);
                if (passwordHash.Length != AccountFileFormat.PasswordFieldSize)
                {
                    throw new InvalidDataException("account.dat 中的密码字段不完整。");
                }

                uint loginCount = reader.ReadUInt32();
                long lastLoginUnixSeconds = reader.ReadInt64();
                long registeredUnixSeconds = reader.ReadInt64();

                store._accounts.Add(new AccountRecord(
                    uid,
                    nickname,
                    passwordHash,
                    loginCount,
                    lastLoginUnixSeconds,
                    registeredUnixSeconds));

                if (uid > store.LastRegisteredUid)
                {
                    store.LastRegisteredUid = uid;
                }
            }
        }
        catch (EndOfStreamException ex)
        {
            throw new InvalidDataException("account.dat 提前结束。", ex);
        }

        return store;
    }

    public void Save()
    {
        lock (_gate)
        {
            SaveCore();
        }
    }

    private void SaveCore()
    {
        string? directory = Path.GetDirectoryName(FilePath);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        string tempPath = FilePath + ".tmp";

        try
        {
            using (var stream = new FileStream(tempPath, FileMode.Create, FileAccess.Write, FileShare.None))
            using (var writer = new BinaryWriter(stream, Encoding.UTF8, leaveOpen: false))
            {
                writer.Write(
                    AccountFileFormat.MagicBytes,
                    0,
                    AccountFileFormat.MagicBytes.Length);

                writer.Write(AccountFileFormat.CurrentVersion);
                writer.Write(LastRegisteredUid);
                writer.Write((uint)_accounts.Count);

                foreach (var account in _accounts)
                {
                    writer.Write(account.Uid);

                    byte[] nicknameBytes = Encoding.UTF8.GetBytes(account.Nickname);
                    if (nicknameBytes.Length > ushort.MaxValue)
                    {
                        throw new InvalidDataException(
                            $"昵称过长：{account.Nickname}（UTF-8 {nicknameBytes.Length} 字节）。");
                    }

                    writer.Write((ushort)nicknameBytes.Length);
                    writer.Write(nicknameBytes, 0, nicknameBytes.Length);
                    writer.Write(account.PasswordHash, 0, AccountFileFormat.PasswordFieldSize);
                    writer.Write(account.LoginCount);
                    writer.Write(account.LastLoginUnixSeconds);
                    writer.Write(account.RegisteredUnixSeconds);
                }
            }

            File.Move(tempPath, FilePath, overwrite: true);
        }
        finally
        {
            if (File.Exists(tempPath))
            {
                File.Delete(tempPath);
            }
        }
    }

    public AccountRecord? FindByUid(uint uid)
    {
        lock (_gate)
        {
            return _accounts.FirstOrDefault(account => account.Uid == uid);
        }
    }

    public AccountRecord? FindByNickname(string nickname)
    {
        lock (_gate)
        {
            return _accounts.FirstOrDefault(account =>
                string.Equals(account.Nickname, nickname, StringComparison.Ordinal));
        }
    }

    public AccountRecord? RecordLogin(uint uid, long loginUnixSeconds)
    {
        lock (_gate)
        {
            int index = _accounts.FindIndex(account => account.Uid == uid);
            if (index < 0)
            {
                return null;
            }

            AccountRecord updated = _accounts[index].WithLogin(loginUnixSeconds);
            _accounts[index] = updated;
            return updated;
        }
    }

    public uint GetNextUid()
    {
        lock (_gate)
        {
            if (LastRegisteredUid == uint.MaxValue)
            {
                throw new InvalidOperationException("UID 已用尽。");
            }

            return LastRegisteredUid + 1;
        }
    }

    public void Add(AccountRecord account)
    {
        ArgumentNullException.ThrowIfNull(account);

        lock (_gate)
        {
            if (FindByUid(account.Uid) != null)
            {
                throw new InvalidOperationException($"UID 已存在：{account.Uid}");
            }

            _accounts.Add(account);

            if (account.Uid > LastRegisteredUid)
            {
                LastRegisteredUid = account.Uid;
            }
        }
    }

    public bool TryAddAndSave(AccountRecord account, out string? error)
    {
        ArgumentNullException.ThrowIfNull(account);

        lock (_gate)
        {
            error = null;

            if (FindByUid(account.Uid) != null)
            {
                error = $"UID 已存在：{account.Uid}";
                return false;
            }

            if (_accounts.Any(existing =>
                    string.Equals(existing.Nickname, account.Nickname, StringComparison.Ordinal)))
            {
                error = "昵称已存在";
                return false;
            }

            uint previousLastUid = LastRegisteredUid;
            _accounts.Add(account);

            if (account.Uid > LastRegisteredUid)
            {
                LastRegisteredUid = account.Uid;
            }

            try
            {
                Save();
                return true;
            }
            catch (Exception ex)
            {
                _accounts.Remove(account);
                LastRegisteredUid = previousLastUid;
                error = ex.Message;
                return false;
            }
        }
    }

    public bool TryUpdateNickname(uint uid, string nickname, out string? error)
    {
        error = null;

        if (string.IsNullOrWhiteSpace(nickname))
        {
            error = "昵称不能为空。";
            return false;
        }

        lock (_gate)
        {
            int index = _accounts.FindIndex(account => account.Uid == uid);
            if (index < 0)
            {
                error = "账号不存在。";
                return false;
            }

            bool nicknameTaken = _accounts.Any(account =>
                account.Uid != uid &&
                string.Equals(account.Nickname, nickname, StringComparison.Ordinal));

            if (nicknameTaken)
            {
                error = "昵称已存在。";
                return false;
            }

            AccountRecord previous = _accounts[index];
            _accounts[index] = previous.WithNickname(nickname);

            try
            {
                Save();
                return true;
            }
            catch (Exception ex)
            {
                _accounts[index] = previous;
                error = ex.Message;
                return false;
            }
        }
    }

    public bool TryChangePassword(
        uint uid,
        string oldPasswordSha256Hex,
        string newPasswordSha256Hex,
        out string? error)
    {
        error = null;

        if (!PasswordHasher.TryNormalizeSha256Hex(newPasswordSha256Hex, out _))
        {
            error = "新密码必须是 64 位 SHA-256 十六进制字符串。";
            return false;
        }

        lock (_gate)
        {
            int index = _accounts.FindIndex(account => account.Uid == uid);
            if (index < 0)
            {
                error = "账号不存在。";
                return false;
            }

            AccountRecord previous = _accounts[index];

            if (!PasswordHasher.VerifySha256Hex(
                    oldPasswordSha256Hex,
                    previous.PasswordHash))
            {
                error = "旧密码错误。";
                return false;
            }

            _accounts[index] = previous.WithPassword(
                PasswordHasher.Sha256HexToField(newPasswordSha256Hex));

            try
            {
                Save();
                return true;
            }
            catch (Exception ex)
            {
                _accounts[index] = previous;
                error = ex.Message;
                return false;
            }
        }
    }

    public bool Remove(uint uid)
    {
        lock (_gate)
        {
            int index = _accounts.FindIndex(account => account.Uid == uid);
            if (index < 0)
            {
                return false;
            }

            _accounts.RemoveAt(index);
            return true;
        }
    }
}
