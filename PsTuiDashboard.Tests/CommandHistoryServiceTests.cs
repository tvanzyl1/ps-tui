using System.Text.Json;
using PsTuiDashboard.App;
using PsTuiDashboard.Models;

namespace PsTuiDashboard.Tests;

public sealed class CommandHistoryServiceTests
{
    [Fact]
    public void Save_TrimsToConfiguredLimitKeepingNewestItems()
    {
        using var temp = new TemporaryAppDirectory();
        var configService = new ConfigService(temp.Context);
        var service = new CommandHistoryService(temp.Context, configService);
        var config = new AppConfig { MaxHistoryItems = 2 };
        var history = new[]
        {
            CreateItem("first"),
            CreateItem("second"),
            CreateItem("third")
        };

        service.Save(history, config);

        var saved = JsonSerializer.Deserialize<List<CommandHistoryItem>>(File.ReadAllText(temp.Context.HistoryPath));
        Assert.NotNull(saved);
        Assert.Collection(
            saved,
            item => Assert.Equal("second", item.Command),
            item => Assert.Equal("third", item.Command));
    }

    [Fact]
    public void Load_WhenHistoryInvalid_ReturnsEmptyHistoryAndRewritesFile()
    {
        using var temp = new TemporaryAppDirectory();
        File.WriteAllText(temp.Context.HistoryPath, "nope");
        var configService = new ConfigService(temp.Context);
        var service = new CommandHistoryService(temp.Context, configService);

        var (history, messages) = service.Load();

        Assert.Empty(history);
        Assert.Contains(messages, message => message.Contains("History could not be read", StringComparison.Ordinal));
        Assert.Equal("[]", File.ReadAllText(temp.Context.HistoryPath).Trim());
    }

    private static CommandHistoryItem CreateItem(string command) =>
        new()
        {
            Command = command,
            ExecutedAt = DateTimeOffset.Now,
            WorkingDirectory = Environment.CurrentDirectory,
            ExitCode = 0
        };
}
