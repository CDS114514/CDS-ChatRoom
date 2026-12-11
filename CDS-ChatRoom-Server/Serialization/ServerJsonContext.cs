using System.Text.Json.Serialization;
using CDS_ChatRoom_Server.Configuration;
using CDS_ChatRoom_Server.Protocol;

namespace CDS_ChatRoom_Server.Serialization;

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
[JsonSerializable(typeof(RegisterRequest))]
[JsonSerializable(typeof(RegisterSuccessResponse))]
[JsonSerializable(typeof(LoginRequest))]
[JsonSerializable(typeof(LoginSuccessResponse))]
[JsonSerializable(typeof(ChangePasswordRequest))]
[JsonSerializable(typeof(ChangePasswordSuccessResponse))]
[JsonSerializable(typeof(ErrorResponse))]
internal partial class ServerJsonContext : JsonSerializerContext
{
}

[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    WriteIndented = true)]
[JsonSerializable(typeof(ServerConfig))]
internal partial class ConfigJsonContext : JsonSerializerContext
{
}
