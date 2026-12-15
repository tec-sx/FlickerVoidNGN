using Straylight.Framework.Rules;

namespace Straylight.Framework.Gameplay.Animation.Logic;

/// <summary>What the animation's conditions read of the character whose machine checks them: its parameters, its tags, its state's play and the game's rules about it.</summary>
public interface IAnimationView
{
    float GetParameter(string name);

    bool HasTag(Tag tag);

    /// <summary>Whether what the state being checked plays has played to its end; a loop never has.</summary>
    bool IsStateDone { get; }

    /// <summary>The seconds since the state being checked was entered.</summary>
    float StateTime { get; }

    /// <summary>The character as both instigator and target, with the game's facts, tags and entities, for the rules' own conditions.</summary>
    RuleContext Rules { get; }
}
