using System.Collections.Generic;
using Straylight.Extensions.Architect;
using Straylight.Framework.Entities;

namespace Straylight.Extensions.Senses.Hearing;

/// <summary>Gives the openings and holes of the Architect's buildings to the sound graph as portals, again when a building was made or changed; a portal that went with its building leaves by itself.</summary>
internal sealed class BuildingWays
{
    private readonly BuildingTable _buildings;
    private readonly SoundGraph _sounds;
    private readonly EntityNames _names;
    private long _seen = -1;

    public BuildingWays(BuildingTable buildings, SoundGraph sounds, EntityNames names)
    {
        _buildings = buildings;
        _sounds = sounds;
        _names = names;
    }

    /// <summary>How many of the buildings' ways found no place in the graph the last time.</summary>
    public int LeftOut { get; private set; }

    /// <summary>True when the ways were taken anew.</summary>
    public bool Update()
    {
        if (_buildings.PortalChanges == _seen)
        {
            return false;
        }

        _seen = _buildings.PortalChanges;
        LeftOut = 0;
        IReadOnlyList<BuildingPortal> portals = _buildings.Portals;
        for (int i = 0; i < portals.Count; i++)
        {
            BuildingPortal portal = portals[i];
            SoundPortalDescription description = new SoundPortalDescription();
            description.Size = portal.Size;
            description.ClosedLoss = portal.ClosedLoss;
            if (portal.ClosedLoss <= 0)
            {
                description.Open = 1;
            }

            if (!portal.Leaf.IsNone)
            {
                description.Leaf = _names.GetId(portal.Leaf);
            }

            if (_sounds.HasPortal(portal.Portal))
            {
                // A door open now stays known by how it hangs shut.
                SoundPortalDescription before = _sounds.GetPortal(portal.Portal);
                if (before.Size == description.Size && before.ClosedLoss == description.ClosedLoss && before.Leaf == description.Leaf)
                {
                    continue;
                }
            }

            if (!_sounds.AddPortal(portal.Portal, in description))
            {
                LeftOut++;
            }
        }

        return true;
    }
}
