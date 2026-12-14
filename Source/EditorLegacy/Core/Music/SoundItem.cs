using CommunityToolkit.Mvvm.ComponentModel;

namespace FlickerVoid.EditorLegacy.Core.Music;

/// <summary>A file of Content the music editor lists to drag onto a lane: a sound file, a sound or a cue, with what is known of it.</summary>
public sealed partial class SoundItem(string path, Func<string, string> describe) : ObservableObject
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

    /// <summary>Whether the list plays it now, from its play button or a double-click.</summary>
    [ObservableProperty]
    public partial bool IsPlaying { get; set; }

    /// <summary>How far through the file the playing has got, 0 to 1, drawn faintly over its row.</summary>
    [ObservableProperty]
    public partial double Progress { get; set; }

    /// <summary>The opacity its name pulses with while it plays, full on each beat and fading until the next.</summary>
    [ObservableProperty]
    public partial double Pulse { get; set; } = 1;
}
