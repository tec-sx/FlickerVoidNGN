namespace Straylight.Editor.Shell;

/// <summary>An entity the chosen one can hang under, as the inspector's parent list shows it; an empty id is the scene's root.</summary>
public sealed class ParentChoice
{
    public readonly string Id;

    private readonly string _label;

    public ParentChoice(string id, string label)
    {
        Id = id;
        _label = label;
    }

    public string Label
    {
        get { return _label; }
    }
}
