using PsTuiDashboard.Models;

namespace PsTuiDashboard.App;

public sealed class WorkingDirectoryService
{
    private readonly AppConfig _config;

    public WorkingDirectoryService(AppConfig config)
    {
        _config = config;
        CurrentDirectory = config.StartDirectory;
    }

    public string CurrentDirectory { get; private set; }

    public bool TryInitialize(out string message)
    {
        if (Directory.Exists(_config.StartDirectory))
        {
            CurrentDirectory = Path.GetFullPath(_config.StartDirectory);
            message = string.Empty;
            return true;
        }

        CurrentDirectory = Environment.CurrentDirectory;
        message = $"StartDirectory '{_config.StartDirectory}' does not exist. Using '{CurrentDirectory}' instead.";
        return false;
    }

    public bool TryChangeDirectory(string? target, out string message)
    {
        var resolved = ResolvePath(string.IsNullOrWhiteSpace(target) ? _config.StartDirectory : target!);

        if (!Directory.Exists(resolved))
        {
            message = $"Directory not found: {resolved}";
            return false;
        }

        CurrentDirectory = resolved;
        message = $"Current directory: {CurrentDirectory}";
        return true;
    }

    public string ResolvePath(string path)
    {
        if (Path.IsPathRooted(path))
        {
            return Path.GetFullPath(path);
        }

        return Path.GetFullPath(Path.Combine(CurrentDirectory, path));
    }
}
