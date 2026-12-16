using System.Text.Json;

namespace Straylight.Framework.Gameplay.Animation.Logic;

/// <summary>A note a tool shows on a setup's canvas, for whoever reads the setup; the game ignores it.</summary>
public sealed class SetupComment : IAnimationData
{
    public float X;

    public float Y;

    public string Text = "";

    /// <summary>Fills the fields the data names, keeping the defaults of those it leaves out.</summary>
    public void Read(JsonElement data, AnimationReader reader)
    {
        X = reader.ReadFloat(data, "x", X);
        Y = reader.ReadFloat(data, "y", Y);
        Text = reader.ReadString(data, "text", Text);
    }
}
