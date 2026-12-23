namespace Straylight.Extensions.Senses.Subjects;

/// <summary>How a subject shows and sounds now, each number a share: what one is or is not seen by, in the senses' own terms.</summary>
public struct SubjectState
{
    /// <summary>0 in the dark, 1 fully lit.</summary>
    public float Light;
    public float Move;
    public float Wear;
    public float Crowd;

    /// <summary>All of these together, and what the rain leaves of them.</summary>
    public float Visibility;

    /// <summary>The metres within which others see who it is; <see cref="float.MaxValue"/> when nothing it wears hides that.</summary>
    public float KnownWithin;

    /// <summary>Its last step's, 0 once it stands.</summary>
    public float Loudness;

    /// <summary>The marks it carries, bit i for the settings' mark i.</summary>
    public ulong Marks;
}
