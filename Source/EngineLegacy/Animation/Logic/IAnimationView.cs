using FlickerVoid.EngineLegacy.Gameplay.Tags;

namespace FlickerVoid.EngineLegacy.Animation.Logic;

/// <summary>What the animation's conditions read of the character whose machine checks them: its parameters, its tags and its state's play.</summary>
public interface IAnimationView
{
    float GetParameter(string name);

    bool HasTag(Tag tag);

    /// <summary>Whether what the state being checked plays has played to its end; a loop never has.</summary>
    bool IsStateDone { get; }

    /// <summary>The seconds since the state being checked was entered.</summary>
    float StateTime { get; }
}
