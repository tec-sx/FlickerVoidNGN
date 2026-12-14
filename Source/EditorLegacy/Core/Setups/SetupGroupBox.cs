namespace FlickerVoid.EditorLegacy.Core.Setups;

/// <summary>A group of a machine's states, drawn round them on the canvas.</summary>
public sealed record SetupGroupBox(string Name, double X, double Y, double Width, double Height)
{
    public double Right => X + Width;

    public double Bottom => Y + Height;
}
