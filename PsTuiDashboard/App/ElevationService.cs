using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Security.Principal;

namespace PsTuiDashboard.App;

public sealed class ElevationService
{
    public bool IsElevated()
    {
        if (!OperatingSystem.IsWindows())
        {
            return false;
        }

        using var identity = WindowsIdentity.GetCurrent();
        var principal = new WindowsPrincipal(identity);
        return principal.IsInRole(WindowsBuiltInRole.Administrator);
    }

    public string RelaunchElevated()
    {
        if (!OperatingSystem.IsWindows())
        {
            return "Elevation relaunch is only supported on Windows.";
        }

        var executable = Environment.ProcessPath;
        if (string.IsNullOrWhiteSpace(executable))
        {
            return "Unable to find the current executable path.";
        }

        try
        {
            var startInfo = new ProcessStartInfo
            {
                FileName = executable,
                WorkingDirectory = Environment.CurrentDirectory,
                UseShellExecute = true,
                Verb = "runas"
            };

            Process.Start(startInfo);
            Environment.Exit(0);
            return "Launched elevated instance.";
        }
        catch (Exception ex)
        {
            return $"Unable to relaunch elevated: {ex.Message}";
        }
    }
}
