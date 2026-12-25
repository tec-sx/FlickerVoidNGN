using System;
using System.Collections.Generic;
using System.Numerics;
using Straylight.Extensions.Acts.Files;
using Straylight.Extensions.Acts.Placing;
using Straylight.Framework.Animation.Timelines;
using Straylight.Framework.Entities;

namespace Straylight.Extensions.Acts;

/// <summary>An act that takes place: who is in it, where each of them stands and how far it has come. The table keeps a few and uses them again.</summary>
internal sealed class ActRun
{
    public readonly ActLayout Layout = new ActLayout();

    public readonly Entity[] Cast = new Entity[ActFile.MostRoles];

    public readonly ActPartType[] Parts = new ActPartType[ActFile.MostRoles];

    /// <summary>Whether the act took them off the ground and puts them down again; somebody seated is another's to put down.</summary>
    public readonly bool[] IsHeld = new bool[ActFile.MostRoles];

    /// <summary>Whether they look at somebody who is still on the way.</summary>
    public readonly bool[] IsWatching = new bool[ActFile.MostRoles];

    /// <summary>Whether they leave when the act comes round.</summary>
    public readonly bool[] IsLeaving = new bool[ActFile.MostRoles];

    /// <summary>Where those on their way were told to walk: to their mark, or round the thing that stands before it.</summary>
    public readonly Vector3[] Ways = new Vector3[ActFile.MostRoles];

    /// <summary>Where the things were when it began or its last part did, to move them from and to put them back.</summary>
    public readonly Vector3[] Places = new Vector3[ActFile.MostRoles];
    public readonly Quaternion[] Rotations = new Quaternion[ActFile.MostRoles];

    /// <summary>The cast by the names of the timelines' bindings.</summary>
    public readonly Dictionary<string, Entity> Given = new Dictionary<string, Entity>(StringComparer.Ordinal);

    /// <summary>The number it is known by, never used twice; 0 while nothing takes place in it.</summary>
    public int Id;

    public ActFile File = null!;

    public ActVersion Version = null!;

    public ActStateType State;

    /// <summary>What stands for the spot in the world: timelines, cameras and sequences can name it.</summary>
    public Entity Spot;

    /// <summary>The part that plays or was asked to.</summary>
    public Timeline? Playing;

    /// <summary>How far that part had played in the frame before, to see it come round.</summary>
    public float PlayedTo;

    /// <summary>Seconds since it was asked for.</summary>
    public float Waited;

    public bool IsEnding;

    public bool IsUsed;

    /// <summary>Whether a tool shows it and steps it, so that it does not go on by itself.</summary>
    public bool IsRehearsed;

    /// <summary>Whether the act holds its prop.</summary>
    public bool IsCarrying;

    public ReadOnlySpan<Entity> People
    {
        get
        {
            return new ReadOnlySpan<Entity>(Cast, 0, File.People);
        }
    }

    public ReadOnlySpan<Entity> All
    {
        get
        {
            return new ReadOnlySpan<Entity>(Cast, 0, File.Roles.Length);
        }
    }

    /// <summary>The entity of a timeline's binding: the roles', then the spot.</summary>
    public Entity GetBound(int binding)
    {
        return binding < File.Roles.Length ? Cast[binding] : Spot;
    }

    public int FindRole(Entity who)
    {
        return All.IndexOf(who);
    }
}
