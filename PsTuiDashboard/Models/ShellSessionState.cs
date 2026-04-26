namespace PsTuiDashboard.Models;

public sealed class ShellSessionState
{
    public string Name { get; set; } = "default";

    public string WorkingDirectory { get; set; } = Environment.CurrentDirectory;

    public string CurrentInput { get; set; } = "";

    public List<string> OutputLines { get; } = [];
}
