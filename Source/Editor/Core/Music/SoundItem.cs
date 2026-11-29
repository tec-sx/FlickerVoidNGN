namespace FlickerVoid.Editor.Core.Music;

/// <summary>A file of Content the music editor lists to drag onto a lane: a sound file, a sound or a cue, with what is known of it.</summary>
public sealed class SoundItem(string path, Func<string, string> describe)
{
    private string? _detail;

    public string Path { get; } = path;

    public string Name { get; } = System.IO.Path.GetFileNameWithoutExtension(path);

    /// <summary>The name of the group it is in, or empty.</summary>
    public string Group { get; init; } = string.Empty;

    public bool HasGroup => Group.Length > 0;

    /// <summary>The theme colour's key its icon is drawn in: that of the layer picking from its group, else the first layer colour.</summary>
    public string TintKey { get; init; } = "EditorTrack1";

    /// <summary>Its length in bars at the cue's tempo and, when it is not at it, the tempo found from its length; read the first time it is shown.</summary>
    public string Detail => _detail ??= describe(Path);

    /// <summary>Whether its length says another tempo, so it is stretched to the arrangement's; the list shows that in the accent.</summary>
    public bool IsStretched => Detail.Contains('→', StringComparison.Ordinal);
}
