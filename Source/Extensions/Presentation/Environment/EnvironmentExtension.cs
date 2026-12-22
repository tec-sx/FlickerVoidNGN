using System.IO;
using Straylight.Framework;
using Straylight.Framework.Presentation.Direction;

namespace Straylight.Extensions.Presentation.Environment;

/// <summary>
/// The light over the hours of a day, as a Framework extension a game lists among its modules: environment files (<c>.slenv</c>)
/// of the world's light over 24 hours, the sun's and the moon's ways and the stars' pole along the place's sun path, laid as the
/// mood's lowest layer at the world clock's hour; the scene's day (<c>sceneEnvironment</c>), which also sets the clock's speed and
/// starting hour; and the facts <c>Time.Hour</c> and <c>Time.Day</c>. A game without presentation reads the same scenes, runs
/// the same clock and has the same facts. Pattern: Plugin.
/// </summary>
public sealed class EnvironmentExtension : GameModule
{
    private EnvironmentLibrary? _library;
    private DayLight? _light;
    private EnvironmentSystem? _system;

    public override string Name
    {
        get
        {
            return "Environment";
        }
    }

    /// <summary>The hour's light; null in a game without presentation.</summary>
    public DayLight? Light
    {
        get
        {
            return _light;
        }
    }

    /// <summary>The environment files read; null in a game without presentation.</summary>
    public EnvironmentLibrary? Library
    {
        get
        {
            return _library;
        }
    }

    public override void Load(Game game)
    {
        DirectionManager? direction = game.Direction;
        if (direction is not null)
        {
            _library = new EnvironmentLibrary(game.Engine.Resources, game.Engine.Log.Category("Environment"));
            _light = new DayLight(direction.Mood, game.Clock, _library);
        }

        game.Components.Register(new SceneEnvironmentKind(_light, game.Clock));
        _system = new EnvironmentSystem(game, _light);
        game.Frame.Add(FramePhaseType.Settled, _system);
    }

    public override bool Check(Game game, string path)
    {
        if (_library is null || Path.GetExtension(path) != EnvironmentFile.Extension)
        {
            return false;
        }

        _library.Find(path);
        return true;
    }

    /// <summary>The light leaves the frame and the mood, and the library lets go of its files.</summary>
    public override void Unload(Game game)
    {
        if (_system is not null)
        {
            game.Frame.Remove(_system);
        }

        if (_light is not null)
        {
            _light.Clear();
        }

        if (_library is not null)
        {
            _library.Dispose();
        }
    }
}
