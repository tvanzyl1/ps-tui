using System.Diagnostics;
using System.Text;
using PsTuiDashboard.Models;

namespace PsTuiDashboard.App;

public sealed class PersistentShellSession : IDisposable
{
    private const string SentinelPrefix = "__PSTUI_DONE__:";
    private readonly AppConfig _config;
    private readonly Action<string> _onStdOut;
    private readonly Action<string> _onStdErr;
    private readonly object _gate = new();
    private Process? _process;
    private TaskCompletionSource<CommandResult>? _currentCommand;
    private string _currentCommandText = "";
    private DateTimeOffset _currentStartedAt;
    private bool _disposed;

    public PersistentShellSession(AppConfig config, string workingDirectory, Action<string> onStdOut, Action<string> onStdErr)
    {
        _config = config;
        WorkingDirectory = workingDirectory;
        _onStdOut = onStdOut;
        _onStdErr = onStdErr;
    }

    public string WorkingDirectory { get; private set; }

    public bool IsRunning => _process is { HasExited: false };

    public bool IsCommandRunning
    {
        get
        {
            lock (_gate)
            {
                return _currentCommand is not null;
            }
        }
    }

    public Task StartAsync()
    {
        if (IsRunning)
        {
            return Task.CompletedTask;
        }

        var process = new Process();
        var startInfo = process.StartInfo;
        startInfo.FileName = _config.ShellPath;
        startInfo.WorkingDirectory = WorkingDirectory;
        startInfo.UseShellExecute = false;
        startInfo.RedirectStandardInput = true;
        startInfo.RedirectStandardOutput = true;
        startInfo.RedirectStandardError = true;
        startInfo.StandardInputEncoding = Encoding.UTF8;
        startInfo.StandardOutputEncoding = Encoding.UTF8;
        startInfo.StandardErrorEncoding = Encoding.UTF8;
        startInfo.CreateNoWindow = true;
        startInfo.ArgumentList.Add("-NoLogo");

        if (_config.UseNoProfile)
        {
            startInfo.ArgumentList.Add("-NoProfile");
        }

        startInfo.ArgumentList.Add("-NoExit");

        process.EnableRaisingEvents = true;
        process.OutputDataReceived += (_, args) =>
        {
            if (args.Data is null)
            {
                return;
            }

            if (TryCompleteCommand(args.Data))
            {
                return;
            }

            _onStdOut(args.Data);
        };
        process.ErrorDataReceived += (_, args) =>
        {
            if (args.Data is not null)
            {
                _onStdErr(args.Data);
            }
        };
        process.Exited += (_, _) =>
        {
            var exitCode = 0;
            try
            {
                exitCode = process.ExitCode;
            }
            catch
            {
                // Process may already be disposed during shutdown.
            }

            _onStdErr($"Shell process exited with code {exitCode}.");
            CompleteRunningCommand(exitCode == 0 ? -1 : exitCode);
        };

        try
        {
            if (!process.Start())
            {
                _onStdErr("The persistent shell process could not be started.");
                return Task.CompletedTask;
            }

            _process = process;
            process.BeginOutputReadLine();
            process.BeginErrorReadLine();
            _onStdOut($"Started persistent shell: {_config.ShellPath}");
        }
        catch (Exception ex)
        {
            _onStdErr($"Failed to start shell '{_config.ShellPath}': {ex.Message}");
        }

        return Task.CompletedTask;
    }

    public async Task<CommandResult> RunAsync(string command, CancellationToken cancellationToken)
    {
        if (!IsRunning)
        {
            await StartAsync().ConfigureAwait(false);
        }

        if (_process is null || _process.HasExited)
        {
            return new CommandResult
            {
                Command = command,
                ExitCode = -1,
                StartedAt = DateTimeOffset.Now,
                FinishedAt = DateTimeOffset.Now
            };
        }

        TaskCompletionSource<CommandResult> commandCompletion;
        lock (_gate)
        {
            if (_currentCommand is not null)
            {
                throw new InvalidOperationException("A command is already running in this session.");
            }

            _currentCommandText = command;
            _currentStartedAt = DateTimeOffset.Now;
            commandCompletion = new TaskCompletionSource<CommandResult>(TaskCreationOptions.RunContinuationsAsynchronously);
            _currentCommand = commandCompletion;
        }

        using var registration = cancellationToken.Register(() =>
        {
            try
            {
                if (_process is { HasExited: false })
                {
                    _process.Kill(entireProcessTree: true);
                }
            }
            catch
            {
                // Ignore cancellation race with a naturally exiting shell.
            }

            CompleteRunningCommand(-2);
        });

        await _process.StandardInput.WriteLineAsync(command).ConfigureAwait(false);
        await _process.StandardInput.WriteLineAsync("$__pstui_success = $?; $__pstui_ec = if ($__pstui_success) { 0 } elseif ($global:LASTEXITCODE -is [int]) { [int]$global:LASTEXITCODE } else { 1 }; Write-Output \"__PSTUI_DONE__:${__pstui_ec}:$((Get-Location).ProviderPath)\"").ConfigureAwait(false);
        await _process.StandardInput.FlushAsync(cancellationToken).ConfigureAwait(false);

        return await commandCompletion.Task.ConfigureAwait(false);
    }

    public void Restart(string workingDirectory)
    {
        Stop();
        WorkingDirectory = workingDirectory;
        _ = StartAsync();
    }

    public void Stop()
    {
        try
        {
            if (_process is { HasExited: false })
            {
                _process.StandardInput.WriteLine("exit");
                if (!_process.WaitForExit(500))
                {
                    _process.Kill(entireProcessTree: true);
                }
            }
        }
        catch
        {
            // Best-effort shutdown.
        }
        finally
        {
            _process?.Dispose();
            _process = null;
            CompleteRunningCommand(-1);
        }
    }

    private bool TryCompleteCommand(string line)
    {
        if (!line.StartsWith(SentinelPrefix, StringComparison.Ordinal))
        {
            return false;
        }

        var remainder = line[SentinelPrefix.Length..];
        var parts = remainder.Split(':', 2);
        var exitCode = int.TryParse(parts[0], out var parsed) ? parsed : 0;
        if (parts.Length > 1 && !string.IsNullOrWhiteSpace(parts[1]))
        {
            WorkingDirectory = parts[1];
        }

        CompleteRunningCommand(exitCode);
        return true;
    }

    private void CompleteRunningCommand(int exitCode)
    {
        TaskCompletionSource<CommandResult>? completion;
        string command;
        DateTimeOffset startedAt;

        lock (_gate)
        {
            completion = _currentCommand;
            if (completion is null)
            {
                return;
            }

            command = _currentCommandText;
            startedAt = _currentStartedAt;
            _currentCommand = null;
            _currentCommandText = "";
        }

        completion.TrySetResult(new CommandResult
        {
            Command = command,
            ExitCode = exitCode,
            StartedAt = startedAt,
            FinishedAt = DateTimeOffset.Now
        });
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        Stop();
    }
}
