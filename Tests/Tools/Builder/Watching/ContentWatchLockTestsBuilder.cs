using FlickerVoid.Tools.Builder.Watching;

namespace FlickerVoid.Tools.Builder.Tests.Watching;

/// <summary>Takes watch locks on a manifest in a temporary folder.</summary>
internal sealed class ContentWatchLockTestsBuilder : IDisposable
{
    public ContentWatchLockTestsBuilder()
    {
        string name = Path.GetRandomFileName();
        Folder = Path.Combine(Path.GetTempPath(), name);
        Directory.CreateDirectory(Folder);
        ManifestPath = Path.Combine(Folder, ".content-build");
        File.WriteAllText(ManifestPath, "");
    }

    /// <summary>The folder the manifest is in.</summary>
    public string Folder { get; }

    public string ManifestPath { get; }

    public ContentWatchLock? Build() => ContentWatchLock.TryTake(ManifestPath);

    public void Dispose()
    {
        Directory.Delete(Folder, recursive: true);
    }
}
