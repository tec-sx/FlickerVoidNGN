namespace Straylight.Framework.Rules;

/// <summary>
/// One number that moves whenever something a condition reads changes: facts, entity tags, scenes and saves move it, and a kit
/// moves it for state of its own that its conditions read. Whoever evaluates conditions keeps the number it last saw and compares,
/// so it misses nothing however many frames it did not run.
/// </summary>
public sealed class RuleChanges
{
    private long _number = 1;

    /// <summary>Never 0, so whoever has seen nothing yet starts from 0.</summary>
    public long Number
    {
        get
        {
            return _number;
        }
    }

    public void Move()
    {
        _number++;
    }
}
