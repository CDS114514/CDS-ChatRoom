using System.Text.Json.Serialization;

namespace CDS_ChatRoom.Models;

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
[JsonSerializable(typeof(RegisterApiRequest))]
[JsonSerializable(typeof(RegisterApiResponse))]
[JsonSerializable(typeof(LoginApiRequest))]
[JsonSerializable(typeof(LoginApiResponse))]
[JsonSerializable(typeof(ChangePasswordApiRequest))]
[JsonSerializable(typeof(ChangePasswordApiResponse))]
internal partial class ApiJsonContext : JsonSerializerContext
{
}
