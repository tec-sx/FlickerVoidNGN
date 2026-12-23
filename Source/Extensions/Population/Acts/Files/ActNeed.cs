using Straylight.Framework.Rules;

namespace Straylight.Extensions.Acts.Files;

/// <summary>One thing a version asks of where everybody stands, once, as the act starts.</summary>
public struct ActNeed
{
    public ActNeedType Type;

    public int Role;

    public int Other;

    public float From;

    public float To;

    public Tag Tag;
}
