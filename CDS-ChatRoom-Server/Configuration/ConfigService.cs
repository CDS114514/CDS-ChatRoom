using System.Text.Json;
using CDS_ChatRoom_Server.Serialization;

namespace CDS_ChatRoom_Server.Configuration;

public static class ConfigService
{
    public static string ConfigPath =>
        Path.Combine(AppContext.BaseDirectory, "config.json");

    public static ServerConfig LoadOrCreate()
    {
        if (!File.Exists(ConfigPath))
        {
            var defaults = new ServerConfig();
            Save(defaults);
            return defaults;
        }

        string json = File.ReadAllText(ConfigPath);
        var config = JsonSerializer.Deserialize(json, ConfigJsonContext.Default.ServerConfig);

        if (config == null)
        {
            throw new InvalidDataException("config.json 内容为空。");
        }

        config.Validate();
        return config;
    }

    public static void Save(ServerConfig config)
    {
        ArgumentNullException.ThrowIfNull(config);
        config.Validate();

        string json = JsonSerializer.Serialize(config, ConfigJsonContext.Default.ServerConfig);
        File.WriteAllText(ConfigPath, json);
    }
}
