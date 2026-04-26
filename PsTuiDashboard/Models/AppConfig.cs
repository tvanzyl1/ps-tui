namespace PsTuiDashboard.Models;

public sealed class AppConfig
{
    public string StartDirectory { get; set; } = @"C:\source";

    public int MaxHistoryItems { get; set; } = 500;

    public int MaxOutputLinesPerSession { get; set; } = 5000;

    public string ShellPath { get; set; } = "pwsh";

    public bool UseNoProfile { get; set; } = true;

    public bool UsePersistentShell { get; set; } = true;

    public bool ShowTimestamps { get; set; } = false;

    public bool SaveFailedCommandsToHistory { get; set; } = true;

    public string DefaultLogDirectory { get; set; } = "logs";
}
