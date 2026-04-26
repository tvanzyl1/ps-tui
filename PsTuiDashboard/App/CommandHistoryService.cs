using System.Text.Json;
using PsTuiDashboard.Models;

namespace PsTuiDashboard.App;

public sealed class CommandHistoryService
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = null,
        WriteIndented = true
    };

    private readonly AppRuntimeContext _context;
    private readonly ConfigService _configService;

    public CommandHistoryService(AppRuntimeContext context, ConfigService configService)
    {
        _context = context;
        _configService = configService;
    }

    public (List<CommandHistoryItem> History, IReadOnlyList<string> Messages) Load()
    {
        var messages = new List<string>();

        if (!File.Exists(_context.HistoryPath))
        {
            Save([], new Models.AppConfig());
            messages.Add($"Created new history file at {_context.HistoryPath}.");
            return ([], messages);
        }

        try
        {
            var json = File.ReadAllText(_context.HistoryPath);
            var history = JsonSerializer.Deserialize<List<CommandHistoryItem>>(json, JsonOptions) ?? [];
            return (history, messages);
        }
        catch (Exception ex)
        {
            messages.Add($"History could not be read. Starting with an empty history. {ex.Message}");
            Save([], new Models.AppConfig());
            return ([], messages);
        }
    }

    public void Save(IReadOnlyList<CommandHistoryItem> history, Models.AppConfig config)
    {
        var trimmed = history
            .TakeLast(_configService.GetSafeHistoryLimit(config))
            .ToList();

        var json = JsonSerializer.Serialize(trimmed, JsonOptions);
        File.WriteAllText(_context.HistoryPath, json);
    }
}
