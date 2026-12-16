using System;

namespace Straylight.Framework;

/// <summary>How a game is made: its modules, files and rules, shared by the game's own program and by the editor, which loads it from the game's assembly.</summary>
public abstract class GameSetup : IDisposable
{
    /// <summary>Fills the options with what the game needs, reading its files from the content folder; the caller may change them after.</summary>
    public abstract void Configure(GameOptions options, string contentFolder);

    /// <summary>Lets go of what <see cref="Configure"/> opened, once the game is done.</summary>
    public abstract void Dispose();
}
