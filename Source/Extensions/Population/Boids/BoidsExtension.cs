using Straylight.Framework;

namespace Straylight.Extensions.Boids;

/// <summary>
/// Simple life in the air and the water, as an extension a game lists among its modules: flocks of birds, shoals of fish and swarms that
/// keep together by themselves about a home (the scene kind <c>flock</c>). They are drawn as an instance batch's copies, touch nothing
/// and are in nobody's way. A game that draws nothing reads the same scenes and flies none. Pattern: Plugin.
/// </summary>
public sealed class BoidsExtension : GameModule
{
    private FlockTable? _flocks;
    private FlockSystem? _system;

    public override string Name
    {
        get
        {
            return "Boids";
        }
    }

    /// <summary>The flocks; null before the extension is loaded.</summary>
    public FlockTable? Flocks
    {
        get
        {
            return _flocks;
        }
    }

    public override void Load(Game game)
    {
        _flocks = new FlockTable(game.Entities, game.Names);
        game.Components.Register(new FlockKind(_flocks));
        if (game.Graphics is not null)
        {
            _system = new FlockSystem(_flocks, game.Graphics.Batches, game.Engine.Threads);
            game.Frame.Add(FramePhaseType.Presentation, _system);
        }
    }

    public override void Unload(Game game)
    {
        if (_system is not null)
        {
            game.Frame.Remove(_system);
        }
    }
}
