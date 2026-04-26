namespace PsTuiDashboard.Models;

public sealed class CommandResult
{
    public string Command { get; set; } = string.Empty;

    public int ExitCode { get; set; }

    public DateTimeOffset StartedAt { get; set; }

    public DateTimeOffset FinishedAt { get; set; }
}
