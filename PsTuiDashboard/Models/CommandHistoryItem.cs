namespace PsTuiDashboard.Models;

public sealed class CommandHistoryItem
{
    public string Command { get; set; } = string.Empty;

    public DateTimeOffset ExecutedAt { get; set; }

    public string WorkingDirectory { get; set; } = string.Empty;

    public int ExitCode { get; set; }
}
