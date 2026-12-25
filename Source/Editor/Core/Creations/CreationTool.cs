namespace Straylight.Editor.Core.Creations;

/// <summary>One tool of a creation's stage as the tool rail shows it: its icon by the name the editor's icons know it, and whether a line parts it from those over it.</summary>
public sealed class CreationTool
{
    public CreationTool(string name, string? key, string icon, bool hasLine, bool isActive)
    {
        Name = name;
        Key = key;
        Icon = icon;
        HasLine = hasLine;
        IsActive = isActive;
    }

    public string Name { get; }

    /// <summary>The key that takes it; null for none.</summary>
    public string? Key { get; }

    public string Icon { get; }

    public bool HasLine { get; }

    /// <summary>Whether it is in hand.</summary>
    public bool IsActive { get; }
}
