using Straylight.Framework.UI.Notes;

namespace Straylight.Framework.UI.Tests.Notes;

/// <summary>The notes of a game under test; the game's frames let their time go by.</summary>
public sealed class NoteQueueTestsBuilder : IDisposable
{
    public UIManagerTestsBuilder Game { get; } = new UIManagerTestsBuilder();

    public NoteQueue Build()
    {
        Game.Build();
        return Game.UI.Notes;
    }

    public void Dispose()
    {
        Game.Dispose();
    }
}
