namespace Straylight.Editor.Persistence.Json;

/// <summary>
/// Where a member of an object or an element of a list stands in a file's text: what comes before it (<see cref="Lead"/>, the lines
/// above it), its name and value, and what follows on its line (up to <see cref="Trail"/>), its comma among it.
/// </summary>
internal struct JsonItem
{
    public int Lead;
    public int Start;
    public int Value;
    public int End;
    public int Trail;

    /// <summary>The place of its comma; -1 without one.</summary>
    public int Comma;
}
