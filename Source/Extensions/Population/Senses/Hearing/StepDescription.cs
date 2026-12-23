namespace Straylight.Extensions.Senses.Hearing;

/// <summary>How a walker steps: how far each step goes and how loud it is, 1 being as loud as a run's.</summary>
public struct StepDescription
{
    /// <summary>In metres.</summary>
    public float Stride;
    public float SneakLoudness;
    public float WalkLoudness;
    public float RunLoudness;

    public static StepDescription Default()
    {
        StepDescription description = new StepDescription();
        description.Stride = 0.75f;
        description.SneakLoudness = 0.25f;
        description.WalkLoudness = 0.5f;
        description.RunLoudness = 1;
        return description;
    }
}
