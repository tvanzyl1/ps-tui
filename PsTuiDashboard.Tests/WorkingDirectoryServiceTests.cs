using PsTuiDashboard.App;
using PsTuiDashboard.Models;

namespace PsTuiDashboard.Tests;

public sealed class WorkingDirectoryServiceTests
{
    [Fact]
    public void TryInitialize_WhenStartDirectoryExists_UsesFullPath()
    {
        using var temp = new TemporaryAppDirectory();
        var nested = Path.Combine(temp.Root, "repo");
        Directory.CreateDirectory(nested);
        var service = new WorkingDirectoryService(new AppConfig { StartDirectory = nested });

        var initialized = service.TryInitialize(out var message);

        Assert.True(initialized);
        Assert.Equal(Path.GetFullPath(nested), service.CurrentDirectory);
        Assert.Equal(string.Empty, message);
    }

    [Fact]
    public void TryChangeDirectory_ResolvesRelativePathFromCurrentDirectory()
    {
        using var temp = new TemporaryAppDirectory();
        var child = Path.Combine(temp.Root, "child");
        Directory.CreateDirectory(child);
        var service = new WorkingDirectoryService(new AppConfig { StartDirectory = temp.Root });
        service.TryInitialize(out _);

        var changed = service.TryChangeDirectory("child", out var message);

        Assert.True(changed);
        Assert.Equal(Path.GetFullPath(child), service.CurrentDirectory);
        Assert.Contains(service.CurrentDirectory, message, StringComparison.Ordinal);
    }
}
