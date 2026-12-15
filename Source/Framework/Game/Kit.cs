using System;

namespace Straylight.Framework;

/// <summary>
/// The kit contract: one class that declares everything its kit adds, each thing to the part that owns that kind of thing
/// (component kinds, definitions, tags, conditions, effects, flow nodes, tasks, event lists, save sections and systems). No part of
/// the Framework knows a kit. Pattern: Plugin, Template method.
/// </summary>
public abstract class Kit
{
    public abstract string Name { get; }

    /// <summary>The kits this one may reference, by name; a kit never references one it does not name.</summary>
    public virtual ReadOnlySpan<string> Requires
    {
        get
        {
            return ReadOnlySpan<string>.Empty;
        }
    }

    /// <summary>Declares what the kit adds, after the kits it requires were loaded.</summary>
    public abstract void Load(Game game);

    /// <summary>After every kit was loaded and the tags were sealed: takes the kits it requires from <see cref="Game.Kits"/>.</summary>
    public virtual void Start(Game game)
    {
    }

    /// <summary>When the game is taken down, in the reverse of the load order.</summary>
    public virtual void Unload(Game game)
    {
    }
}
