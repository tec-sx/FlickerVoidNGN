namespace FlickerVoid.Editor.Core.Setups.Live;

/// <summary>
/// A machine of a live character in one frame: the state it is in, the variation or file it plays, how long it has been in the
/// state, whether it is still blending in, and the state it left last.
/// </summary>
public sealed record LiveMachine(string Name, string State, string Playing, float StateTime, bool InTransition, string Left = "")
{
    /// <summary>What it plays as the editor names it: a variation by its name, a file played straight by its name without folders or extension.</summary>
    public string Shown
    {
        get
        {
            bool file = Playing.Contains('/', StringComparison.Ordinal) || Path.GetExtension(Playing).StartsWith(".fv", StringComparison.OrdinalIgnoreCase);
            return file ? Path.GetFileNameWithoutExtension(Playing) : Playing;
        }
    }

    /// <summary>The state, and what it plays when it plays something.</summary>
    public string Describe() => Shown.Length == 0 ? State : $"{State} · {Shown}";
}
