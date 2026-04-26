using System.Text.Json;
using PsTuiDashboard.Models;

namespace PsTuiDashboard.App;

public sealed class SnippetService
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = null,
        WriteIndented = true
    };

    private readonly AppRuntimeContext _context;

    public SnippetService(AppRuntimeContext context)
    {
        _context = context;
    }

    public (List<CommandSnippet> Snippets, IReadOnlyList<string> Messages) Load()
    {
        var messages = new List<string>();

        if (!File.Exists(_context.SnippetsPath))
        {
            var samples = CreateSamples();
            Save(samples);
            messages.Add($"Created sample snippets at {_context.SnippetsPath}.");
            return (samples, messages);
        }

        try
        {
            var json = File.ReadAllText(_context.SnippetsPath);
            var snippets = JsonSerializer.Deserialize<List<CommandSnippet>>(json, JsonOptions) ?? [];
            return (snippets, messages);
        }
        catch (Exception ex)
        {
            messages.Add($"Snippets could not be read. Sample snippets were loaded. {ex.Message}");
            var samples = CreateSamples();
            Save(samples);
            return (samples, messages);
        }
    }

    public void Save(IReadOnlyList<CommandSnippet> snippets)
    {
        var json = JsonSerializer.Serialize(snippets, JsonOptions);
        File.WriteAllText(_context.SnippetsPath, json);
    }

    private static List<CommandSnippet> CreateSamples() =>
    [
        new()
        {
            Name = "Git Update Main",
            Command = "git fetch upstream; git checkout main; git merge upstream/main; git push origin main",
            Description = "Updates local and origin main from upstream.",
            Category = "Git"
        },
        new()
        {
            Name = "Winget Update All",
            Command = "winget upgrade --all --silent --accept-package-agreements --accept-source-agreements",
            Description = "Updates all upgradeable winget packages silently.",
            Category = "Windows"
        }
    ];
}
