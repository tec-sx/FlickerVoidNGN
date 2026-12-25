using System;
using Straylight.Framework.Rules;

namespace Straylight.Extensions.Acts.Files;

/// <summary>What two to eight people do together, as a <c>.slact</c> tells it: who takes part, where, and the versions of it, of which the first that fits plays.</summary>
public sealed class ActFile
{
    public const string Extension = ".slact";

    /// <summary>The most roles and things together.</summary>
    public const int MostRoles = 12;

    public const int MostPeople = 8;

    public const int MostVersions = 8;

    /// <summary>What the spot is called among the bindings of an act's timelines.</summary>
    public const string SpotName = "Spot";

    public string Path = string.Empty;

    /// <summary>The tag everybody in it carries while it lasts, beside <c>Act.Engaged</c>.</summary>
    public Tag Tag;

    /// <summary>The people, then the things.</summary>
    public ActRole[] Roles = Array.Empty<ActRole>();

    public int People;

    public ActSpot Spot = new ActSpot();

    /// <summary>How long the first waits for the last to arrive, in seconds; 0 waits as long as it takes.</summary>
    public float Patience;

    public ActVersion[] Versions = Array.Empty<ActVersion>();

    public int FindRole(string name)
    {
        for (int i = 0; i < Roles.Length; i++)
        {
            if (string.Equals(Roles[i].Name, name, StringComparison.Ordinal))
            {
                return i;
            }
        }

        return -1;
    }

    public int FindVersion(string name)
    {
        for (int i = 0; i < Versions.Length; i++)
        {
            if (string.Equals(Versions[i].Name, name, StringComparison.Ordinal))
            {
                return i;
            }
        }

        return -1;
    }
}
