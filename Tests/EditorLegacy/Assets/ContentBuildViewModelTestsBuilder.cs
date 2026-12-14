using FlickerVoid.EngineLegacy.Runtime.Content;

namespace FlickerVoid.EditorLegacy.Assets.Tests;

/// <summary>Makes the view model over a new temporary content folder, deleted when disposed, whose builder's status a test writes.</summary>
internal sealed class ContentBuildViewModelTestsBuilder : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory().FullName;
    private readonly ContentManager _content;

    public ContentBuildViewModelTestsBuilder()
    {
        _content = new ContentManager(_folder);
    }

    public ContentBuildViewModel Build() => new(_content);

    /// <summary>Writes the status as the watching builder does and reports it changed, as the content watcher would.</summary>
    public void WriteStatus(ContentBuildStatus status)
    {
        status.Write(_folder);
        _content.NotifyChanged(ContentBuildStatus.FileName);
    }

    public void Dispose()
    {
        Directory.Delete(_folder, recursive: true);
    }
}
