using System.Diagnostics;
using System.Text;
using PsTuiDashboard.Models;

namespace PsTuiDashboard.App;

public sealed class CommandRunner
{
    public async Task<CommandResult> RunAsync(
        string command,
        string workingDirectory,
        AppConfig config,
        Action<string> onStdOut,
        Action<string> onStdErr,
        CancellationToken cancellationToken)
    {
        var startedAt = DateTimeOffset.Now;

        using var process = new Process();
        var startInfo = process.StartInfo;
        startInfo.FileName = config.ShellPath;
        startInfo.WorkingDirectory = workingDirectory;
        startInfo.UseShellExecute = false;
        startInfo.RedirectStandardOutput = true;
        startInfo.RedirectStandardError = true;
        startInfo.StandardOutputEncoding = Encoding.UTF8;
        startInfo.StandardErrorEncoding = Encoding.UTF8;
        startInfo.CreateNoWindow = true;
        startInfo.ArgumentList.Add("-NoLogo");

        if (config.UseNoProfile)
        {
            startInfo.ArgumentList.Add("-NoProfile");
        }

        startInfo.ArgumentList.Add("-Command");
        startInfo.ArgumentList.Add(command);

        var stdOutClosed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var stdErrClosed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        process.OutputDataReceived += (_, args) =>
        {
            if (args.Data is null)
            {
                stdOutClosed.TrySetResult();
                return;
            }

            onStdOut(args.Data);
        };

        process.ErrorDataReceived += (_, args) =>
        {
            if (args.Data is null)
            {
                stdErrClosed.TrySetResult();
                return;
            }

            onStdErr(args.Data);
        };

        try
        {
            if (!process.Start())
            {
                throw new InvalidOperationException("The PowerShell process could not be started.");
            }
        }
        catch (Exception ex)
        {
            onStdErr($"Failed to start shell '{config.ShellPath}': {ex.Message}");
            return new CommandResult
            {
                Command = command,
                ExitCode = -1,
                StartedAt = startedAt,
                FinishedAt = DateTimeOffset.Now
            };
        }

        process.BeginOutputReadLine();
        process.BeginErrorReadLine();

        using var registration = cancellationToken.Register(() =>
        {
            try
            {
                if (!process.HasExited)
                {
                    process.Kill(entireProcessTree: true);
                }
            }
            catch
            {
                // Ignore kill failures because the process may already be exiting.
            }
        });

        await process.WaitForExitAsync(cancellationToken).ConfigureAwait(false);
        await Task.WhenAll(stdOutClosed.Task, stdErrClosed.Task).ConfigureAwait(false);

        return new CommandResult
        {
            Command = command,
            ExitCode = cancellationToken.IsCancellationRequested ? -2 : process.ExitCode,
            StartedAt = startedAt,
            FinishedAt = DateTimeOffset.Now
        };
    }
}
