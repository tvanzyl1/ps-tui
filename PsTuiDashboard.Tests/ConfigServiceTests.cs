using System.Text.Json;
using PsTuiDashboard.App;
using PsTuiDashboard.Models;

namespace PsTuiDashboard.Tests;

public sealed class ConfigServiceTests
{
    [Fact]
    public void Load_WhenConfigMissing_CreatesDefaultConfig()
    {
        using var temp = new TemporaryAppDirectory();
        var service = new ConfigService(temp.Context);

        var (config, messages) = service.Load();

        Assert.True(File.Exists(temp.Context.ConfigPath));
        Assert.Equal("pwsh", config.ShellPath);
        Assert.True(config.UsePersistentShell);
        Assert.Contains(messages, message => message.Contains("Created default config", StringComparison.Ordinal));
    }

    [Fact]
    public void Load_WhenConfigInvalid_UsesDefaultsAndRewritesFile()
    {
        using var temp = new TemporaryAppDirectory();
        File.WriteAllText(temp.Context.ConfigPath, "{ invalid json");
        var service = new ConfigService(temp.Context);

        var (config, messages) = service.Load();

        Assert.Equal("pwsh", config.ShellPath);
        Assert.Equal(5000, config.MaxOutputLinesPerSession);
        Assert.Contains(messages, message => message.Contains("Config could not be read", StringComparison.Ordinal));

        var rewritten = File.ReadAllText(temp.Context.ConfigPath);
        var loaded = JsonSerializer.Deserialize<AppConfig>(rewritten);
        Assert.NotNull(loaded);
    }

    [Fact]
    public void Save_NormalizesUnsafeValues()
    {
        using var temp = new TemporaryAppDirectory();
        var service = new ConfigService(temp.Context);
        var config = new AppConfig
        {
            StartDirectory = "",
            ShellPath = "",
            MaxHistoryItems = -5,
            MaxOutputLinesPerSession = 0,
            DefaultLogDirectory = " "
        };

        service.Save(config);

        Assert.Equal(@"C:\source", config.StartDirectory);
        Assert.Equal("pwsh", config.ShellPath);
        Assert.Equal(500, config.MaxHistoryItems);
        Assert.Equal(5000, config.MaxOutputLinesPerSession);
        Assert.Equal("logs", config.DefaultLogDirectory);
    }
}
