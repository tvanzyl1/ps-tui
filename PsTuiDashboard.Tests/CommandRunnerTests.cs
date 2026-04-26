using PsTuiDashboard.App;
using PsTuiDashboard.Models;

namespace PsTuiDashboard.Tests;

public sealed class CommandRunnerTests
{
    [Fact]
    public async Task RunAsync_WhenShellMissing_ReturnsFailureAndReportsError()
    {
        var runner = new CommandRunner();
        var errors = new List<string>();
        var config = new AppConfig
        {
            ShellPath = $"missing-pstui-shell-{Guid.NewGuid():N}",
            UseNoProfile = true
        };

        var result = await runner.RunAsync(
            "Write-Output hello",
            Environment.CurrentDirectory,
            config,
            _ => { },
            errors.Add,
            CancellationToken.None);

        Assert.Equal(-1, result.ExitCode);
        Assert.Equal("Write-Output hello", result.Command);
        Assert.Contains(errors, error => error.Contains("Failed to start shell", StringComparison.Ordinal));
    }
}
