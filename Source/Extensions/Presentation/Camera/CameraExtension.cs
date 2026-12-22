using Straylight.Extensions.Presentation.Camera.Cues;
using Straylight.Extensions.Presentation.Camera.Transitions;
using Straylight.Framework;
using Straylight.Framework.Entities;
using Straylight.Framework.Presentation.Direction;
using Straylight.Framework.Presentation.Graphics.Views;
using Straylight.Framework.Reading;
using Straylight.Framework.Texts;

namespace Straylight.Extensions.Presentation.Camera;

/// <summary>
/// Which camera is live, as a Framework extension a game lists among its modules: the director's stack of cameras and its cuts,
/// blends, fades and dissolves, told to Direction and drawn by the Engine's transition under the interface; the camera a scene
/// starts on (<c>startCamera</c>); areas that switch cameras (<c>cameraCue</c> on a <c>trigger</c>); the effects and flow nodes
/// switchCamera and fadeScreen; and its share of a save. A game without presentation reads the same scenes and scripts, and
/// nothing switches. Pattern: Plugin.
/// </summary>
public sealed class CameraExtension : GameModule
{
    private CameraDirector? _director;
    private CameraSystem? _system;

    public override string Name
    {
        get
        {
            return "Camera";
        }
    }

    /// <summary>Which camera is live; null in a game without presentation.</summary>
    public CameraDirector? Director
    {
        get
        {
            return _director;
        }
    }

    public override void Load(Game game)
    {
        DirectionManager? direction = game.Direction;
        if (direction is null)
        {
            game.Components.LeaveOut(StartCameraKind.Key);
            game.Components.LeaveOut(CameraCueKind.Key);
            Register(null, game);
            return;
        }

        RenderView? main = null;
        if (game.Graphics is not null)
        {
            main = game.Graphics.MainView;
        }

        _director = new CameraDirector(direction, game.Names, main);
        CameraCueKind cues = new CameraCueKind(_director, game.Rules);
        game.Components.Register(new StartCameraKind(_director));
        game.Components.Register(cues);
        Register(_director, game);
        game.Saves.Register(new CameraSection(_director));
        _system = new CameraSystem(game, _director, cues);
        game.Frame.Add(FramePhaseType.Settled, _system);
    }

    /// <summary>The stack of cameras, the live one first.</summary>
    public override void Tell(Game game, DebugText line)
    {
        if (_director is null)
        {
            return;
        }

        for (int depth = 0; depth < _director.Count; depth++)
        {
            Entity camera = _director.GetCamera(depth);
            string name = game.Names.GetName(camera);
            line.Add("  ").Add(name).End();
        }

        line.Add("  switches ").Add(_director.Switches);
        if (_director.IsTransitioning)
        {
            line.Add(", in a transition");
        }

        line.End();
    }

    /// <summary>The director leaves the frame and nothing is left over the picture.</summary>
    public override void Unload(Game game)
    {
        if (_system is not null)
        {
            game.Frame.Remove(_system);
        }

        if (_director is not null)
        {
            _director.Reset();
            if (game.Graphics is not null)
            {
                game.Graphics.MainView.Renderer.Transition = default;
            }
        }
    }

    private static void Register(CameraDirector? director, Game game)
    {
        Reader reader = new Reader(director, game.Names);
        game.Rules.RegisterEffect(SwitchCameraEffect.Name, reader.ReadSwitch);
        game.Rules.RegisterEffect(FadeScreenEffect.Name, reader.ReadFade);
        game.Flow.Nodes.Register(SwitchCameraEffect.Name, reader.ReadSwitchNode);
        game.Flow.Nodes.Register(FadeScreenEffect.Name, reader.ReadFadeNode);
        game.Flow.Nodes.SetStart(SwitchCameraEffect.Name, "{ \"switch\": \"switch\", \"camera\": \"\", \"transition\": { \"type\": \"cut\" } }");
        game.Rules.SetEntity(SwitchCameraEffect.Name, "camera");
        game.Flow.Nodes.SetEntity(SwitchCameraEffect.Name, "camera");
        game.Flow.Nodes.SetStart(FadeScreenEffect.Name, "{ \"amount\": 1, \"seconds\": 1, \"color\": [0, 0, 0] }");
    }

    /// <summary>Reads the camera's effects and flow nodes, made with the director or with none for a game without presentation.</summary>
    private sealed class Reader
    {
        private readonly CameraDirector? _director;
        private readonly EntityNames _names;

        public Reader(CameraDirector? director, EntityNames names)
        {
            _director = director;
            _names = names;
        }

        public SwitchCameraEffect ReadSwitch(FieldReader fields)
        {
            return SwitchCameraEffect.Read(_director, _names, fields);
        }

        public FadeScreenEffect ReadFade(FieldReader fields)
        {
            return FadeScreenEffect.Read(_director, fields);
        }

        public CameraNode ReadSwitchNode(FieldReader fields)
        {
            SwitchCameraEffect effect = SwitchCameraEffect.Read(_director, _names, fields);
            return new CameraNode(_director, effect, null);
        }

        public CameraNode ReadFadeNode(FieldReader fields)
        {
            FadeScreenEffect effect = FadeScreenEffect.Read(_director, fields);
            return new CameraNode(_director, null, effect);
        }
    }
}
