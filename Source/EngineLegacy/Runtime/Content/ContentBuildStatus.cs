using System.Text.Json;
using System.Text.Json.Serialization;

using FlickerVoid.EngineLegacy.Runtime.Serialization;

namespace FlickerVoid.EngineLegacy.Runtime.Content;

/// <summary>
/// What the watching builder is doing, which it writes beside the content build manifest as <see cref="FileName"/> for the
/// editor to show: the file it builds now (a content path) and how far through the files to build it is, and the files whose
/// last build failed, each until it builds.
/// </summary>
public sealed record ContentBuildStatus(string? Building, int Done, int Total, IReadOnlyList<ContentBuildProblem> Failed)
{
    public const string FileName = ContentBuildManifest.FileName + ".status";

    public static ContentBuildStatus Idle { get; } = new(null, 0, 0, []);

    /// <summary>Whether a file is being built now.</summary>
    [JsonIgnore]
    public bool IsBuilding => Building is not null;

    /// <summary>The status in a content folder; idle when the builder wrote none or is writing it.</summary>
    public static ContentBuildStatus Read(string contentRoot)
    {
        string path = Path.Combine(contentRoot, FileName);
        try
        {
            using FileStream stream = new(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            ContentBuildStatus? status = JsonSerializer.Deserialize(stream, RuntimeJsonContext.Default.ContentBuildStatus);
            return status ?? Idle;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException)
        {
            return Idle;
        }
    }

    /// <summary>Writes the status into a content folder whole, so a reader never sees half of it.</summary>
    public void Write(string contentRoot)
    {
        string path = Path.Combine(contentRoot, FileName);
        string written = path + ".new";
        byte[] json = JsonSerializer.SerializeToUtf8Bytes(this, RuntimeJsonContext.Default.ContentBuildStatus);
        File.WriteAllBytes(written, json);
        File.Move(written, path, overwrite: true);
    }

    /// <summary>Why the file at the content path failed to build last, if it did.</summary>
    public ContentBuildProblem? FindProblem(string path)
    {
        return Failed.FirstOrDefault(problem => string.Equals(problem.Path, path, StringComparison.OrdinalIgnoreCase));
    }
}
