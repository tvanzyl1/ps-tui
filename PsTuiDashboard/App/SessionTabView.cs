using PsTuiDashboard.Models;

namespace PsTuiDashboard.App;

public sealed class SessionTabView : IDisposable
{
    private readonly ConfigService _configService;
    private readonly AppConfig _config;

    public SessionTabView(
        string name,
        string workingDirectory,
        AppConfig config,
        ConfigService configService,
        Action<SessionTabView, string> onOutput)
    {
        _config = config;
        _configService = configService;
        State = new ShellSessionState
        {
            Name = name,
            WorkingDirectory = workingDirectory
        };

        Shell = new PersistentShellSession(
            config,
            workingDirectory,
            line => onOutput(this, line),
            line => onOutput(this, line));
    }

    public ShellSessionState State { get; }

    public PersistentShellSession Shell { get; }

    public CancellationTokenSource? CurrentExecutionCts { get; set; }

    public List<string> InputHistory { get; } = [];

    public int InputHistoryIndex { get; set; }

    public bool IsRunningCommand => CurrentExecutionCts is not null || Shell.IsCommandRunning;

    public void AppendOutput(string line)
    {
        State.OutputLines.Add(line);
        var maxLines = _configService.GetSafeOutputLimit(_config);
        while (State.OutputLines.Count > maxLines)
        {
            State.OutputLines.RemoveAt(0);
        }
    }

    public void ClearOutput() => State.OutputLines.Clear();

    public string OutputText => string.Join(Environment.NewLine, State.OutputLines);

    public void Dispose()
    {
        CurrentExecutionCts?.Cancel();
        CurrentExecutionCts?.Dispose();
        Shell.Dispose();
    }
}
