using Straylight.Framework.Entities;

namespace Straylight.Framework.Rules;

/// <summary>A fact that changed: about the game when <see cref="Subject"/> is none, else about that entity.</summary>
public readonly struct FactChange
{
    public readonly Tag Fact;
    public readonly EntityId Subject;
    public readonly FactValue Before;
    public readonly FactValue After;

    public FactChange(Tag fact, EntityId subject, FactValue before, FactValue after)
    {
        Fact = fact;
        Subject = subject;
        Before = before;
        After = after;
    }
}
