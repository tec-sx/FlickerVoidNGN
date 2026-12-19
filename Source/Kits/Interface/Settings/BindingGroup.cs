namespace Straylight.Kits.Interface.Settings;

/// <summary>A column of KEY BINDINGS: the actions read in one input context, under its name, such as WORLD.</summary>
public sealed class BindingGroup
{
    public BindingGroup(string title, BindingLine[] lines)
    {
        Title = title;
        Lines = lines;
    }

    public string Title { get; }

    public BindingLine[] Lines { get; }
}
