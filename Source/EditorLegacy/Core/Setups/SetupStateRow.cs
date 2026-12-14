using CommunityToolkit.Mvvm.ComponentModel;

namespace FlickerVoid.EditorLegacy.Core.Setups;

/// <summary>A line of a state's box: a variation and the tags it plays for, or what the state does, with its icon's name.</summary>
public sealed partial class SetupStateRow(string name, string note, bool isVariation, string icon = "Clip") : ObservableObject
{
    /// <summary>The note on a variation that plays for tags, drawn as a tag; a default variation's note is plain.</summary>
    public const string Default = "default";

    public string Name { get; } = name;

    public string Note { get; } = note;

    public bool IsVariation { get; } = isVariation;

    public string Icon { get; } = icon;

    public bool IsTagged => IsVariation && Note != Default;

    /// <summary>Whether the live character plays this variation now.</summary>
    [ObservableProperty]
    public partial bool IsLive { get; set; }
}
