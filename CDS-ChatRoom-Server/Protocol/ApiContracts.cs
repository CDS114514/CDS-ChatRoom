namespace CDS_ChatRoom_Server.Protocol;

public sealed class RegisterRequest
{
    public string? Nickname { get; set; }

    public string? Password { get; set; }
}

public sealed class RegisterSuccessResponse
{
    public int Success { get; set; } = 1;

    public string Nickname { get; set; } = string.Empty;

    public uint Uid { get; set; }
}

public sealed class LoginRequest
{
    public string? Nickname { get; set; }

    public string? Password { get; set; }
}

public sealed class LoginSuccessResponse
{
    public int Success { get; set; } = 1;

    public string Token { get; set; } = string.Empty;
}

public sealed class ChangePasswordRequest
{
    public string? Nickname { get; set; }

    public string? OldPassword { get; set; }

    public string? NewPassword { get; set; }
}

public sealed class ChangePasswordSuccessResponse
{
    public int Success { get; set; } = 1;
}

public sealed class ErrorResponse
{
    public int Success { get; set; }

    public string Reason { get; set; } = string.Empty;
}
