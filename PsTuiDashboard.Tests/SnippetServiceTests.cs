using PsTuiDashboard.App;

namespace PsTuiDashboard.Tests;

public sealed class SnippetServiceTests
{
    [Fact]
    public void Load_WhenSnippetsMissing_CreatesSamples()
    {
        using var temp = new TemporaryAppDirectory();
        var service = new SnippetService(temp.Context);

        var (snippets, messages) = service.Load();

        Assert.True(File.Exists(temp.Context.SnippetsPath));
        Assert.Contains(snippets, snippet => snippet.Name == "Git Update Main");
        Assert.Contains(messages, message => message.Contains("Created sample snippets", StringComparison.Ordinal));
    }

    [Fact]
    public void Load_WhenSnippetsInvalid_ReturnsSamplesAndRewritesFile()
    {
        using var temp = new TemporaryAppDirectory();
        File.WriteAllText(temp.Context.SnippetsPath, "{ nope");
        var service = new SnippetService(temp.Context);

        var (snippets, messages) = service.Load();

        Assert.Contains(snippets, snippet => snippet.Name == "Winget Update All");
        Assert.Contains(messages, message => message.Contains("Snippets could not be read", StringComparison.Ordinal));
        Assert.StartsWith("[", File.ReadAllText(temp.Context.SnippetsPath).Trim(), StringComparison.Ordinal);
    }
}
