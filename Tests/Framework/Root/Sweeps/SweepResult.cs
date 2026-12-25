namespace Straylight.Framework.Tests.Sweeps;

/// <summary>What a sweep found: the cases that threw, hung, were told and passed without a word.</summary>
public sealed class SweepResult
{
    public int Cases { get; internal set; }

    public int Told { get; internal set; }

    public int Silent { get; internal set; }

    public List<string> Thrown { get; } = new List<string>();

    public List<string> Hung { get; } = new List<string>();

    /// <summary>Cases whose value was of the wrong kind and nothing was told: a reader that took them as left out.</summary>
    public List<string> SilentWrongKinds { get; } = new List<string>();

    public override string ToString()
    {
        string text = Cases + " cases: " + Thrown.Count + " threw, " + Hung.Count + " hung, " + Told + " told, " + Silent + " silent";
        List<string> named = new List<string>();
        named.AddRange(Thrown);
        named.AddRange(Hung);
        named.AddRange(SilentWrongKinds);
        if (named.Count > 0)
        {
            text += "; " + string.Join("; ", named.Take(20));
        }

        return text;
    }
}
