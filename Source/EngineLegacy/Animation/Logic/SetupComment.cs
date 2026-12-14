namespace FlickerVoid.EngineLegacy.Animation.Logic;

/// <summary>A note the setup editor shows on a machine's canvas, for whoever reads the machine; the game ignores it.</summary>
public sealed class SetupComment
{
    public float X { get; set; }

    public float Y { get; set; }

    public string Text { get; set; } = "";
}
