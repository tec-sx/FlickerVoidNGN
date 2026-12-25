using Straylight.Extensions.Acts.Placing;
using Straylight.Framework.Entities;

namespace Straylight.Extensions.Acts;

/// <summary>Something that happened to an act: which one it is and of which file, who it is about (the first role unless somebody joined or left), and why it was refused.</summary>
public struct ActEvent
{
    public ActEventType Type;

    /// <summary>The number of the run, -1 for one that was refused.</summary>
    public int Run;

    public string Act;

    public Entity Who;

    public ActRefusal Why;
}
