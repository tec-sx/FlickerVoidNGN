namespace Straylight.Levels.Tests;

/// <summary>
/// A row of a component kind as its documentation shows it, every value away from its default so one lost shows, with the rows its
/// entity needs beside it.
/// </summary>
public sealed class KindExample
{
    public readonly string Kind;
    public readonly string Row;

    /// <summary>Other rows of the entity, written as the members of its entry; empty for none.</summary>
    public readonly string Beside;

    public KindExample(string kind, string row, string beside = "")
    {
        Kind = kind;
        Row = row;
        Beside = beside;
    }
}
