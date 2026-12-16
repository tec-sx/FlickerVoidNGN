using System.Text.Json;

namespace Straylight.Framework.Gameplay.Animation.Logic;

/// <summary>
/// One condition of a machine's transition, asked about the actor each frame on the main thread. Files name its kind by
/// <c>type</c> (<see cref="AnimationTypes"/>); any kind the animation does not have is the game's rules' own, read into a
/// <see cref="RuleCondition"/>.
/// </summary>
public abstract class AnimationCondition
{
    /// <summary>Whether the condition holds when what it asks is not so.</summary>
    public bool Invert;

    public abstract bool Evaluate(IAnimationView view);

    /// <summary>Reads the condition's fields from its object in a file.</summary>
    public void Read(JsonElement data, AnimationReader reader)
    {
        Invert = reader.ReadBool(data, "invert", Invert);
        ReadFields(data, reader);
    }

    protected virtual void ReadFields(JsonElement data, AnimationReader reader)
    {
    }
}
