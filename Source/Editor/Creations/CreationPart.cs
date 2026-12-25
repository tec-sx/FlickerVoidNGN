using Avalonia;

namespace Straylight.Editor.Creations;

/// <summary>A part of a creation as a row of the outliner: what it is, and how deep it lies under the rows over it.</summary>
public sealed class CreationPart
{
    private const double Indent = 16;

    /// <summary>A part named by an id no other of the creation has, its icon by the name <see cref="LucideIcons"/> knows it.</summary>
    public CreationPart(string id, string name, string icon, string note, int depth)
    {
        Id = id;
        Name = name;
        Icon = icon;
        Note = note;
        Margin = new Thickness(depth * Indent, 0, 0, 0);
    }

    public string Id { get; }

    public string Name { get; }

    public string Icon { get; }

    /// <summary>A few faint words at the row's end.</summary>
    public string Note { get; }

    public Thickness Margin { get; }
}
