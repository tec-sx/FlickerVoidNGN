using CommunityToolkit.Mvvm.ComponentModel;

namespace FlickerVoid.EditorLegacy.Core.Music;

/// <summary>A tag in the Live dock: who in the level asks for it, what it brings in here, and whether the preview asks for it now.</summary>
public sealed partial class LiveAskViewModel(string tag, string who, string brings, bool isWarning) : ObservableObject
{
    public string Tag { get; } = tag;

    public string Who { get; } = who;

    public string Brings { get; } = brings;

    /// <summary>The project has no such tag, so it was probably renamed.</summary>
    public bool IsWarning { get; } = isWarning;

    [ObservableProperty]
    public partial bool IsAsked { get; set; }
}
