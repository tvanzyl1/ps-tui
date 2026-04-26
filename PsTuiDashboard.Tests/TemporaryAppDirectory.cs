using PsTuiDashboard.App;

namespace PsTuiDashboard.Tests;

internal sealed class TemporaryAppDirectory : IDisposable
{
    public TemporaryAppDirectory()
    {
        Root = Path.Combine(Path.GetTempPath(), "pstui-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Root);
        Context = new AppRuntimeContext(Root);
    }

    public string Root { get; }

    public AppRuntimeContext Context { get; }

    public void Dispose()
    {
        try
        {
            if (Directory.Exists(Root))
            {
                Directory.Delete(Root, recursive: true);
            }
        }
        catch
        {
            // Best-effort cleanup for temporary test data.
        }
    }
}
