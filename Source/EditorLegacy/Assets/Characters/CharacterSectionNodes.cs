using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

using FlickerVoid.EditorLegacy.Core.Characters;

namespace FlickerVoid.EditorLegacy.Assets.Characters;

/// <summary>The setup's nodes reading one section of the Character tab, named on its header; unused while a setup has none.</summary>
public sealed partial class CharacterSectionNodes(CharacterSetupSection section, Action<string> choose, Action<CharacterSetupSection> add) : ObservableObject
{
    public CharacterSetupSection Section => section;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsUnused))]
    public partial IReadOnlyList<CharacterNodeLink> Links { get; private set; } = [];

    /// <summary>Whether a setup is shown beside the tool.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsUnused))]
    public partial bool HasSetup { get; private set; }

    /// <summary>What the pointer is over when it is in this section, such as one of its limbs; null otherwise.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsLit))]
    public partial CharacterLight? Light { get; private set; }

    /// <summary>Whether the setup shown has no node reading the section.</summary>
    public bool IsUnused => HasSetup && Links.Count == 0;

    public bool IsLit => Light is not null;

    internal void Show(bool hasSetup, IReadOnlyList<CharacterNodeLink> links, CharacterLight? light)
    {
        HasSetup = hasSetup;
        Links = links;
        Light = light?.Section == section ? light : null;
    }

    [RelayCommand]
    private void Choose(CharacterNodeLink link) => choose(link.Id);

    [RelayCommand]
    private void Add() => add(section);
}
