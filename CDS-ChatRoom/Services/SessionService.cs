namespace CDS_ChatRoom.Services;

public static class SessionService
{
    public static string? Token { get; private set; }

    public static string? Nickname { get; private set; }

    public static uint Uid { get; private set; }

    public static bool IsLoggedIn => !string.IsNullOrEmpty(Token);

    public static void SetLogin(string token, string nickname, uint uid = 0)
    {
        Token = token;
        Nickname = nickname;
        Uid = uid;
    }

    public static void UpdateNickname(string nickname)
    {
        Nickname = nickname;
    }

    public static void Clear()
    {
        Token = null;
        Nickname = null;
        Uid = 0;
    }
}
