using Straylight.Framework.Rules;

namespace Straylight.Extensions.Acts.Files;

/// <summary>Somebody who takes part in an act, or a thing it is about: where they come from, whom the role takes and what happens when they leave.</summary>
public sealed class ActRole
{
    public string Name = string.Empty;

    public ActSourceType From;

    /// <summary>The tag they carry; none takes anybody.</summary>
    public Tag Accepts;

    /// <summary>How far around the first role one is looked for, in metres, for a role that is found.</summary>
    public float Within = 6;

    /// <summary>Whether the act goes without them.</summary>
    public bool IsOptional;

    /// <summary>Whether it is a thing, which stands on no mark of its own accord and leaves with nobody.</summary>
    public bool IsThing;

    public ActLeaveType Leave;
}
