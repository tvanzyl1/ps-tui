using PsTuiDashboard.App;
using PsTuiDashboard.Models;

namespace PsTuiDashboard.Tests;

public sealed class CommandSearchServiceTests
{
    [Fact]
    public void Search_FiltersCaseInsensitivelyAndOrdersNewestFirst()
    {
        var service = new CommandSearchService();
        var oldMatch = CreateItem("git status", DateTimeOffset.Parse("2026-01-01T00:00:00Z"));
        var newMatch = CreateItem("GIT pull", DateTimeOffset.Parse("2026-01-02T00:00:00Z"));
        var nonMatch = CreateItem("dotnet build", DateTimeOffset.Parse("2026-01-03T00:00:00Z"));

        var results = service.Search([oldMatch, newMatch, nonMatch], "git");

        Assert.Collection(
            results,
            item => Assert.Equal("GIT pull", item.Command),
            item => Assert.Equal("git status", item.Command));
    }

    [Fact]
    public void Search_WithBlankQuery_ReturnsNewestHundredItems()
    {
        var service = new CommandSearchService();
        var history = Enumerable.Range(0, 120)
            .Select(index => CreateItem($"command {index}", DateTimeOffset.UnixEpoch.AddMinutes(index)))
            .ToList();

        var results = service.Search(history, "");

        Assert.Equal(100, results.Count);
        Assert.Equal("command 119", results[0].Command);
        Assert.Equal("command 20", results[^1].Command);
    }

    private static CommandHistoryItem CreateItem(string command, DateTimeOffset executedAt) =>
        new()
        {
            Command = command,
            ExecutedAt = executedAt,
            WorkingDirectory = "C:\\source",
            ExitCode = 0
        };
}
