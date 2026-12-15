namespace Straylight.Framework.Interface.UI.Stages;

/// <summary>What a stage is made with: the layer its looks, lights and volumes stand on, and the mood it is lit by.</summary>
public struct StageDescription
{
    /// <summary>A layer of its own, from 1 to the last: no other stage's, never the world's.</summary>
    public int Layer;

    /// <summary>The mood file it is lit by, laid over the Engine's defaults; empty for the defaults alone.</summary>
    public string Mood;

    public StageDescription(int layer)
    {
        Layer = layer;
        Mood = string.Empty;
    }
}
