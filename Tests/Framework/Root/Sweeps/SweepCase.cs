namespace Straylight.Framework.Tests.Sweeps;

/// <summary>One case of a sweep: a sample with one field given a wrong value, or taken out.</summary>
public sealed class SweepCase
{
    public SweepCase(string path, string value, string json, bool wrongKind)
    {
        Path = path;
        Value = value;
        Json = json;
        WrongKind = wrongKind;
    }

    /// <summary>The field changed, such as <c>shake.position</c>.</summary>
    public string Path { get; }

    /// <summary>The JSON put in its place, or <c>(taken out)</c>.</summary>
    public string Value { get; }

    /// <summary>The whole sample with the change.</summary>
    public string Json { get; }

    /// <summary>The value is of another kind than the sample's (a text for a number, a list for a switch), which a reader must tell.</summary>
    public bool WrongKind { get; }

    public override string ToString()
    {
        return Path + " = " + Value;
    }
}
