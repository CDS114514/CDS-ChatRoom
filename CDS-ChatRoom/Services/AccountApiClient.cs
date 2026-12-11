using System;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using CDS_ChatRoom.Models;

namespace CDS_ChatRoom.Services;

public sealed record RegisterResult(bool Success, string? Nickname, uint Uid, string? Reason);

public sealed record LoginResult(bool Success, string? Token, string? Reason);

public sealed record ChangePasswordResult(bool Success, string? Reason);

public static class AccountApiClient
{
    private static readonly HttpClient Http = new()
    {
        Timeout = TimeSpan.FromSeconds(15)
    };

    public static async Task<RegisterResult> RegisterAsync(
        string nickname,
        string password,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var settings = SettingsService.Current;
            Uri url = BuildApiUrl(settings.ServerAddress, settings.HttpApiPort, "/register");

            var request = new RegisterApiRequest
            {
                Nickname = nickname,
                Password = PasswordHash.ComputeSha256Hex(password)
            };

            string requestJson = JsonSerializer.Serialize(
                request,
                ApiJsonContext.Default.RegisterApiRequest);

            using var content = new StringContent(requestJson, Encoding.UTF8, "application/json");
            using HttpResponseMessage response = await Http.PostAsync(url, content, cancellationToken);
            string responseJson = await response.Content.ReadAsStringAsync(cancellationToken);

            RegisterApiResponse? result = JsonSerializer.Deserialize(
                responseJson,
                ApiJsonContext.Default.RegisterApiResponse);

            if (result == null)
            {
                return new RegisterResult(false, null, 0, "服务器返回内容为空。");
            }

            if (result.Success == 1)
            {
                return new RegisterResult(true, result.Nickname, result.Uid, null);
            }

            return new RegisterResult(
                false,
                null,
                0,
                string.IsNullOrWhiteSpace(result.Reason) ? "注册失败。" : result.Reason);
        }
        catch (TaskCanceledException)
        {
            return new RegisterResult(false, null, 0, "请求超时，请检查服务器地址和端口。");
        }
        catch (HttpRequestException)
        {
            return new RegisterResult(false, null, 0, "无法连接服务器，请检查服务器是否启动。");
        }
        catch (UriFormatException)
        {
            return new RegisterResult(false, null, 0, "服务器地址格式不正确。");
        }
        catch (JsonException)
        {
            return new RegisterResult(false, null, 0, "服务器响应格式错误。");
        }
        catch (Exception ex)
        {
            return new RegisterResult(false, null, 0, $"注册失败：{ex.Message}");
        }
    }

    public static async Task<LoginResult> LoginAsync(
        string nickname,
        string password,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var settings = SettingsService.Current;
            Uri url = BuildApiUrl(settings.ServerAddress, settings.HttpApiPort, "/login");

            var request = new LoginApiRequest
            {
                Nickname = nickname,
                Password = PasswordHash.ComputeSha256Hex(password)
            };

            string requestJson = JsonSerializer.Serialize(
                request,
                ApiJsonContext.Default.LoginApiRequest);

            using var content = new StringContent(requestJson, Encoding.UTF8, "application/json");
            using HttpResponseMessage response = await Http.PostAsync(url, content, cancellationToken);
            string responseJson = await response.Content.ReadAsStringAsync(cancellationToken);

            LoginApiResponse? result = JsonSerializer.Deserialize(
                responseJson,
                ApiJsonContext.Default.LoginApiResponse);

            if (result == null)
            {
                return new LoginResult(false, null, "服务器返回内容为空。");
            }

            if (result.Success == 1 && !string.IsNullOrWhiteSpace(result.Token))
            {
                return new LoginResult(true, result.Token, null);
            }

            return new LoginResult(
                false,
                null,
                string.IsNullOrWhiteSpace(result.Reason) ? "登录失败。" : result.Reason);
        }
        catch (TaskCanceledException)
        {
            return new LoginResult(false, null, "请求超时，请检查服务器地址和端口。");
        }
        catch (HttpRequestException)
        {
            return new LoginResult(false, null, "无法连接服务器，请检查服务器是否启动。");
        }
        catch (UriFormatException)
        {
            return new LoginResult(false, null, "服务器地址格式不正确。");
        }
        catch (JsonException)
        {
            return new LoginResult(false, null, "服务器响应格式错误。");
        }
        catch (Exception ex)
        {
            return new LoginResult(false, null, $"登录失败：{ex.Message}");
        }
    }

    public static async Task<ChangePasswordResult> ChangePasswordAsync(
        string nickname,
        string oldPassword,
        string newPassword,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var settings = SettingsService.Current;
            Uri url = BuildApiUrl(
                settings.ServerAddress,
                settings.HttpApiPort,
                "/change-password");

            var request = new ChangePasswordApiRequest
            {
                Nickname = nickname,
                OldPassword = PasswordHash.ComputeSha256Hex(oldPassword),
                NewPassword = PasswordHash.ComputeSha256Hex(newPassword)
            };

            string requestJson = JsonSerializer.Serialize(
                request,
                ApiJsonContext.Default.ChangePasswordApiRequest);

            using var content = new StringContent(requestJson, Encoding.UTF8, "application/json");
            using HttpResponseMessage response = await Http.PostAsync(url, content, cancellationToken);
            string responseJson = await response.Content.ReadAsStringAsync(cancellationToken);

            ChangePasswordApiResponse? result = JsonSerializer.Deserialize(
                responseJson,
                ApiJsonContext.Default.ChangePasswordApiResponse);

            if (result == null)
            {
                return new ChangePasswordResult(false, "服务器返回内容为空。");
            }

            if (result.Success == 1)
            {
                return new ChangePasswordResult(true, null);
            }

            return new ChangePasswordResult(
                false,
                string.IsNullOrWhiteSpace(result.Reason)
                    ? "修改密码失败。"
                    : result.Reason);
        }
        catch (TaskCanceledException)
        {
            return new ChangePasswordResult(false, "请求超时，请检查服务器地址和端口。");
        }
        catch (HttpRequestException)
        {
            return new ChangePasswordResult(false, "无法连接服务器，请检查服务器是否启动。");
        }
        catch (UriFormatException)
        {
            return new ChangePasswordResult(false, "服务器地址格式不正确。");
        }
        catch (JsonException)
        {
            return new ChangePasswordResult(false, "服务器响应格式错误。");
        }
        catch (Exception ex)
        {
            return new ChangePasswordResult(false, $"修改密码失败：{ex.Message}");
        }
    }

    private static Uri BuildApiUrl(string serverAddress, int port, string path)
    {
        var baseUri = new Uri(serverAddress, UriKind.Absolute);
        var builder = new UriBuilder(baseUri)
        {
            Port = port,
            Path = path,
            Query = string.Empty
        };

        return builder.Uri;
    }
}
