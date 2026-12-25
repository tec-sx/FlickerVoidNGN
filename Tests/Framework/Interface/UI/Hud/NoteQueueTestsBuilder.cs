using Straylight.Framework.UI.Hud;

namespace Straylight.Framework.UI.Tests.Hud;

/// <summary>The notes of a game's HUD under test; the game's frames let their time go by.</summary>
public sealed class NoteQueueTestsBuilder : IDisposable
{
    public UIManagerTestsBuilder Game { get; } = new UIManagerTestsBuilder();

    public NoteQueue Build()
    {
        Game.Build();
        return Game.UI.Hud.Notes;
    }

    public void Dispose()
    {
        Game.Dispose();
    }
}
