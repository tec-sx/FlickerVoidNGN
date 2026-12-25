namespace Straylight.Editor.Viewports;

/// <summary>One line of the storey bar: a storey's name and its place in the building, 0 the lowest.</summary>
public sealed class StoreyRow
{
    public StoreyRow(int index, string name)
    {
        Index = index;
        Name = name;
    }

    public int Index { get; }

    public string Name { get; }
}
