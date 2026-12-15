using System.Text.Json;

namespace Straylight.Framework.Gameplay.Animation.Logic;

/// <summary>
/// One condition of a machine's transition, asked about the character each frame on the main thread. Files name its kind by
/// <c>type</c> (<see cref="AnimationTypes"/>); any kind the animation does not have is the game's rules' own, read into a
/// <see cref="RuleCondition"/>.
/// </summary>
public abstract class AnimationCondition
{
    public abstract bool Evaluate(IAnimationView view);

    /// <summary>Reads the condition's fields from its object in a file.</summary>
    public void Read(JsonElement data, AnimationReader reader)
    {
        ReadFields(data, reader);
    }

    protected virtual void ReadFields(JsonElement data, AnimationReader reader)
    {
    }
}
