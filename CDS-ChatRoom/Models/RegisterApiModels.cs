namespace CDS_ChatRoom.Models;

public sealed class RegisterApiRequest
{
    public string Nickname { get; set; } = string.Empty;

    public string Password { get; set; } = string.Empty;
}

public sealed class RegisterApiResponse
{
    public int Success { get; set; }

    public string? Nickname { get; set; }

    public uint Uid { get; set; }

    public string? Reason { get; set; }
}

public sealed class LoginApiRequest
{
    public string Nickname { get; set; } = string.Empty;

    public string Password { get; set; } = string.Empty;
}

public sealed class LoginApiResponse
{
    public int Success { get; set; }

    public string? Token { get; set; }

    public string? Reason { get; set; }
}

public sealed class ChangePasswordApiRequest
{
    public string Nickname { get; set; } = string.Empty;

    public string OldPassword { get; set; } = string.Empty;

    public string NewPassword { get; set; } = string.Empty;
}

public sealed class ChangePasswordApiResponse
{
    public int Success { get; set; }

    public string? Reason { get; set; }
}
