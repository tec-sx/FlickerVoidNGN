using CommunityToolkit.Mvvm.ComponentModel;

using FlickerVoid.EngineLegacy.Runtime.Content;

namespace FlickerVoid.EditorLegacy.Assets;

/// <summary>
/// What the watching content builder is doing, read from its <see cref="ContentBuildStatus"/> file each time it changes: the
/// bottom strip's line (the file being built and how far through, or what failed) and the status the import popup shows.
/// </summary>
public sealed partial class ContentBuildViewModel : ObservableObject, IDisposable
{
    private readonly IContentManager _content;
    private readonly string _statusPath;

    public ContentBuildViewModel(IContentManager content)
    {
        _content = content;
        _statusPath = content.GetFullPath(ContentBuildStatus.FileName);
        Status = ContentBuildStatus.Read(content.RootDirectory);
        _content.Changed += HandleChanged;
    }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Line), nameof(Details), nameof(HasLine), nameof(HasFailed))]
    public partial ContentBuildStatus Status { get; private set; }

    /// <summary>The strip's line: the file being built and its place among the files to build, else what failed, else empty.</summary>
    public string Line
    {
        get
        {
            if (Status.Building is { } building)
            {
                string name = building[(building.LastIndexOf('/') + 1)..];
                int number = Status.Done + 1;
                return $"Building {name} · {number} of {Status.Total}";
            }

            if (Status.Failed.Count == 1)
            {
                string path = Status.Failed[0].Path;
                string name = path[(path.LastIndexOf('/') + 1)..];
                return $"Build failed: {name}";
            }

            if (Status.Failed.Count > 1)
            {
                return $"Build failed: {Status.Failed.Count} files";
            }

            return "";
        }
    }

    public bool HasLine => Line.Length > 0;

    /// <summary>Whether a file failed to build, which the strip marks.</summary>
    public bool HasFailed => !Status.IsBuilding && Status.Failed.Count > 0;

    /// <summary>Each failed file with why, a line each, for the line's tip.</summary>
    public string Details => string.Join('\n', Status.Failed.Select(static problem => $"{problem.Path}: {problem.Message}"));

    public void Dispose()
    {
        _content.Changed -= HandleChanged;
    }

    private void HandleChanged(string fullPath)
    {
        if (ContentManager.PathComparer.Equals(fullPath, _statusPath))
        {
            Status = ContentBuildStatus.Read(_content.RootDirectory);
        }
    }
}
