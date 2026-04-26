using System.Text.Json;
using PsTuiDashboard.Models;

namespace PsTuiDashboard.App;

public sealed class ConfigService
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = null,
        WriteIndented = true
    };

    private readonly AppRuntimeContext _context;

    public ConfigService(AppRuntimeContext context)
    {
        _context = context;
    }

    public (AppConfig Config, IReadOnlyList<string> Messages) Load()
    {
        var messages = new List<string>();

        if (!File.Exists(_context.ConfigPath))
        {
            var defaults = new AppConfig();
            Save(defaults);
            messages.Add($"Created default config at {_context.ConfigPath}.");
            return (defaults, messages);
        }

        try
        {
            var json = File.ReadAllText(_context.ConfigPath);
            var config = JsonSerializer.Deserialize<AppConfig>(json, JsonOptions) ?? new AppConfig();
            Normalize(config);
            return (config, messages);
        }
        catch (Exception ex)
        {
            messages.Add($"Config could not be read. Defaults were used. {ex.Message}");
            var defaults = new AppConfig();
            Save(defaults);
            return (defaults, messages);
        }
    }

    public void Save(AppConfig config)
    {
        Normalize(config);
        var json = JsonSerializer.Serialize(config, JsonOptions);
        File.WriteAllText(_context.ConfigPath, json);
    }

    public int GetSafeHistoryLimit(AppConfig config)
    {
        return Math.Max(1, config.MaxHistoryItems);
    }

    private static void Normalize(AppConfig config)
    {
        if (string.IsNullOrWhiteSpace(config.StartDirectory))
        {
            config.StartDirectory = @"C:\source";
        }

        if (string.IsNullOrWhiteSpace(config.ShellPath))
        {
            config.ShellPath = "pwsh";
        }

        if (config.MaxHistoryItems <= 0)
        {
            config.MaxHistoryItems = 500;
        }

        if (config.MaxOutputLinesPerSession <= 0)
        {
            config.MaxOutputLinesPerSession = 5000;
        }

        if (string.IsNullOrWhiteSpace(config.DefaultLogDirectory))
        {
            config.DefaultLogDirectory = "logs";
        }
    }

    public int GetSafeOutputLimit(AppConfig config)
    {
        return Math.Max(100, config.MaxOutputLinesPerSession);
    }
}
