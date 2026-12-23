using CommunityToolkit.Mvvm.ComponentModel;

namespace Straylight.Editor.Core.Senses;

/// <summary>A piece of clothing the settings of the senses know, which the stand-in wears or not.</summary>
public sealed partial class WearChoice : ObservableObject
{
    public WearChoice(string name, string tag)
    {
        Name = name;
        Tag = tag;
    }

    public string Name { get; }

    /// <summary>The whole tag, for its tooltip.</summary>
    public string Tag { get; }

    [ObservableProperty]
    public partial bool IsWorn { get; set; }
}
