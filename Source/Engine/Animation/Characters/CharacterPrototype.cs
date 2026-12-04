namespace FlickerVoid.Engine.Animation.Characters;

/// <summary>
/// The settings a character's generated body and clips were made from, kept so they can be changed and made again until a model
/// of its own replaces them. Each kind reads its own: a humanoid its gender, height and weight; a quadruped its size, tail and
/// height; a volant its size, wing span, legs and tail.
/// </summary>
public sealed class CharacterPrototype
{
    public PrototypeKind Kind { get; set; }

    /// <summary>A humanoid's build.</summary>
    public PrototypeGender Gender { get; set; }

    /// <summary>A humanoid's height to the top of its head, or a quadruped's height at the shoulders, in metres.</summary>
    public float Height { get; set; } = 1.8f;

    /// <summary>A humanoid's weight in kilograms, which makes its body thinner or stouter.</summary>
    public float Weight { get; set; } = 75;

    /// <summary>A quadruped's or a volant's length from hips to chest, in metres.</summary>
    public float Size { get; set; } = 0.7f;

    /// <summary>Whether a quadruped or a volant has a tail.</summary>
    public bool Tail { get; set; } = true;

    /// <summary>How many joints the tail has, from 1 to 12.</summary>
    public int TailSegments { get; set; } = 6;

    /// <summary>A volant's wing span from tip to tip, in metres.</summary>
    public float WingSpan { get; set; } = 2;

    /// <summary>A volant's legs: two, or four.</summary>
    public int Legs { get; set; } = 2;
}
