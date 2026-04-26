namespace PsTuiDashboard.App;

public sealed class AppRuntimeContext
{
    public AppRuntimeContext(string rootDirectory)
    {
        RootDirectory = rootDirectory;
    }

    public string RootDirectory { get; }

    public string ConfigPath => Path.Combine(RootDirectory, "appsettings.json");

    public string HistoryPath => Path.Combine(RootDirectory, "history.json");

    public string SnippetsPath => Path.Combine(RootDirectory, "snippets.json");
}
