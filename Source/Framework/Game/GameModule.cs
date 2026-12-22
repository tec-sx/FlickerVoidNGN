using Straylight.Framework.Texts;

namespace Straylight.Framework;

/// <summary>
/// The contract of code that plugs into a game, from whatever level above the Framework it comes. One class declares everything
/// its module adds, each thing to the part that owns that kind of thing (component kinds, definitions, tags, conditions,
/// effects, flow nodes, tasks, event lists, save sections and systems). No part of the Framework knows a module: the game lists its
/// modules, and they load in that order. Pattern: Plugin, Template method.
/// </summary>
public abstract class GameModule
{
    public abstract string Name { get; }

    /// <summary>Declares what the module adds, after the modules listed before it were loaded.</summary>
    public abstract void Load(Game game);

    /// <summary>After every module was loaded and the tags were sealed: takes the modules it uses from <see cref="Game.Modules"/>.</summary>
    public virtual void Start(Game game)
    {
    }

    /// <summary>What the module holds now, in lines for a developer's page; asked each frame the page is open, so it makes nothing.</summary>
    public virtual void Tell(Game game, DebugText line)
    {
    }

    /// <summary>Reads the file when it is of a kind the module reads, for <see cref="ContentCheck"/>; false for any other.</summary>
    public virtual bool Check(Game game, string path)
    {
        return false;
    }

    /// <summary>When the game is taken down, in the reverse of the load order.</summary>
    public virtual void Unload(Game game)
    {
    }
}
