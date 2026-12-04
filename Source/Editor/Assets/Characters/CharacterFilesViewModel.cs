using System.Collections.ObjectModel;

using CommunityToolkit.Mvvm.ComponentModel;

namespace FlickerVoid.Editor.Assets.Characters;

/// <summary>The Character tab's Files: what the character extends, its skeleton and setup, its motion maps and what it changed.</summary>
public sealed partial class CharacterFilesViewModel(CharacterDocument document) : ObservableObject
{
    public string Extends => document.Extends ?? "";

    public string Skeleton => document.File.Skeleton;

    public string Setup => document.File.Setup;

    public IReadOnlyList<string> Motions => document.File.Motions;

    /// <summary>The changes card's title: Changed from Humanoid.</summary>
    public string ChangesHeading => $"Changed from {Path.GetFileNameWithoutExtension(Extends)}";

    public bool HasExtends => Extends.Length > 0;

    public ObservableCollection<CharacterChangeRow> Changes { get; } = [];

    /// <summary>Shows the file as it is now.</summary>
    public void Refresh()
    {
        Changes.Clear();
        foreach (Engine.Animation.Characters.CharacterChange change in document.Changes)
        {
            Changes.Add(new CharacterChangeRow(change, document.Reset));
        }

        OnPropertyChanged(string.Empty);
    }
}
